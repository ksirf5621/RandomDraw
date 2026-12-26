using System.Globalization;
using System.Security.Cryptography;
using RandomDraw.Core.Algorithms;
using RandomDraw.Core.Models;
using RandomDraw.Core.Random;
using RandomDraw.Rendering;
using RandomDraw_App.Models;
using RandomDraw_App.Services;

namespace RandomDraw_App.ViewModels;

/// <summary>
/// Owns the draw round, validation, history and effective quality. The page starts/stops the
/// presentation clock; the random result itself is always produced here before a timeline exists.
/// </summary>
public sealed class MainViewModel
{
    private const int HistoryLimit = 100;
    private const int MinRangeValue = 1;
    private const int MaxRangeValue = 1_000_000;
    private const int MinCountValue = 1;
    private const int MaxCountValue = 10_000;

    private readonly RandomDrawSession _session = new();
    private readonly SettingsService _settingsService = new();
    private readonly HistoryService _historyService = new();
    private readonly TelemetryService _telemetryService = new();
    private readonly List<HistoryEntry> _history;
    private readonly HashSet<int> _spent = new();

    private AppSettings _settings;
    private QualityProfile _effectiveProfile;
    private QualityTier _recommendedTier;
    private bool _systemAnimationsEnabled = true;
    private SessionPhase _phase = SessionPhase.Idle;

    private string _minText = "1";
    private string _maxText = "44";
    private string _countText = "1";
    private bool _allowDuplicates;

    private int _appliedMin = 1;
    private int _appliedMax = 44;
    private int _appliedCount = 1;
    private bool _appliedAllowDuplicates;

    private string _validationMessage = string.Empty;
    private bool _canDraw = true;

    private DrawResult? _currentResult;
    private DrawResult? _pendingResult;
    private TransitTimeline? _pendingTimeline;
    private int _roundDrawCount;
    private bool _wasAdaptivelyReduced;
    private AnimationReport? _lastReport;

    public MainViewModel()
    {
        Hardware = HardwareProbe.Probe();
        _recommendedTier = QualityProfiles.Recommend(Hardware);
        _settings = _settingsService.Load();
        _effectiveProfile = ResolveProfile(_settings.QualityPreference);
        _history = _historyService.Load();
        if (_history.Count > HistoryLimit)
        {
            _history.RemoveRange(HistoryLimit, _history.Count - HistoryLimit);
        }

        ReevaluateInputs(notify: false);
    }

    public event Action? Changed;

    public HardwareInfo Hardware { get; }

    public IReadOnlyList<HistoryEntry> History => _history;

    public QualityPreference QualityPreference => _settings.QualityPreference;

    public bool UserReduceMotion => _settings.ReduceMotion;

    public bool IsReduceMotionActive => _settings.ReduceMotion || !_systemAnimationsEnabled;

    public QualityTier RecommendedTier => _recommendedTier;

    public QualityProfile EffectiveProfile => _effectiveProfile;

    public SessionPhase Phase => _phase;

    public bool IsAnimating => _phase is SessionPhase.Rolling or SessionPhase.Paused;

    public bool InputsEnabled => _phase is SessionPhase.Idle or SessionPhase.Revealed;

    public bool HeaderActionsEnabled => InputsEnabled;

    public bool AllowDuplicates
    {
        get => _allowDuplicates;
        set
        {
            if (IsAnimating || _allowDuplicates == value)
            {
                return;
            }

            _allowDuplicates = value;
            ReevaluateInputs();
        }
    }

    public string MinText
    {
        get => _minText;
        set
        {
            var next = value ?? string.Empty;
            if (IsAnimating || _minText == next)
            {
                return;
            }

            _minText = next;
            ReevaluateInputs();
        }
    }

    public string MaxText
    {
        get => _maxText;
        set
        {
            var next = value ?? string.Empty;
            if (IsAnimating || _maxText == next)
            {
                return;
            }

            _maxText = next;
            ReevaluateInputs();
        }
    }

    public string CountText
    {
        get => _countText;
        set
        {
            var next = value ?? string.Empty;
            if (IsAnimating || _countText == next)
            {
                return;
            }

            _countText = next;
            ReevaluateInputs();
        }
    }

    public string ValidationMessage => _validationMessage;

    public bool CanDraw => _canDraw;

    public DrawResult? CurrentResult => _currentResult;

    public DrawResult? PendingResult => _pendingResult;

    public TransitTimeline? PendingTimeline => _pendingTimeline;

    public int RoundDrawCount => _roundDrawCount;

