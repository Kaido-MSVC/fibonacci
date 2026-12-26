using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FibonacciWinUI;

internal enum Mode { Single, Range, Reverse, Ratio, Modulo }

internal readonly record struct Row(ulong Index, string Value);

internal static partial class NativeFibonacci
{
    internal enum Status
    {
        Success, Invalid, TooLarge, Failed, Cancelled, NotFibonacci, ReversedRange,
        RangeLimit, ZeroDenominator, PrecisionLimit, ZeroModulus, ModulusLimit
    }

    internal sealed record Result(Status Status, IReadOnlyList<Row> Rows, TimeSpan Elapsed);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int Receive(ulong index, nint data, int length);

    internal static Result Compute(Mode mode, string input, string extra, CancellationToken token,
        IProgress<int>? progress = null)
    {
        long start = Stopwatch.GetTimestamp();
        var rows = new List<Row>();
        if (input.Length > 1_000_000 || extra.Length > 1_000_000)
        {
            return new(Status.TooLarge, rows, TimeSpan.Zero);
        }

        // 僅在同步回呼期間借用原生緩衝區。空指標表示檢查取消。
        bool failed = false;
        Receive receive = (index, data, length) =>
        {
            if (token.IsCancellationRequested)
            {
                return 0;
            }
            if (data == 0)
            {
                return 1;
            }
            try
            {
                string value = Marshal.PtrToStringUTF8(data, length)!;
                rows.Add(new(index, value));
                if (rows.Count == 1 || rows.Count % 32 == 0)
                {
                    progress?.Report(rows.Count);
                }
                return 1;
            }
            catch (Exception)
            {
                // 例外不可跨越原生呼叫邊界。
                failed = true;
                return 0;
            }
        };

        Status status = Run(mode, input, input.Length, extra, extra.Length,
            Marshal.GetFunctionPointerForDelegate(receive));
        GC.KeepAlive(receive);
        token.ThrowIfCancellationRequested();
        if (failed || (status == Status.Success && rows.Count == 0))
        {
            status = Status.Failed;
        }
        if (status != Status.Success)
        {
            rows.Clear();
        }
        return new(status, rows, Stopwatch.GetElapsedTime(start));
    }

    [LibraryImport("FibonacciNative.dll", EntryPoint = "fibonacci_run", StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.SafeDirectories)]
    private static partial Status Run(Mode mode, string input, int length, string extra, int extraLength, nint callback);
}
