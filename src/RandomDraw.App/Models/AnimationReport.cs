using System.Text.Json.Serialization;

namespace RandomDraw_App.Models;

/// <summary>
/// Self-measured UI-thread frame cadence for one reveal. The numbers describe intervals between
/// delivered UI frames (a cadence), not a GPU timestamp or a hardware-level FPS counter.
/// </summary>
public sealed record AnimationReport
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;

    public string StartTier { get; init; } = string.Empty;

    public string EndTier { get; init; } = string.Empty;

    public int TargetFps { get; init; }

    public int ResultCount { get; init; }

    public int TileCount { get; init; }

    public double TimelineMs { get; init; }

    public double ActiveMs { get; init; }

    public int RenderedFrames { get; init; }

    public double AverageFrameMs { get; init; }

    public double P95FrameMs { get; init; }

    public double MaxFrameMs { get; init; }

    public bool WasPaused { get; init; }

    public bool WasSkipped { get; init; }

    public bool WasReducedMotion { get; init; }

    public bool WasAdaptivelyReduced { get; init; }

    public string Note { get; init; } = string.Empty;

    [JsonIgnore]
    public double CadenceFps => AverageFrameMs > 0 ? 1000.0 / AverageFrameMs : 0;
}
