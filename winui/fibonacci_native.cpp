#include <algorithm>
#include <bit>
#include <charconv>
#include <cstdint>
#include <string>
#include <string_view>
#include <vector>

#include "../fibonacci_core.hpp"

namespace {
using boost::multiprecision::divide_qr;
using boost::multiprecision::msb;
using boost::multiprecision::pow;
using boost::multiprecision::sqrt;

// 這些值與 NativeFibonacci.cs 的列舉一致。
enum class Mode : std::int32_t { single, range, reverse, ratio, modulo };
enum class Status : std::int32_t {
    success, invalid, tooLarge, failed, cancelled, notFibonacci, reversedRange,
    rangeLimit, zeroDenominator, precisionLimit, zeroModulus, modulusLimit
};
using Callback = std::int32_t (*)(std::uint64_t, const char*, std::int32_t);

struct Output {
    Callback callback;

    void check() const {
        if (!callback(0, nullptr, 0))
            throw Status::cancelled;
    }

    void send(std::uint64_t index, const std::string& text) const {
        if (!callback(index, text.data(), static_cast<std::int32_t>(text.size())))
            throw Status::cancelled;
    }
};

constexpr std::size_t maxDigits = 208'988;
constexpr std::size_t maxPrecision = 10'000;
constexpr std::size_t maxModulus = 4'096;
constexpr std::size_t blockSize = 1'024;

// 大數採分治轉換。相鄰項共用十進位冪次，並在每個區塊檢查取消。
class Decimal {
    const Output& output;
    std::vector<cpp_int> powers;

    void ensurePower(std::size_t level) {
        if (powers.empty())
            powers.emplace_back(pow(cpp_int(10), static_cast<unsigned>(blockSize)));
        while (powers.size() <= level) {
            cpp_int next = powers.back() * powers.back();
            powers.push_back(std::move(next));
        }
    }

    void append(std::string& dest, const cpp_int& value, std::size_t levels, bool pad) {
        output.check();
        if (levels == 0) {
            const auto digits = value.str();
            if (pad)
                dest.append(blockSize - digits.size(), '0');
            dest += digits;
            return;
        }
        cpp_int high, low;
        divide_qr(value, powers[levels - 1], high, low);
        if (pad || high != 0)
            append(dest, high, levels - 1, pad);
        append(dest, low, levels - 1, pad || high != 0);
    }

public:
    explicit Decimal(const Output& target) : output(target) {}

