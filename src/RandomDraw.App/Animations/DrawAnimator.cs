using System.Diagnostics;
using Microsoft.UI.Xaml.Media;
using RandomDraw_App.Models;

namespace RandomDraw_App.Animations;

/// <summary>
/// A small UI-thread presentation clock driven by CompositionTarget.Rendering. It owns no random
/// state: it only reports elapsed timeline positions and sampled cadence for the current reveal.
/// Pausing freezes the timeline; skipping evaluates the already-fixed end state.
/// </summary>
public sealed class DrawAnimator : IDisposable
{
    private const double HealthWindowMs = 1200;
    private const int MinimumHealthSamples = 20;
    private const int MaximumDegradesPerDraw = 2;

    private readonly Stopwatch _clock = new();
    private readonly List<double> _intervals = new();

    private bool _subscribed;
    private bool _running;
    private bool _paused;
    private bool _completed;
    private bool _disposed;
    private bool _wasPaused;

    private double _durationMs;
    private double _elapsedBaseMs;
    private double _resumeWallMs;
    private double _positionMs;
    private double _lastDeliveredWallMs = double.NaN;
    private double _lastIntervalSampleWallMs = double.NaN;
    private double _nextHealthCheckActiveMs = HealthWindowMs;
    private int _windowStartIndex;
    private int _degradeEvents;
    private int _fpsCap = 60;
    private int _frames;
    private string _startTier = string.Empty;
    private int _resultCount;
    private int _tileCount;

    public event Action<double>? Frame;

    public event Action<AnimationReport>? Completed;

    /// <summary>Raised when a full sampling window stays late. Fired at most twice per draw.</summary>
    public event Action? SlowFramesSustained;

    public bool IsRunning => _running;

    public bool IsPaused => _paused;

    public double PositionMs => _positionMs;

    public double DurationMs => _durationMs;

