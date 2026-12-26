using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace FibonacciWinUI;

public sealed partial class MainPage : Page
{
    private const int MaxInputLength = 20;
    private const int DigitsPerPage = 4096;
    private Mode _mode;
    private IReadOnlyList<Row> _rows = [];
    private readonly List<(int Start, int Count, int Offset)> _pages = [];
    private int _page;
    private CancellationTokenSource? _operation;

    public MainPage()
    {
        InitializeComponent();
    }

    private async void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        Version? version = typeof(MainPage).Assembly.GetName().Version;
        var licenseText = new TextBlock
        {
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
            Text = $"費波那契計算器 {version?.ToString(3)}\n\n"
                + $"專案授權\n{ReadLicense("Fibonacci.License")}\n\n"
                + $"Boost.Multiprecision 1.93.0\n{ReadLicense("Fibonacci.BoostLicense")}",
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "關於與授權",
            CloseButtonText = "關閉",
            DefaultButton = ContentDialogButton.Close,
            Content = new ScrollViewer
            {
                Content = licenseText,
                MaxHeight = 270,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            },
        };
        await dialog.ShowAsync();
    }

    private static string ReadLicense(string resourceName)
    {
        using Stream? stream = typeof(MainPage).Assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return "無法讀取授權條文。";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().TrimEnd();
    }

    private void IndexInput_Loaded(object sender, RoutedEventArgs e)
    {
        FocusIndexInput();
    }

    private async void CalculateButton_Click(object sender, RoutedEventArgs e)
    {
        await CalculateAsync();
    }

    private async void IndexInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await CalculateAsync();
        }
    }

    private void ModeSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IndexInput is null || ExtraInput is null || ResultOutput is null)
        {
            return;
        }

        _mode = (Mode)ModeSelector.SelectedIndex;
        bool twoInputs = _mode is Mode.Range or Mode.Ratio or Mode.Modulo;
        Grid.SetColumnSpan(IndexInput, twoInputs ? 1 : 2);
        ExtraInput.Visibility = twoInputs ? Visibility.Visible : Visibility.Collapsed;
        IndexInput.Header = _mode switch
        {
            Mode.Range => "起始項次",
            Mode.Reverse => "非負整數",
            Mode.Modulo => "項次 N（64 位元無號整數）",
            _ => "項次 N（0–1,000,000）"
        };
        IndexInput.MaxLength = _mode == Mode.Reverse ? 1_000_001 : 21;
        IndexInput.Text = _mode == Mode.Reverse ? "55" : "100";
        (ExtraInput.Header, ExtraInput.Text) = _mode switch
        {
            Mode.Range => ("結束項次", "110"),
            Mode.Ratio => ("小數位數（0–10,000）", "20"),
            Mode.Modulo => ("模數 M（最多 4,096 位）", "1000"),
            _ => ("", "")
        };
        ExtraInput.MaxLength = _mode == Mode.Modulo ? 4097 : 21;
        ResetResult();
        ResultDetails.Text = _mode switch
        {
            Mode.Range => "項次 0–1,000,000，最多 10,000 項，總位數上限約 1,678 萬。",
            Mode.Reverse => "查詢 F(0) 到 F(1,000,000) 的完整數值。",
            Mode.Ratio => "計算 F(N+1) / F(N) 和比值減去 φ 的差異。N 至少為 1。",
            Mode.Modulo => "N 最大為 18,446,744,073,709,551,615，M 必須大於 0。",
            _ => "輸入項次後按 Enter 或「計算」。"
        };
    }

    private void ResetResult()
    {
        _rows = [];
        _pages.Clear();
        _page = 0;
        Feedback.IsOpen = false;
        ResultOutput.Text = "";
        ResultHeading.Text = "計算結果";
        ResultDetails.Text = "尚無計算結果。";
        PageControls.Visibility = Visibility.Collapsed;
        CopyButton.IsEnabled = ExportButton.IsEnabled = false;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        _operation?.Cancel();
        CancelButton.IsEnabled = false;
    }

    private async Task RunAsync(string title, Func<CancellationToken, IProgress<int>, Task> work)
    {
        if (_operation is not null)
        {
            return;
        }
        using var operation = new CancellationTokenSource();
        _operation = operation;
        Feedback.IsOpen = false;
        ModeSelector.IsEnabled = IndexInput.IsEnabled = ExtraInput.IsEnabled = CalculateButton.IsEnabled = false;
        CopyButton.IsEnabled = ExportButton.IsEnabled = false;
        CancelButton.IsEnabled = true;
        CancelButton.Visibility = CalculationProgress.Visibility = Visibility.Visible;
        CalculationProgress.IsIndeterminate = true;
        string details = ResultDetails.Text;
        ResultDetails.Text = title;
        var progress = new Progress<int>(count =>
        {
            if (_operation == operation && !operation.IsCancellationRequested)
            {
                ResultDetails.Text = $"{title} 已處理 {count:N0} 項";
            }
        });

        try
        {
            await work(operation.Token, progress);
        }
        catch (OperationCanceledException)
        {
            ResultDetails.Text = details;
            ShowFeedback(InfoBarSeverity.Informational, "已取消操作。");
        }
        catch (Exception ex)
        {
            ResultDetails.Text = details;
            string message = ex switch
            {
                DllNotFoundException or EntryPointNotFoundException or BadImageFormatException =>
                    "無法載入運算元件，請重新建置 WinUI 專案。",
                IOException when (ex.HResult & 0xffff) is 39 or 112 => "磁碟空間不足，請改選其他位置。",
                IOException or UnauthorizedAccessException or ArgumentException =>
                    "無法寫入檔案，請檢查路徑、存取權限及檔案是否正在使用。",
                _ => "操作失敗，請再試一次。"
            };
            ShowFeedback(InfoBarSeverity.Error, message);
        }
        finally
        {
            _operation = null;
            ModeSelector.IsEnabled = IndexInput.IsEnabled = ExtraInput.IsEnabled = CalculateButton.IsEnabled = true;
            CopyButton.IsEnabled = _rows.Count != 0;
            ExportButton.IsEnabled = CopyButton.IsEnabled && _mode is Mode.Single or Mode.Range;
            CancelButton.Visibility = CalculationProgress.Visibility = Visibility.Collapsed;
            CalculationProgress.IsIndeterminate = false;
        }
    }

    private async Task CalculateAsync()
    {
        if (_operation is not null)
        {
            return;
        }
        ResetResult();
        string input = IndexInput.Text;
        string extra = ExtraInput.Text;
        Mode mode = _mode;
        if (mode == Mode.Single && input.Length > MaxInputLength)
        {
            ShowCalculationError("輸入最多可包含 20 個字元。");
            FocusIndexInput();
            return;
        }

        await RunAsync("正在計算…", async (token, progress) =>
        {
            var result = await Task.Run(() => NativeFibonacci.Compute(mode, input, extra, token, progress), token);
            token.ThrowIfCancellationRequested();
            if (result.Status != NativeFibonacci.Status.Success)
            {
                ShowCalculationError(result.Status switch
                {
                    NativeFibonacci.Status.Invalid => "請輸入非負整數，只使用半形數字。",
                    NativeFibonacci.Status.TooLarge => mode switch
                    {
                        Mode.Reverse => "數值超出 F(1,000,000) 的支援範圍。",
                        Mode.Modulo => "項次上限為 18,446,744,073,709,551,615。",
                        _ => "項次上限為 1,000,000。"
                    },
                    NativeFibonacci.Status.NotFibonacci => "這個數值不是費波那契數。",
                    NativeFibonacci.Status.ReversedRange => "結束項次須大於或等於起始項次。",
                    NativeFibonacci.Status.RangeLimit => "範圍過大，請縮小至 10,000 項以內，總位數估計上限為 16 MiB。",
                    NativeFibonacci.Status.ZeroDenominator => "F(0) 為零，請輸入至少為 1 的項次。",
                    NativeFibonacci.Status.PrecisionLimit => "小數位數上限為 10,000。",
                    NativeFibonacci.Status.ZeroModulus => "模數 M 必須大於 0。",
                    NativeFibonacci.Status.ModulusLimit => "模數 M 最多可有 4,096 位數。",
                    _ => "計算失敗，請再試一次。"
                });
                return;
            }
            _rows = result.Rows;
            Row first = _rows[0];
            ResultHeading.Text = mode switch
            {
                Mode.Range => $"F({first.Index:N0}) 至 F({_rows[^1].Index:N0})",
                Mode.Reverse => "對應項次",
                Mode.Ratio => $"F({first.Index + 1:N0}) / F({first.Index:N0})",
                Mode.Modulo => $"F({first.Index:N0}) 的餘數",
                _ => $"F({first.Index:N0})"
            };
            string summary = mode switch
            {
                Mode.Range => $"{_rows.Count:N0} 項，依序列出項次、位數及完整數值",
                Mode.Reverse => "此數值為費波那契數",
                Mode.Ratio => "第一行為比值，第二行為比值減去 φ",
                _ => $"{first.Value.Length:N0} 位數"
            };
            ResultDetails.Text = $"{summary}，耗時 {result.Elapsed.TotalSeconds:F3} 秒";
            BuildPages();
            ShowPage();
        });
        FocusIndexInput();
    }

    private async void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        string details = ResultDetails.Text;
        await RunAsync("正在匯出…", async (token, progress) =>
        {
            var picker = new Microsoft.Windows.Storage.Pickers.FileSavePicker(
                XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                SuggestedFileName = $"Fibonacci-{_rows[0].Index}-{_rows[^1].Index}"
            };
            picker.FileTypeChoices.Add("文字檔", [".txt"]);
            picker.FileTypeChoices.Add("CSV 檔案", [".csv"]);
            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                throw new OperationCanceledException();
            }
            string path = file.Path;
            bool csv = Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase);
            if (!csv && !Path.GetExtension(path).Equals(".txt", StringComparison.OrdinalIgnoreCase))
            {
                ShowFeedback(InfoBarSeverity.Error, "請使用 .txt 或 .csv 副檔名。");
                return;
            }

            bool overwrite = await Task.Run(() => File.Exists(path), token);
            if (overwrite)
            {
                var confirm = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = "覆寫現有檔案？",
                    Content = path,
                    PrimaryButtonText = "覆寫",
                    CloseButtonText = "取消",
                    DefaultButton = ContentDialogButton.Close
                };
                if (await confirm.ShowAsync() != ContentDialogResult.Primary)
                {
                    throw new OperationCanceledException();
                }
            }
            await Task.Run(() => ResultExport.Save(path, _rows, csv, overwrite, token, progress), token);
            ShowFeedback(InfoBarSeverity.Success, $"已匯出 {_rows.Count:N0} 項至 {path}");
        });
        ResultDetails.Text = details;
    }

    private void FocusIndexInput()
    {
        IndexInput.Focus(FocusState.Programmatic);
        IndexInput.SelectAll();
    }

    private void ShowCalculationError(string message)
    {
        ResultDetails.Text = "尚無計算結果。";
        ShowFeedback(InfoBarSeverity.Error, message);
    }

    private void ShowFeedback(InfoBarSeverity severity, string message)
    {
        Feedback.Severity = severity;
        Feedback.Message = message;
        Feedback.IsOpen = true;
    }

    // 每頁最多 24 筆，長數字分段顯示。索引表只保存位置。
    private void BuildPages()
    {
        for (int i = 0; i < _rows.Count;)
        {
            int start = i;
            int length = 0;
            while (i < _rows.Count && i - start < 24)
            {
                int size = _rows[i].Value.Length + 40;
                if (size + length > DigitsPerPage)
                {
                    break;
                }
                length += size;
                i++;
            }
            if (i > start)
            {
                _pages.Add((start, i - start, 0));
                continue;
            }
            for (int offset = 0; offset < _rows[i].Value.Length; offset += DigitsPerPage)
            {
                _pages.Add((i, 1, offset));
            }
            i++;
        }
    }

    private void ShowPage()
    {
        var (start, count, offset) = _pages[_page];
        Row row = _rows[start];
        bool split = row.Value.Length + 40 > DigitsPerPage;
        PageInput.Text = (_page + 1).ToString();
        string label = $"第 {_page + 1:N0} 頁，共 {_pages.Count:N0} 頁";
        if (split)
        {
            int length = Math.Min(DigitsPerPage, row.Value.Length - offset);
            ResultOutput.Text = row.Value.Substring(offset, length);
            if (_mode == Mode.Range)
            {
                label += $"　F({row.Index:N0})，{row.Value.Length:N0} 位數";
            }
            else if (_mode == Mode.Ratio)
            {
                label += start == 0 ? "　比值" : "　比值 − φ";
            }
        }
        else if (_mode == Mode.Range)
        {
            var text = new System.Text.StringBuilder();
            for (int i = start; i < start + count; i++)
            {
                Row item = _rows[i];
                text.AppendLine($"F({item.Index:N0})　{item.Value.Length:N0} 位　{item.Value}");
            }
            ResultOutput.Text = text.ToString();
        }
        else
        {
            ResultOutput.Text = count == 1 ? row.Value : $"{row.Value}\r\n{_rows[start + 1].Value}";
        }
        ResultOutput.Select(0, 0);
        PageControls.Visibility = _pages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        PageLabel.Text = label;
        PreviousPageButton.IsEnabled = _page > 0;
        NextPageButton.IsEnabled = _page + 1 < _pages.Count;
    }

    private void PageInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            JumpToPage();
        }
    }

    private void PageJumpButton_Click(object sender, RoutedEventArgs e) => JumpToPage();

    private void JumpToPage()
    {
        if (!int.TryParse(PageInput.Text, out int page) || page < 1 || page > _pages.Count)
        {
            ShowFeedback(InfoBarSeverity.Error, $"請輸入 1 到 {_pages.Count:N0} 之間的頁碼。");
            PageInput.SelectAll();
            return;
        }
        Feedback.IsOpen = false;
        _page = page - 1;
        ShowPage();
    }

    private void PreviousPageButton_Click(object sender, RoutedEventArgs e)
    {
        _page--;
        ShowPage();
        if (!PreviousPageButton.IsEnabled)
        {
            NextPageButton.Focus(FocusState.Programmatic);
        }
    }

    private void NextPageButton_Click(object sender, RoutedEventArgs e)
    {
        _page++;
        ShowPage();
        if (!NextPageButton.IsEnabled)
        {
            PreviousPageButton.Focus(FocusState.Programmatic);
        }
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var data = new DataPackage();
            var (start, count, _) = _pages[_page];
            string text = _mode switch
            {
                Mode.Range when count > 1 => ResultOutput.Text,
                Mode.Ratio => $"{_rows[0].Value}\r\n{_rows[1].Value}",
                _ => _rows[start].Value
            };
            data.SetText(text);
            Clipboard.SetContent(data);
            Clipboard.Flush();
            ShowFeedback(InfoBarSeverity.Success, "已將結果複製到剪貼簿。");
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException)
        {
            ShowFeedback(InfoBarSeverity.Error, "無法複製到剪貼簿，請再試一次。");
        }
    }
}
