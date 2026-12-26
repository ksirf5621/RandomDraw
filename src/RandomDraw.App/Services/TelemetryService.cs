using System.Text.Json;
using RandomDraw_App.Models;

namespace RandomDraw_App.Services;

/// <summary>Writes self-measured reveal cadence evidence under LocalState/telemetry.</summary>
public sealed class TelemetryService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public void Record(AnimationReport report)
    {
        try
        {
            var last = AppStoragePaths.ForFile("telemetry", "last-animation.json");
            var history = AppStoragePaths.ForFile("telemetry", "animation-history.jsonl");
            File.WriteAllText(last, JsonSerializer.Serialize(report, JsonOptions));

            var line = JsonSerializer.Serialize(report, JsonOptions)
                .Replace("\r", " ")
                .Replace("\n", " ");
            File.AppendAllText(history, line + Environment.NewLine);
        }
        catch
        {
            // A diagnostic sidecar must never break the product interaction.
        }
    }
}
