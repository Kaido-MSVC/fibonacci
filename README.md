# 費波那契數列計算器

使用 Boost.Multiprecision 的 `cpp_int` 和 Fast Doubling 計算 F(N)。N 可介於 0 與 1,000,000。主控台版輸入的 N 超過 10,000 時，按 Enter 顯示前後各 50 位，輸入 `y` 或 `Y` 可顯示完整數字。

WinUI 3 版的啟動與 ZIP 封裝方式請參考 [WinUI 3 說明](winui/README.md)。

## 下載與發布狀態

WinUI 3 v1.1.0 新增範圍數列、反向查詢、黃金比例、模數運算及 TXT、CSV 匯出。操作方式見 [WinUI 3 說明](winui/README.md) 與 [變更紀錄](CHANGELOG.md)。

| 版本 | 公開原始碼 | 預先編譯成品 |
| --- | --- | --- |
| C# / WinUI 3 | 有 | [v1.1.0 Windows x64 Portable ZIP 與 SHA-256](https://github.com/Kaido-MSVC/fibonacci/releases/tag/v1.1.0) |
| C++23 / Win32 GUI | 有 | 暫不提供，請自行建置 |
| C++23 / CLI | 有 | 暫不提供，請自行建置 |

Win32 GUI 與 CLI 均已完成 MSVC x64 Release 建置及功能回歸驗收。由於 Microsoft Visual C++ 執行階段相關靜態內嵌程式碼的再散布依據，以及相關授權條件的履行方式尚待釐清，本專案暫不公開這兩個版本的預先編譯執行檔。`/MT` 與 `/MD` 皆已完成技術評估；這是本專案目前的發布決策，不代表 Microsoft 已禁止散布使用 MSVC 編譯的應用程式。

相關文件：[Visual Studio Community 2026 授權條款](https://visualstudio.microsoft.com/license-terms/vs2026-ga-community/) · [Visual Studio 2026 再散布清單](https://learn.microsoft.com/en-us/visualstudio/releases/2026/redistribution)。

## Windows 建置

建置使用 Visual Studio 2026、MSVC x64 工具集 14.52、Windows SDK 10.0.28000.0 和 Boost 1.93.0。請從 [Boost 官方發行頁](https://www.boost.org/releases/1.93.0/) 取得 `boost_1_93_0.7z`，以 `Get-FileHash -Algorithm SHA256` 確認 SHA-256 為 `b36d8bd1c28374ecd2471e4cdf7a7b966e0bb707ac0e316a2228e4102a577ba8`，再解壓縮至 `%LOCALAPPDATA%\Fibonacci`。建置會從 `%LOCALAPPDATA%\Fibonacci\boost_1_93_0\boost` 讀取標頭檔。這個專案的 `cpp_int` 用法只需要 Boost 標頭檔。

用 VS Code 開啟專案資料夾，按 `Ctrl+Shift+B` 執行預設建置工作。也可以在專案資料夾執行 `.\build.cmd`。兩種方式都會以完整路徑啟動 MSVC x64 的編譯器及連結器，產生已啟用 Control Flow Guard 的主控台版 `build\fibonacci.exe` 和 GUI 版 `build\fibonacci_gui.exe`。多帳戶電腦請將原始碼與建置產物放在可控制整段路徑寫入權限的位置，例如 `%LOCALAPPDATA%\Fibonacci\workspace`。

## 原始碼結構

- `fibonacci_core.hpp`：各版本共用的輸入解析（`trim`、`parseIndex`、`MAX_N`）與 Fast Doubling 計算。
- `fibonacci.cpp`：主控台版。
- `fibonacci_gui.cpp`：Win32 GUI 版，使用 Windows SDK 的 C++/WinRT 剪貼簿 API。
- `winui/`：C#／XAML 的 WinUI 3 版，透過原生 DLL 共用 C++ 計算核心。

## GUI 版

執行 `build\fibonacci_gui.exe`。在輸入框填入 0 到 1,000,000 的項次，按 Enter 或「計算」，下方會顯示完整的 F(N)，狀態列會顯示位數和計算耗時。按「複製結果」可把整個數字複製到剪貼簿。

- 計算在背景進行，期間會停用輸入與複製。開始新一輪計算會清除上一筆結果，完成並成功顯示後才能複製。
- 輸入最多 20 個字元，可含前後 ASCII 空白。項次只接受 ASCII 十進位數字，格式錯誤或超過上限時會顯示在狀態列。
- 支援各螢幕不同 DPI 縮放（Per-Monitor V2），並使用 Common Controls v6 視覺樣式。
- GUI 版使用 Windows Runtime 剪貼簿，連結 Windows SDK 的 `user32.lib`、`gdi32.lib` 和 `windowsapp.lib`。Boost 仍只使用標頭檔。

## WinUI 3 版

`winui` 是獨立的 C# / XAML 專案，透過原生 DLL 共用 `fibonacci_core.hpp`。建置與啟動方式見 [WinUI 3 說明](winui/README.md)。

## C++23 功能

- `std::expected` 回傳有效項次或具體的解析錯誤，區分格式錯誤與超出上限。
- `std::print` 和 `std::println` 負責格式化中文提示、結果和錯誤訊息。
- 整數版 `std::from_chars` 在 C++23 可於編譯期執行，程式用 `static_assert` 驗證解析器的成功、溢位和格式錯誤案例。

主控台每行最多讀取 256 個位元組。項次可含前後 ASCII 空白，數值本身只接受 ASCII 十進位數字。`-1` 離開，EOF 也會結束程式。Windows 主控台會在正常離開時還原原有的輸入和輸出字碼頁。

## 授權

本專案自行撰寫的原始碼採用 [MIT 授權](LICENSE)，著作權為 2026 Kaido-MSVC。Boost.Multiprecision 依 [Boost Software License 1.0](licenses/Boost-1.93.0.txt) 授權，建置時從本機讀取 Boost 標頭檔。

WinUI 3 的部分專案檔與圖檔（含 AppIcon.ico）源自 Microsoft 的 [WinUI 3 C# Blank App 範本](https://www.nuget.org/packages/Microsoft.WindowsAppSDK.WinUI.CSharp.Templates/0.0.8-alpha)。本專案保留 [Microsoft 著作權與 MIT 授權聲明](licenses/WinUI-Templates-MIT.txt)。

Git 追蹤原始碼、範本素材與套件參照。Windows App SDK 等執行階段由建置時還原，本機的 ZIP 與其他建置產物由 Git 排除。自行封裝 WinUI 執行檔時，請參考 [ZIP 封裝](winui/README.md#zip-封裝)及[第三方授權與散布條件](winui/portable/THIRD-PARTY-NOTICES.md)。