    std::string format(const cpp_int& value) {
        if (value == 0 || msb(value) < 3'400)
            return value.str();

        std::size_t level = 0;
        ensurePower(level);
        while (value >= powers[level])
            ensurePower(++level);
        std::string text;
        text.reserve(static_cast<std::size_t>(msb(value)) * 302 / 1000 + 2);
        append(text, value, level, false);
        return text;
    }

    cpp_int parse(std::string_view digits) {
        output.check();
        if (digits.size() <= blockSize) {
            // 去除前導零，避免 cpp_int 將字串視為八進位。
            const auto first = digits.find_first_not_of('0');
            return first == digits.npos ? cpp_int(0) : cpp_int(std::string(digits.substr(first)));
        }
        std::size_t level = 0;
        while ((blockSize << (level + 1)) < digits.size())
            ++level;
        ensurePower(level);
        const auto split = digits.size() - (blockSize << level);
        cpp_int high = parse(digits.substr(0, split));
        cpp_int low = parse(digits.substr(split));
        return high * powers[level] + low;
    }
};

std::uint64_t number(std::string_view input, std::uint64_t limit = MAX_N) {
    if (limit == MAX_N) {
        const auto parsed = parseIndex(input);
        if (!parsed)
            throw Status::tooLarge;
        return *parsed;
    }
    std::uint64_t n{};
    const auto [end, error] = std::from_chars(input.data(), input.data() + input.size(), n);
    if (error == std::errc::invalid_argument || end != input.data() + input.size())
        throw Status::invalid;
    if (error == std::errc::result_out_of_range || n > limit)
        throw Status::tooLarge;
    return n;
}

void sequence(std::uint64_t first, std::uint64_t last, const Output& output) {
    if (last < first)
        throw Status::reversedRange;
    const auto count = last - first + 1;
    // F(n) < 10^(0.209n)，以等差級數估計總位數，預先限制快取大小。
    if (count > 10'000 || count + count * (first + last) * 209 / 2'000 > 16'777'216)
        throw Status::rangeLimit;

    auto [current, next] = fibonacci(first);
    Decimal decimal(output);
    for (auto n = first; n <= last; ++n) {
        output.check();
        output.send(n, decimal.format(current));
        if (n != last) {
            current += next;
            current.swap(next);
        }
    }
}

void reverse(std::string_view input, const Output& output) {
    if (input.size() > maxDigits)
        throw Status::tooLarge;
    const cpp_int target = Decimal(output).parse(input);
    if (target <= 1) {
        output.send(0, target == 0 ? "F(0)" : "F(1), F(2)");
        return;
    }

    // F(n) <= 2^(n-1)，且 F(n+2) >= 2F(n)。用位元長度縮小搜尋區間。
    const std::uint64_t bits = msb(target) + 1;
    std::uint64_t low = bits, high = std::min(MAX_N, bits * 2 + 2);
    if (high == MAX_N && target > fibonacci(MAX_N).first)
        throw Status::tooLarge;
    while (low <= high) {
        output.check();
        const auto mid = low + (high - low) / 2;
        const auto value = fibonacci(mid).first;
        if (value == target) {
            output.send(mid, "F(" + std::to_string(mid) + ")");
            return;
        }
        if (value < target)
            low = mid + 1;
        else
            high = mid - 1;
    }
    throw Status::notFibonacci;
}

std::string fixed(cpp_int scaled, std::size_t places) {
    const bool negative = scaled < 0;
    if (negative)
        scaled = -scaled;
    auto digits = scaled.str();
    if (places > 0) {
        if (digits.size() <= places)
            digits.insert(0, places + 1 - digits.size(), '0');
        digits.insert(digits.size() - places, 1, '.');
    }
    return negative ? "-" + digits : digits;
}

void ratio(std::uint64_t n, std::size_t precision, const Output& output) {
    if (n == 0)
        throw Status::zeroDenominator;
    if (precision > maxPrecision)
        throw Status::precisionLimit;
    const auto [a, b] = fibonacci(n);
    output.check();
    const cpp_int scale = pow(cpp_int(10), static_cast<unsigned>(precision));
    const cpp_int rounded = (2 * b * scale + a) / (2 * a);

    // 以整數平方比較小數部分，求 floor(2 * scale * (b/a - φ))。
    // 先算差再四捨五入，即使兩個比值顯示相同也能保留差異。
    const cpp_int radicand = 5 * scale * scale;
    const cpp_int root = sqrt(radicand);
    const cpp_int numerator = (2 * b - a) * scale;
    cpp_int whole, remainder;
    divide_qr(numerator, a, whole, remainder);
    const cpp_int threshold = root * a + remainder;
    cpp_int delta = whole - root;
    if (threshold * threshold < radicand * a * a)
        --delta;
    ++delta;
    if (delta < 0 && delta % 2 != 0)
        --delta;
    delta /= 2;
    output.check();
    output.send(n, fixed(rounded, precision));
    output.send(n, fixed(delta, precision));
}

void modulo(std::uint64_t n, std::string_view input, const Output& output) {
    if (input.size() > maxModulus)
        throw Status::modulusLimit;
    const cpp_int modulus = Decimal(output).parse(input);
    if (modulus == 0)
        throw Status::zeroModulus;

    cpp_int a = 0, b = 1;
    if (modulus != 1) {
        for (auto bit = std::bit_width(n); bit > 0; --bit) {
            output.check();
            cpp_int c = a * (2 * b - a) % modulus;
            if (c < 0)
                c += modulus;
            cpp_int d = (a * a + b * b) % modulus;
            if ((n >> (bit - 1)) & 1) {
                a = std::move(d);
                b = (c + a) % modulus;
            } else {
                a = std::move(c);
                b = std::move(d);
            }
        }
    }
    output.send(n, a.str());
}

std::string_view inputView(const char* data, std::int32_t length) {
    if (!data || length <= 0 || length > 1'000'000)
        throw Status::invalid;
    auto input = trim({data, static_cast<std::size_t>(length)});
    if (input.empty() || input.find_first_not_of("0123456789") != input.npos)
        throw Status::invalid;
    const auto first = input.find_first_not_of('0');
    return first == input.npos ? input.substr(0, 1) : input.substr(first);
}
}

extern "C" __declspec(dllexport) Status fibonacci_run(
    Mode mode, const char* first, std::int32_t firstLength, const char* second,
    std::int32_t secondLength, Callback callback) noexcept {
    if (!callback)
        return Status::failed;
    try {
        const Output output{callback};
        output.check();
        if (mode == Mode::single && firstLength > 20)
            return Status::invalid;
        const auto input = inputView(first, firstLength);
        const auto extra = mode == Mode::single || mode == Mode::reverse
            ? std::string_view{} : inputView(second, secondLength);
        switch (mode) {
        case Mode::single: {
            const auto n = number(input);
            sequence(n, n, output);
            break;
        }
        case Mode::range:
            sequence(number(input), number(extra), output);
            break;
        case Mode::reverse:
            reverse(input, output);
            break;
        case Mode::ratio:
            ratio(number(input), number(extra, UINT64_MAX), output);
            break;
        case Mode::modulo:
            modulo(number(input, UINT64_MAX), extra, output);
            break;
        default:
            return Status::invalid;
        }
        return Status::success;
    } catch (Status status) {
        return status;
    } catch (...) {
        return Status::failed;
    }
}