    public bool WasAdaptivelyReduced => _wasAdaptivelyReduced;

    public AnimationReport? LastReport => _lastReport;

    public int AppliedRangeSize => _appliedMax - _appliedMin + 1;
    public int AppliedMinimum => _appliedMin;
    public int AppliedMaximum => _appliedMax;
    public IReadOnlyCollection<int> SpentValues => _spent;

    public string PrimaryLabel => _phase switch
    {
        SessionPhase.Rolling => "暂停",
        SessionPhase.Paused => "继续",
        SessionPhase.Revealed => "再抽一次",
        _ => "抽取",
    };

    public bool PrimaryEnabled => IsAnimating || _canDraw;

    public string SecondaryLabel => IsAnimating ? "直接揭晓" : "重置本轮";

    public bool ShowSecondaryButton => _phase != SessionPhase.Idle;

    public bool ShowTrustLine => _phase == SessionPhase.Idle;

    public string StageStatusLabel => _phase switch
    {
        SessionPhase.Rolling => "抽取中",
        SessionPhase.Paused => "已暂停",
        SessionPhase.Revealed => "已揭晓",
        _ => "待抽取",
    };

    public string StageMeta =>
        $"{_appliedMin:N0}–{_appliedMax:N0} · {_appliedCount:N0} 个 · {(_appliedAllowDuplicates ? "允许重复" : "不重复")}";

    public string ModeCaption => _allowDuplicates
        ? "每次独立抽取，结果可以重复；不保留已用数字。"
        : "本轮内每个数字只出现一次；已抽出的数字留在盘面。";

    public string SettingsAutoLine
    {
        get
        {
            var recommendation = QualityProfiles.FromTier(_recommendedTier).DisplayName;
            return _settings.QualityPreference == QualityPreference.Auto
                ? $"根据当前硬件推荐：{recommendation}"
                : $"自动推荐：{recommendation}；当前为手动选择。";
        }
    }

    public string HardwareSummary => $"{Hardware.CpuAndMemoryLine}\n{Hardware.GraphicsLine}";

    public bool ReduceMotionToggleValue => _settings.ReduceMotion;

    public string LastCadenceText
    {
        get
        {
            if (_lastReport is null)
            {
                return "尚无采样";
            }

            if (_lastReport.WasReducedMotion)
            {
                return "减少动效：已直接揭晓（未采样帧节拍）";
            }

            if (_lastReport.WasSkipped)
            {
                return "上次已直接揭晓（不纳入帧节拍参考）";
            }

            return $"上次 UI 帧节拍：平均 {_lastReport.AverageFrameMs:0.0} ms · {_lastReport.CadenceFps:0} fps · 目标 {_lastReport.TargetFps} fps";
        }
    }

    public bool CanIncreaseCount
    {
        get
        {
            if (!InputsEnabled || !TryParseCount(_countText, out var count))
            {
                return false;
            }

            if (count >= MaxCountValue)
            {
                return false;
            }

            return _allowDuplicates || count < GetNoRepeatCountCeiling();
        }
    }

    public bool CanDecreaseCount =>
        InputsEnabled && TryParseCount(_countText, out var count) && count > MinCountValue;

    public TransitTimeline? StartDraw()
    {
        if (IsAnimating || !_canDraw || !TryBuildRequest(out var request))
        {
            return null;
        }

        try
        {
            var result = _session.Draw(request);
            var priorSelected = _currentResult?.Values.ToArray() ?? Array.Empty<int>();
            var priorSpent = _spent.OrderBy(value => value).ToArray();
            var cosmeticSeed = RandomNumberGenerator.GetInt32(int.MaxValue - 1);
            var timeline = new TransitTimeline(
                request.MinValue,
                request.MaxValue,
                result.Values,
                priorSelected,
                priorSpent,
                request.Mode == DrawMode.AllowDuplicates,
                cosmeticSeed);

            _pendingResult = result;
            _pendingTimeline = timeline;
            _wasAdaptivelyReduced = false;
            _phase = SessionPhase.Rolling;
            NotifyChanged();
            return timeline;
        }
        catch (DrawValidationException exception)
        {
            _validationMessage = FormatError(exception.Error);
            _canDraw = false;
            NotifyChanged();
            return null;
        }
        catch (InvalidOperationException)
        {
            _validationMessage = "随机源返回了无效结果，请重试。";
            _canDraw = false;
            NotifyChanged();
            return null;
        }
    }

    public void PauseDraw()
    {
        if (_phase != SessionPhase.Rolling)
        {
            return;
        }

        _phase = SessionPhase.Paused;
        NotifyChanged();
    }

