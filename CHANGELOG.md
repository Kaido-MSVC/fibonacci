# 變更紀錄

## v1.1.0

- WinUI 3 新增範圍數列、反向查詢、黃金比例與模數運算。單筆和範圍可匯出 UTF-8 TXT、CSV。
- 支援背景運算、進度、取消及跳頁。範圍從起點執行一次 Fast Doubling，再依序遞推。
- 反向查詢以整數二分搜尋判定。黃金比例以整數平方根與平方比較計算差值。模數模式在每一步取模。
- Boost 更新至 1.93.0。WinUI 的大型整數轉換採分治法，原生緩衝區由同步回呼借用。
- WebView2 SDK 更新至 1.0.4443.33。MSIX 建置工具更新至 1.7.261119100，WinUIAnalyzer 與 WinApp 建置套件更新至 0.9.0，開發套件的 System.Numerics.Tensors 更新至 11.0.1。

## v1.0.2

- WinUI 3 升級至 .NET 11.0.1 與 Windows App SDK 2.7.2。
