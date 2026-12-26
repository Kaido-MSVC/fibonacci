using System.Globalization;
using System.Text;

namespace FibonacciWinUI;

internal static class ResultExport
{
    internal static void Save(string path, IReadOnlyList<Row> rows, bool csv, bool overwrite,
        CancellationToken token, IProgress<int>? progress = null)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        string temporary = Path.Combine(directory, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 16_384, leaveOpen: true))
                {
                    if (csv)
                    {
                        writer.WriteLine("索引,完整數值,位數");
                    }

                    for (int i = 0; i < rows.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        Row row = rows[i];
                        string index = row.Index.ToString(CultureInfo.InvariantCulture);
                        string length = row.Value.Length.ToString(CultureInfo.InvariantCulture);
                        if (csv)
                        {
                            writer.Write(index);
                            writer.Write(',');
                            writer.Write(row.Value);
                            writer.Write(',');
                            writer.WriteLine(length);
                        }
                        else
                        {
                            writer.Write($"F({index}) = ");
                            writer.Write(row.Value);
                            writer.WriteLine($"（{length} 位數）");
                        }
                        if (i % 32 == 0)
                        {
                            progress?.Report(i + 1);
                        }
                    }
                }
                stream.Flush(flushToDisk: true);
            }

            // 同目錄完成寫入後才提交。未確認覆寫時，連途中新增的檔案也保留。
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite);
            created = false;
        }
        finally
        {
            if (created)
            {
                File.Delete(temporary);
            }
        }
    }
}