    public void ResumeDraw()
    {
        if (_phase != SessionPhase.Paused)
        {
            return;
        }

        _phase = SessionPhase.Rolling;
        NotifyChanged();
    }

    /// <summary>Commits the already-fixed pending result. Safe to call once; later calls do nothing.</summary>
    public bool Reveal()
    {
        if (_phase is not (SessionPhase.Rolling or SessionPhase.Paused) || _pendingResult is null)
        {
            return false;
        }

        var result = _pendingResult;
        if (_allowDuplicates)
        {
            _spent.Clear();
        }
        else
        {
            foreach (var value in result.Values)
            {
                _spent.Add(value);
            }
        }

        _currentResult = result;
        _roundDrawCount++;
        _history.Insert(0, new HistoryEntry
        {
            Timestamp = DateTimeOffset.Now,
            Minimum = result.Request.MinValue,
            Maximum = result.Request.MaxValue,
            Count = result.Request.Count,
            AllowDuplicates = result.Request.Mode == DrawMode.AllowDuplicates,
            Values = result.Values.ToArray(),
            RemainingAfter = result.RemainingAfter,
        });
        if (_history.Count > HistoryLimit)
        {
            _history.RemoveRange(HistoryLimit, _history.Count - HistoryLimit);
        }

        _historyService.Save(_history);
        _pendingResult = null;
        _pendingTimeline = null;
        _phase = SessionPhase.Revealed;
        ReevaluateInputs();
        return true;
    }

    public void ResetRound()
    {
        if (IsAnimating)
        {
            return;
        }

        _session.Reset();
        _currentResult = null;
        _pendingResult = null;
        _pendingTimeline = null;
        _spent.Clear();
        _roundDrawCount = 0;
        _wasAdaptivelyReduced = false;
        _phase = SessionPhase.Idle;
        ReevaluateInputs();
    }

    public void ClearHistory()
    {
        if (_history.Count == 0)
        {
            return;
        }

        _history.Clear();
        _historyService.Save(_history);
        NotifyChanged();
    }

    public void StepCount(int delta)
    {
        if (delta == 0 || !TryParseCount(_countText, out var count))
        {
            return;
        }

        if (delta > 0 && !CanIncreaseCount)
        {
            return;
        }

        if (delta < 0 && !CanDecreaseCount)
        {
            return;
        }

        var next = Math.Clamp(count + delta, MinCountValue, MaxCountValue);
        CountText = next.ToString(CultureInfo.InvariantCulture);
    }

    public void ApplySettings(QualityPreference preference, bool reduceMotion, bool systemAnimationsEnabled)
    {
        if (IsAnimating)
        {
            return;
        }

        _settings.QualityPreference = Enum.IsDefined(preference) ? preference : QualityPreference.Auto;
        _settings.ReduceMotion = reduceMotion;
        _systemAnimationsEnabled = systemAnimationsEnabled;
        _settingsService.Save(_settings);
        _effectiveProfile = ResolveProfile(_settings.QualityPreference);
        _wasAdaptivelyReduced = false;
        NotifyChanged();
    }

    public void UpdateSystemAnimations(bool animationsEnabled)
    {
        if (_systemAnimationsEnabled == animationsEnabled)
        {
            return;
        }

        _systemAnimationsEnabled = animationsEnabled;
        NotifyChanged();
    }

    /// <summary>Steps Ultra→High→Balanced→Lite only while rolling; persisted preference is untouched.</summary>
    public bool TryDegradeTier(out QualityProfile profile)
    {
        profile = _effectiveProfile;
        if (_phase != SessionPhase.Rolling || _effectiveProfile.Tier == QualityTier.Lite)
        {
            return false;
        }

        var nextTier = (QualityTier)((int)_effectiveProfile.Tier - 1);
        _effectiveProfile = QualityProfiles.FromTier(nextTier);
        _wasAdaptivelyReduced = true;
        profile = _effectiveProfile;
        NotifyChanged();
        return true;
    }

    public void RecordReport(AnimationReport report)
    {
        _lastReport = report;
        _telemetryService.Record(report);
        NotifyChanged();
    }

    private QualityProfile ResolveProfile(QualityPreference preference) =>
        preference == QualityPreference.Auto
            ? QualityProfiles.FromTier(_recommendedTier)
            : QualityProfiles.FromTier(QualityProfiles.ToTier(preference));

