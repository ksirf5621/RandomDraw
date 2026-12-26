using System.Globalization;

namespace RandomDraw_App.Models;

public sealed record HistoryEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;

    public int Minimum { get; init; }

    public int Maximum { get; init; }

    public int Count { get; init; }

    public bool AllowDuplicates { get; init; }

    public int[] Values { get; init; } = Array.Empty<int>();

    public int? RemainingAfter { get; init; }

    public string RequestLine =>
        $"{Minimum:N0}–{Maximum:N0} · {Count:N0} 个 · {(AllowDuplicates ? "允许重复" : "不重复")}";

    public string TimeLabel =>
        Timestamp.ToLocalTime().ToString("MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public string PreviewLine(int maxItems = 18)
    {
        var shown = string.Join("、", Values.Take(maxItems).Select(v => v.ToString("N0", CultureInfo.InvariantCulture)));
        return Values.Length > maxItems ? $"{shown} …  共 {Values.Length:N0} 个" : shown;
    }
}
