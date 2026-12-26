using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using RandomDraw_App.Animations;
using RandomDraw_App.Models;
using RandomDraw_App.Services;
using RandomDraw_App.ViewModels;
using RandomDraw.Core.Models;
using RandomDraw.Rendering;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace RandomDraw_App;

/// <summary>
/// Hosts the React + liquid-glass-react interface inside an opaque WebView2 and keeps the
/// existing C# view model as the single authority for draws, history, settings and decisions.
/// The browser layer only renders immutable state snapshots, presentation frames and requests.
/// </summary>
public sealed partial class GlassHostPage : Page
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly MainViewModel _vm = new();
    private readonly DrawAnimator _animator = new();
    private readonly UISettings _uiSettings = new();
    private readonly List<Dictionary<string, object?>> _historyDto = new(100);
    private TileDto[] _frameTiles = Array.Empty<TileDto>();
    private bool _initialized;
    private bool _isClosing;
    private bool _canPost;
    private int _degradeEvents;
    private string _activeStartTier = string.Empty;

    public GlassHostPage()
    {
        InitializeComponent();
        _vm.Changed += ViewModel_Changed;
        _animator.Frame += Animator_Frame;
        _animator.Completed += Animator_Completed;
        _animator.SlowFramesSustained += Animator_SlowFramesSustained;
        Loaded += GlassHostPage_Loaded;
        Unloaded += GlassHostPage_Unloaded;
    }

    private async void GlassHostPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        try
        {
            _vm.UpdateSystemAnimations(_uiSettings.AnimationsEnabled);

            // Explicit user-data folder + CreateWithOptionsAsync are required by this
            // WinUI projection; the parameterless EnsureCoreWebView2Async path crashes.
            string dataDir = Path.Combine(AppStoragePaths.Root, "WebView2");
            Directory.CreateDirectory(dataDir);
            // Renderer accessibility keeps the HTML controls reachable for screen readers and
            // UIA-based verification (the default Chromium tree only exposes an opaque group).
            var environmentOptions = new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments = "--force-renderer-accessibility",
            };
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateWithOptionsAsync(null, dataDir, environmentOptions);
            await GlassWebView.EnsureCoreWebView2Async(environment);

            if (_isClosing)
            {
                return;
            }

            GlassWebView.DefaultBackgroundColor = Color.FromArgb(255, 10, 12, 14);
            CoreWebView2 core = GlassWebView.CoreWebView2;
            core.Settings.IsWebMessageEnabled = true;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.WebMessageReceived += Core_WebMessageReceived;
            core.NavigationCompleted += Core_NavigationCompleted;

            string assets = Path.Combine(AppContext.BaseDirectory, "GlassAssets");
            if (!File.Exists(Path.Combine(assets, "index.html")))
            {
                throw new FileNotFoundException("GlassAssets/index.html was not found next to the application.", assets);
            }

            core.SetVirtualHostNameToFolderMapping(
                "randomdraw.glass",
                assets,
                CoreWebView2HostResourceAccessKind.Allow);
            _canPost = true;
            core.Navigate("https://randomdraw.glass/index.html");
        }
        catch (Exception ex)
        {
            ShowHostError(ex);
        }
    }

    private void GlassHostPage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        _isClosing = true;
        _canPost = false;
        _vm.Changed -= ViewModel_Changed;
        _animator.Frame -= Animator_Frame;
        _animator.Completed -= Animator_Completed;
        _animator.SlowFramesSustained -= Animator_SlowFramesSustained;
        _animator.Dispose();

        try
        {
            if (GlassWebView.CoreWebView2 is { } core)
            {
                core.WebMessageReceived -= Core_WebMessageReceived;
                core.NavigationCompleted -= Core_NavigationCompleted;
            }
            GlassWebView.Close();
        }
        catch
        {
            // The WebView may already have been torn down by the window.
        }
    }

    private void ShowHostError(Exception exception)
    {
        _canPost = false;
        HostErrorText.Text = $"{exception.GetType().Name}: {exception.Message}";
        HostErrorPanel.Visibility = Visibility.Visible;
    }

    private void Core_NavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (!args.IsSuccess && !_isClosing)
        {
            DispatcherQueue.TryEnqueue(() => ShowHostError(new InvalidOperationException($"WebView2 navigation failed: {args.WebErrorStatus}.")));
        }
    }

    private void ViewModel_Changed() => SendState();

    private void SendState()
    {
        if (!_canPost || _isClosing)
        {
            return;
        }

        try
        {
            string json = JsonSerializer.Serialize(BuildState(), JsonOptions);
            GlassWebView.CoreWebView2.PostWebMessageAsString(json);
        }
        catch
        {
            // A closed or navigating WebView must never take the native authority down.
        }
    }

    private void Core_WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            string? raw = args.TryGetWebMessageAsString();
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > 32_768)
            {
                return;
            }

            using JsonDocument document = JsonDocument.Parse(raw);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out JsonElement type)
                || type.GetString() != "action"
                || !root.TryGetProperty("action", out JsonElement actionElement))
            {
                return;
            }

            HandleAction(actionElement.GetString() ?? string.Empty, root);
        }
        catch
        {
            // Ignore malformed, duplicated or stale browser messages; native state stays intact.
        }
    }

    private void HandleAction(string action, JsonElement root)
    {
        if (_isClosing)
        {
            return;
        }

        switch (action)
        {
            case "hello":
                SendState();
                break;
            case "primary":
                PrimaryAction();
                break;
            case "skip":
                if (_vm.IsAnimating)
                {
                    _animator.CompleteNow();
                }
                break;
            case "secondary":
                SecondaryAction();
                break;
            case "resetRound":
                _vm.ResetRound();
                break;
            case "clearHistory":
                _vm.ClearHistory();
                break;
            case "toggleUnique":
                _vm.AllowDuplicates = !_vm.AllowDuplicates;
                break;
            case "setMin":
                _vm.MinText = ReadValue(root);
                break;
            case "setMax":
                _vm.MaxText = ReadValue(root);
                break;
            case "setCount":
                _vm.CountText = ReadValue(root);
                break;
            case "stepCount":
                if (root.TryGetProperty("delta", out JsonElement delta) && delta.TryGetInt32(out int amount))
                {
                    _vm.StepCount(Math.Clamp(amount, -1, 1));
                }
                break;
            case "copy":
                CopyCurrentResult();
                break;
            case "applySettings":
                ApplySettingsFrom(root);
                break;
        }
    }

    private void PrimaryAction()
    {
        switch (_vm.Phase)
        {
            case SessionPhase.Rolling:
                _animator.Pause();
                _vm.PauseDraw();
                break;
            case SessionPhase.Paused:
                _vm.ResumeDraw();
                _animator.Resume();
                break;
            default:
                StartDrawCore();
                break;
        }
    }

    private void SecondaryAction()
    {
        if (_vm.IsAnimating)
        {
            _animator.CompleteNow();
        }
        else if (_vm.Phase == SessionPhase.Revealed && _vm.AllowDuplicates)
        {
            _vm.ResetRound();
        }
    }

    private void StartDrawCore()
    {
        if (_vm.IsAnimating || !_vm.CanDraw)
        {
            return;
        }

        _vm.UpdateSystemAnimations(_uiSettings.AnimationsEnabled);
        _degradeEvents = 0;
        string startTier = _vm.EffectiveProfile.Tier.ToString();
        int fpsCap = _vm.EffectiveProfile.FpsCap;
        _activeStartTier = startTier;

        TransitTimeline? timeline = _vm.StartDraw();
        if (timeline is null)
        {
            return;
        }

        int resultCount = _vm.PendingResult?.Values.Length ?? timeline.SelectedCount;
        if (_vm.IsReduceMotionActive)
        {
            _vm.Reveal();
            _vm.RecordReport(new AnimationReport
            {
                Timestamp = DateTimeOffset.Now,
                StartTier = startTier,
                EndTier = _vm.EffectiveProfile.Tier.ToString(),
                TargetFps = fpsCap,
                ResultCount = resultCount,
                TileCount = timeline.TileCount,
                TimelineMs = 0,
                ActiveMs = 0,
                RenderedFrames = 1,
                AverageFrameMs = 0,
                P95FrameMs = 0,
                MaxFrameMs = 0,
                WasPaused = false,
                WasSkipped = false,
                WasReducedMotion = true,
                WasAdaptivelyReduced = false,
                Note = "Reduced motion: the fixed result was revealed without sweep or flips.",
            });
            return;
        }

        _animator.Begin(timeline.DurationMs, fpsCap, startTier, resultCount, timeline.TileCount);
    }

    private void Animator_Frame(double timeMs)
    {
        if (!_canPost || _isClosing)
        {
            return;
        }

        TransitTimeline? timeline = _vm.PendingTimeline;
        if (timeline is null)
        {
            return;
        }

        try
        {
            if (_frameTiles.Length != timeline.TileCount)
            {
                _frameTiles = new TileDto[timeline.TileCount];
            }

            for (int i = 0; i < timeline.TileCount; i++)
            {
                TileVisual visual = timeline.GetTileVisual(i, timeMs);
                _frameTiles[i] = new TileDto
                {
                    V = visual.Value,
                    From = (int)visual.FromStyle,
                    To = (int)visual.ToStyle,
                    Blend = visual.StyleBlend,
                    Flip = visual.FlipScaleY,
                    Lift = visual.Lift,
                    Tick = visual.TickAlpha,
                };
            }

            ScanRule rule = timeline.GetScanRule(timeMs);
            var frame = new FrameDto
            {
                Type = "frame",
                RuleVisible = rule.Visible,
                RuleX = rule.X,
                RuleOpacity = rule.Opacity,
                Tiles = _frameTiles,
            };
            GlassWebView.CoreWebView2.PostWebMessageAsString(JsonSerializer.Serialize(frame, JsonOptions));
        }
        catch
        {
            // A frame is cosmetic. A navigation or teardown must not stop the native clock.
        }
    }

    private void Animator_Completed(AnimationReport report)
    {
        if (_isClosing)
        {
            return;
        }

        string endTier = _vm.EffectiveProfile.Tier.ToString();
        AnimationReport finalReport = report with
        {
            EndTier = endTier,
            WasAdaptivelyReduced = _degradeEvents > 0,
        };
        _degradeEvents = 0;
        if (_vm.Reveal())
        {
            _vm.RecordReport(finalReport);
        }
    }

    private void Animator_SlowFramesSustained()
    {
        if (_isClosing || _vm.Phase != SessionPhase.Rolling)
        {
            return;
        }

        if (_vm.TryDegradeTier(out QualityProfile profile))
        {
            _degradeEvents++;
            _animator.ChangeFrameTarget(profile.FpsCap);
        }
    }

    private void ApplySettingsFrom(JsonElement root)
    {
        if (_vm.IsAnimating
            || !root.TryGetProperty("preference", out JsonElement preferenceElement)
            || !preferenceElement.TryGetInt32(out int preferenceValue)
            || preferenceValue < 0
            || preferenceValue > 4
            || !root.TryGetProperty("reduceMotion", out JsonElement reduceElement)
            || (reduceElement.ValueKind != JsonValueKind.True && reduceElement.ValueKind != JsonValueKind.False))
        {
            return;
        }

        _vm.ApplySettings(
            (QualityPreference)preferenceValue,
            reduceElement.GetBoolean(),
            _uiSettings.AnimationsEnabled);
    }

    private void CopyCurrentResult()
    {
        DrawResult? result = _vm.CurrentResult;
        if (result is null || result.Values.Length == 0)
        {
            return;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(string.Join("、", result.Values));
            Clipboard.SetContent(package);
        }
        catch
        {
            // Clipboard contention is transient; the immutable result remains in native state.
        }
    }

    private static string ReadValue(JsonElement root)
    {
        if (!root.TryGetProperty("value", out JsonElement value))
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : value.ValueKind == JsonValueKind.Null
                ? string.Empty
                : value.GetRawText();
    }

    private Dictionary<string, object?> BuildState()
    {
        string phase = _vm.Phase switch
        {
            SessionPhase.Rolling => "rolling",
            SessionPhase.Paused => "paused",
            SessionPhase.Revealed => "revealed",
            _ => "idle",
        };

        DrawResult? result = _vm.CurrentResult;
        Dictionary<string, object?>? currentResult = null;
        if (result is not null)
        {
            currentResult = new Dictionary<string, object?>
            {
                ["values"] = result.Values,
                ["count"] = result.Values.Length,
                ["requestLine"] = FormatRequestLine(
                    result.Request.MinValue,
                    result.Request.MaxValue,
                    result.Request.Count,
                    result.Request.Mode == DrawMode.AllowDuplicates),
                ["remainingAfter"] = result.RemainingAfter,
            };
        }

        _historyDto.Clear();
        foreach (HistoryEntry entry in _vm.History)
        {
            _historyDto.Add(new Dictionary<string, object?>
            {
                ["timeLabel"] = entry.TimeLabel,
                ["requestLine"] = entry.RequestLine,
                ["previewLine"] = entry.PreviewLine(30),
                ["values"] = entry.Values,
                ["timestamp"] = entry.Timestamp.ToString("O", CultureInfo.InvariantCulture),
            });
        }

        return new Dictionary<string, object?>
        {
            ["type"] = "state",
            ["phase"] = phase,
            ["minText"] = _vm.MinText,
            ["maxText"] = _vm.MaxText,
            ["countText"] = _vm.CountText,
            ["canDecreaseCount"] = _vm.CanDecreaseCount,
            ["canIncreaseCount"] = _vm.CanIncreaseCount,
            ["inputsEnabled"] = _vm.InputsEnabled,
            ["headerActionsEnabled"] = _vm.HeaderActionsEnabled,
            ["allowDuplicates"] = _vm.AllowDuplicates,
            ["modeCaption"] = _vm.ModeCaption,
            ["validationMessage"] = _vm.ValidationMessage,
            ["primaryEnabled"] = _vm.PrimaryEnabled,
            ["primaryLabel"] = _vm.PrimaryLabel,
            ["secondaryVisible"] = _vm.ShowSecondaryButton,
            ["secondaryLabel"] = _vm.SecondaryLabel,
            ["roundDrawCount"] = _vm.RoundDrawCount,
            ["appliedMin"] = _vm.AppliedMinimum,
            ["appliedMax"] = _vm.AppliedMaximum,
            ["stageMeta"] = _vm.StageMeta,
            ["stageStatus"] = _vm.StageStatusLabel,
            ["effectiveTier"] = (int)_vm.EffectiveProfile.Tier,
            ["recommendedTier"] = _vm.RecommendedTier.ToString(),
            ["qualityPreference"] = (int)_vm.QualityPreference,
            ["userReduceMotion"] = _vm.UserReduceMotion,
            ["reduceMotion"] = _vm.IsReduceMotionActive,
            ["hardwareSummary"] = _vm.HardwareSummary,
            ["settingsAutoLine"] = _vm.SettingsAutoLine,
            ["lastCadenceText"] = _vm.LastCadenceText,
            ["currentResult"] = currentResult,
            ["history"] = _historyDto.ToArray(),
            ["staticTiles"] = BuildStaticTiles(result),
        };
    }

    private object BuildStaticTiles(DrawResult? result)
    {
        var tiles = new List<Dictionary<string, object?>>(44);
        bool sparse = _vm.AppliedRangeSize > 44;
        if (sparse)
        {
            for (int i = 0; i < 44; i++)
            {
                int? value = result is not null && i < result.Values.Length ? result.Values[i] : null;
                tiles.Add(new Dictionary<string, object?> { ["v"] = value, ["s"] = value is null ? 0 : 1 });
            }
            return tiles;
        }

        var selected = result is null ? new HashSet<int>() : new HashSet<int>(result.Values);
        for (int value = _vm.AppliedMinimum; value <= _vm.AppliedMaximum; value++)
        {
            int style = selected.Contains(value)
                ? 1
                : (!_vm.AllowDuplicates && _vm.SpentValues.Contains(value) ? 2 : 0);
            tiles.Add(new Dictionary<string, object?> { ["v"] = value, ["s"] = style });
        }

        return tiles;
    }

    private static string FormatRequestLine(int minimum, int maximum, int count, bool allowDuplicates) =>
        string.Format(
            CultureInfo.InvariantCulture,
            "{0:N0}–{1:N0} · {2:N0} 个 · {3}",
            minimum,
            maximum,
            count,
            allowDuplicates ? "允许重复" : "不重复");

    private sealed class FrameDto
    {
        public string Type { get; init; } = "frame";

        public bool RuleVisible { get; init; }

        public float RuleX { get; init; }

        public float RuleOpacity { get; init; }

        public TileDto[] Tiles { get; init; } = Array.Empty<TileDto>();
    }

    private struct TileDto
    {
        public int? V { get; set; }

        public int From { get; set; }

        public int To { get; set; }

        public float Blend { get; set; }

        public float Flip { get; set; }

        public float Lift { get; set; }

        public float Tick { get; set; }
    }
}