    /// <summary>The page calls Begin, then renders synchronously at t=0 before the first tick.</summary>
    public void Begin(
        double durationMs,
        int fpsCap,
        string startTier,
        int resultCount,
        int tileCount)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(DrawAnimator));
        }

        if (_running)
        {
            throw new InvalidOperationException("A draw animation is already running.");
        }

        _durationMs = Math.Max(0, durationMs);
        _fpsCap = Math.Max(1, fpsCap);
        _startTier = startTier;
        _resultCount = resultCount;
        _tileCount = tileCount;
        _running = true;
        _paused = false;
        _completed = false;
        _wasPaused = false;
        _elapsedBaseMs = 0;
        _resumeWallMs = 0;
        _positionMs = 0;
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
        _nextHealthCheckActiveMs = HealthWindowMs;
        _windowStartIndex = 0;
        _degradeEvents = 0;
        _frames = 0;
        _intervals.Clear();
        _clock.Restart();

        _frames = 1; // The synchronous t=0 frame.
        Frame?.Invoke(0);

        if (!_running)
        {
            return;
        }

        if (_durationMs <= 0)
        {
            CompleteInternal(skipped: false, activeMs: 0);
            return;
        }

        if (!_subscribed)
        {
            CompositionTarget.Rendering += OnRendering;
            _subscribed = true;
        }
    }

    public void Pause()
    {
        if (!_running || _paused || _completed)
        {
            return;
        }

        var now = _clock.Elapsed.TotalMilliseconds;
        _elapsedBaseMs = _elapsedBaseMs + (now - _resumeWallMs);
        _positionMs = Math.Clamp(_elapsedBaseMs, 0, _durationMs);
        _paused = true;
        _wasPaused = true;
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
    }

    public void Resume()
    {
        if (!_running || !_paused || _completed)
        {
            return;
        }

        _resumeWallMs = _clock.Elapsed.TotalMilliseconds;
        _paused = false;
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
        _windowStartIndex = _intervals.Count;
        _nextHealthCheckActiveMs = _elapsedBaseMs + HealthWindowMs;
    }

    /// <summary>Jumps to the already-computed end state and completes the animation once.</summary>
    public void CompleteNow()
    {
        if (!_running || _completed)
        {
            return;
        }

        var activeMs = CurrentActiveMs();
        _positionMs = _durationMs;
        _frames++;
        Frame?.Invoke(_durationMs);
        if (_completed)
        {
            return;
        }

        CompleteInternal(skipped: true, activeMs: activeMs);
    }

    /// <summary>Applies a lower frame target after an adaptive downgrade.</summary>
    public void ChangeFrameTarget(int fpsCap)
    {
        if (fpsCap <= 0)
        {
            return;
        }

        _fpsCap = fpsCap;
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
        _windowStartIndex = _intervals.Count;
        _nextHealthCheckActiveMs = CurrentActiveMs() + HealthWindowMs;
    }

    /// <summary>Stops sampling without committing a report (used when the page unloads).</summary>
    public void Cancel()
    {
        if (_completed && !_subscribed)
        {
            return;
        }

        _running = false;
        _paused = false;
        _completed = true;
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
        Unsubscribe();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Cancel();
        _disposed = true;
    }

    private void OnRendering(object? sender, object e)
    {
        if (!_running || _paused || _completed)
        {
            return;
        }

        var now = _clock.Elapsed.TotalMilliseconds;
        if (!double.IsNaN(_lastDeliveredWallMs))
        {
            var minimumInterval = 1000.0 / _fpsCap;
            if (now - _lastDeliveredWallMs < minimumInterval - 0.75)
            {
                return;
            }
        }

        _lastDeliveredWallMs = now;
        if (!double.IsNaN(_lastIntervalSampleWallMs))
        {
            var interval = now - _lastIntervalSampleWallMs;
            // A gap above 250 ms is an occlusion / stall event, not a useful cadence sample.
            if (interval > 0 && interval < 250)
            {
                _intervals.Add(interval);
            }
        }

        _lastIntervalSampleWallMs = now;
        var activeNow = CurrentActiveMs();
        _positionMs = Math.Clamp(activeNow, 0, _durationMs);
        _frames++;
        Frame?.Invoke(_positionMs);

        if (_completed)
        {
            return;
        }

        if (_positionMs >= _durationMs)
        {
            CompleteInternal(skipped: false, activeMs: activeNow);
            return;
        }

        CheckHealth(activeNow);
    }

    private void CheckHealth(double activeNow)
    {
        if (_degradeEvents >= MaximumDegradesPerDraw || activeNow < _nextHealthCheckActiveMs)
        {
            return;
        }

        var samples = _intervals.Count - _windowStartIndex;
        if (samples < MinimumHealthSamples)
        {
            return;
        }

        var sum = 0.0;
        for (var i = _windowStartIndex; i < _intervals.Count; i++)
        {
            sum += _intervals[i];
        }

        var average = sum / samples;
        var threshold = _fpsCap <= 30 ? 1000.0 / 24.0 : 1000.0 / 45.0;
        _windowStartIndex = _intervals.Count;
        _nextHealthCheckActiveMs = activeNow + HealthWindowMs;

        if (average > threshold)
        {
            _degradeEvents++;
            SlowFramesSustained?.Invoke();
        }
    }

    private double CurrentActiveMs()
    {
        if (_paused)
        {
            return _elapsedBaseMs;
        }

        return _elapsedBaseMs + (_clock.Elapsed.TotalMilliseconds - _resumeWallMs);
    }

    private void CompleteInternal(bool skipped, double activeMs)
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        _running = false;
        _paused = false;
        Unsubscribe();

        var average = 0.0;
        var p95 = 0.0;
        var max = 0.0;
        if (_intervals.Count > 0)
        {
            var sum = 0.0;
            foreach (var value in _intervals)
            {
                sum += value;
            }

            average = sum / _intervals.Count;
            var sorted = _intervals.OrderBy(value => value).ToArray();
            p95 = sorted[Math.Clamp((int)Math.Ceiling(sorted.Length * 0.95) - 1, 0, sorted.Length - 1)];
            max = sorted[^1];
        }

        var report = new AnimationReport
        {
            Timestamp = DateTimeOffset.Now,
            StartTier = _startTier,
            EndTier = _startTier,
            TargetFps = _fpsCap,
            ResultCount = _resultCount,
            TileCount = _tileCount,
            TimelineMs = _durationMs,
            ActiveMs = Math.Max(0, activeMs),
            RenderedFrames = _frames,
            AverageFrameMs = average,
            P95FrameMs = p95,
            MaxFrameMs = max,
            WasPaused = _wasPaused,
            WasSkipped = skipped,
            WasReducedMotion = false,
            WasAdaptivelyReduced = _degradeEvents > 0,
            Note = skipped
                ? "Direct reveal via skip; cadence excludes paused segments."
                : "UI-thread frame cadence sample between delivered CompositionTarget.Rendering frames; not a GPU timestamp.",
        };

        // Clear before invoking so a handler can immediately Begin the next reveal.
        _intervals.Clear();
        _lastDeliveredWallMs = double.NaN;
        _lastIntervalSampleWallMs = double.NaN;
        Completed?.Invoke(report);
    }

    private void Unsubscribe()
    {
        if (_subscribed)
        {
            CompositionTarget.Rendering -= OnRendering;
            _subscribed = false;
        }
    }
}
