using System.Text.Json;
using RandomDraw_App.Models;

namespace RandomDraw_App.Services;

public sealed class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path = AppStoragePaths.ForFile("history.json");

    public List<HistoryEntry> Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new List<HistoryEntry>();
            }

            var entries = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(_path), JsonOptions);
            return entries?
                .Where(entry => entry is not null && entry.Values is { Length: > 0 })
                .ToList()
                ?? new List<HistoryEntry>();
        }
        catch
        {
            return new List<HistoryEntry>();
        }
    }

    public void Save(IReadOnlyList<HistoryEntry> entries)
    {
        try
        {
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(entries, JsonOptions));
            File.Move(temporary, _path, overwrite: true);
        }
        catch
        {
            // History still works for this session when disk persistence is unavailable.
        }
    }
}