    private void ReevaluateInputs(bool notify = true)
    {
        string? error = null;
        var minimum = 0;
        var maximum = 0;
        var rangeOk = TryParseRange(_minText, out minimum)
            && TryParseRange(_maxText, out maximum);
        var countOk = TryParseCount(_countText, out var count);

        if (!rangeOk)
        {
            error = "请输入 1–1,000,000 之间的整数";
        }
        else if (minimum > maximum)
        {
            error = "最小值不能大于最大值";
        }
        else if (!countOk)
        {
            error = "数量需为 1–10,000 之间的整数";
        }
        else if (!_allowDuplicates && count > (long)maximum - minimum + 1)
        {
            error = $"不重复模式下，数量不能超过范围大小（{(long)maximum - minimum + 1:N0}）";
        }

        if (error is null && rangeOk && countOk)
        {
            var mode = _allowDuplicates ? DrawMode.AllowDuplicates : DrawMode.WithoutReplacement;
            var request = new DrawRequest(minimum, maximum, count, mode);
            var rangeOrModeChanged = minimum != _appliedMin
                || maximum != _appliedMax
                || _allowDuplicates != _appliedAllowDuplicates;

            if (rangeOrModeChanged)
            {
                _session.Reset();
                _currentResult = null;
                _pendingResult = null;
                _pendingTimeline = null;
                _spent.Clear();
                _roundDrawCount = 0;
                _wasAdaptivelyReduced = false;
                _phase = SessionPhase.Idle;
            }

            _appliedMin = minimum;
            _appliedMax = maximum;
            _appliedCount = count;
            _appliedAllowDuplicates = _allowDuplicates;

            if (!_allowDuplicates)
            {
                var remaining = _session.GetRemaining(request);
                if (remaining is int left && left < count)
                {
                    error = left == 0
                        ? "本轮数字已抽完，可重置本轮或调整范围"
                        : $"本轮仅剩 {left:N0} 个数字，可减小数量或重置本轮";
                }
            }
        }

        _validationMessage = error ?? string.Empty;
        _canDraw = error is null && countOk && rangeOk && _phase is SessionPhase.Idle or SessionPhase.Revealed;
        if (notify)
        {
            NotifyChanged();
        }
    }

    private bool TryBuildRequest(out DrawRequest request)
    {
        if (TryParseRange(_minText, out var minimum)
            && TryParseRange(_maxText, out var maximum)
            && TryParseCount(_countText, out var count)
            && minimum <= maximum
            && (_allowDuplicates || count <= (long)maximum - minimum + 1))
        {
            request = new DrawRequest(
                minimum,
                maximum,
                count,
                _allowDuplicates ? DrawMode.AllowDuplicates : DrawMode.WithoutReplacement);
            return true;
        }

        request = DrawRequest.Default;
        return false;
    }

    private int GetNoRepeatCountCeiling()
    {
        if (_appliedAllowDuplicates)
        {
            return MaxCountValue;
        }

        var currentMode = _allowDuplicates ? DrawMode.AllowDuplicates : DrawMode.WithoutReplacement;
        int remaining = _session.GetRemaining(new DrawRequest(_appliedMin, _appliedMax, 1, currentMode))
            ?? _appliedMax - _appliedMin + 1;
        return Math.Clamp(remaining, 0, Math.Min(MaxCountValue, _appliedMax - _appliedMin + 1));
    }

    private static bool TryParseRange(string text, out int value)
    {
        value = 0;
        return !string.IsNullOrWhiteSpace(text)
            && int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= MinRangeValue
            && value <= MaxRangeValue;
    }

    private static bool TryParseCount(string text, out int value)
    {
        value = 0;
        return !string.IsNullOrWhiteSpace(text)
            && int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= MinCountValue
            && value <= MaxCountValue;
    }

    private static string FormatError(DrawValidationError error) => error.Code switch
    {
        DrawErrorCode.RangeReversed => "最小值不能大于最大值",
        DrawErrorCode.RangeTooLarge => "范围过大，请缩小数字区间",
        DrawErrorCode.CountNotPositive => "数量必须大于 0",
        DrawErrorCode.CountTooLarge => "数量超出上限（10,000）",
        DrawErrorCode.CountExceedsRange => "不重复模式下，数量不能超过范围大小",
        DrawErrorCode.InsufficientRemaining => $"本轮仅剩 {error.Available ?? 0:N0} 个数字，可减小数量或重置本轮",
        DrawErrorCode.InvalidMode => "抽取模式无效",
        _ => "当前设置无法抽取",
    };

    private void NotifyChanged() => Changed?.Invoke();
}
