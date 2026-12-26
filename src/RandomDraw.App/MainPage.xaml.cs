using System.Globalization;
using System.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using RandomDraw_App.Animations;
using RandomDraw_App.Models;
using RandomDraw_App.Rendering;
using RandomDraw_App.ViewModels;
using RandomDraw.Core.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace RandomDraw_App;

public sealed partial class MainPage : Page
{
    private readonly MainViewModel _vm = new();
    private readonly DrawAnimator _animator = new();
    private readonly TilePlateRenderer _renderer;
    private readonly UISettings _uiSettings = new();

    private readonly List<KeyboardAccelerator> _accelerators = new();
    private readonly Dictionary<KeyboardAccelerator, ShortcutKind> _shortcutKinds = new();
    private QualityTier? _appliedTier;
    private bool _isLoaded;
    private bool _uiRefresh;
    private bool _dialogOpen;
    private bool _isCompact;
    private DrawResult? _builtResult;
    private int _degradeEvents;
    private string _drawStartTier = string.Empty;

    public MainPage()
    {
        InitializeComponent();
        _renderer = new TilePlateRenderer(_vm.EffectiveProfile);

        _vm.Changed += ViewModel_Changed;
        _animator.Frame += Animator_Frame;
        _animator.Completed += Animator_Completed;
        _animator.SlowFramesSustained += Animator_SlowFramesSustained;

        Loaded += MainPage_Loaded;
        Unloaded += MainPage_Unloaded;
        SizeChanged += MainPage_SizeChanged;
    }

    private void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_isLoaded)
        {
            return;
        }

        _isLoaded = true;
        RegisterAccelerators();

        try
        {
            _vm.UpdateSystemAnimations(_uiSettings.AnimationsEnabled);
        }
        catch
        {
            // If the shell declines UISettings in this session, our in-app switch still works.
        }

        ApplyResponsiveLayout(ActualWidth, ActualHeight);
        ApplyProfileVisuals();
        SyncRendererStatic();
        UpdateAllUi();
        PrimaryButton.Focus(FocusState.Programmatic);
    }

    private void MainPage_Unloaded(object sender, RoutedEventArgs e)
    {
        if (!_isLoaded)
        {
            return;
        }

        _isLoaded = false;
        _animator.Cancel();
        _vm.Changed -= ViewModel_Changed;
        _animator.Frame -= Animator_Frame;
        _animator.Completed -= Animator_Completed;
        _animator.SlowFramesSustained -= Animator_SlowFramesSustained;
        foreach (var accelerator in _accelerators)
        {
            accelerator.Invoked -= Accelerator_Invoked;
        }

        _accelerators.Clear();
        _renderer.Dispose();
    }

    private void RegisterAccelerators()
    {
        if (_accelerators.Count > 0)
        {
            return;
        }

        var ctrlEnter = new KeyboardAccelerator { Key = VirtualKey.Enter, Modifiers = VirtualKeyModifiers.Control };
        var ctrlH = new KeyboardAccelerator { Key = VirtualKey.H, Modifiers = VirtualKeyModifiers.Control };
        var ctrlComma = new KeyboardAccelerator { Key = (VirtualKey)188, Modifiers = VirtualKeyModifiers.Control };
        var escape = new KeyboardAccelerator { Key = VirtualKey.Escape };
        var set = new (KeyboardAccelerator Accel, ShortcutKind Kind)[]
        {
            (ctrlEnter, ShortcutKind.Primary),
            (ctrlH, ShortcutKind.History),
            (ctrlComma, ShortcutKind.Settings),
            (escape, ShortcutKind.Dismiss),
        };

        foreach (var (accel, kind) in set)
        {
            accel.Invoked += Accelerator_Invoked;
            _shortcutKinds[accel] = kind;
            _accelerators.Add(accel);
            LayoutRoot.KeyboardAccelerators.Add(accel);
        }
    }

    private enum ShortcutKind
    {
        Primary,
        History,
        Settings,
        Dismiss,
    }

    private void Accelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (_dialogOpen || !_isLoaded)
        {
            return;
        }

        if (!_shortcutKinds.TryGetValue(sender, out var kind))
        {
            return;
        }

        switch (kind)
        {
            case ShortcutKind.Primary:
                if (_vm.Phase is SessionPhase.Idle or SessionPhase.Revealed)
                {
                    args.Handled = true;
                    HandlePrimaryAction();
                }
                else if (_vm.Phase == SessionPhase.Paused)
                {
                    args.Handled = true;
                    HandlePrimaryAction();
                }

                break;

            case ShortcutKind.History:
                if (_vm.HeaderActionsEnabled)
                {
                    args.Handled = true;
                    _ = ShowHistoryDialogAsync();
                }

                break;

            case ShortcutKind.Settings:
                if (_vm.HeaderActionsEnabled)
                {
                    args.Handled = true;
                    _ = ShowSettingsDialogAsync();
                }

                break;

            case ShortcutKind.Dismiss:
                if (_vm.IsAnimating)
                {
                    args.Handled = true;
                    SkipAnimation();
                }

                break;
        }
    }

    private void ViewModel_Changed()
    {
        if (!_isLoaded)
        {
            return;
        }

        ApplyProfileVisuals();
        if (_vm.Phase is SessionPhase.Idle or SessionPhase.Revealed && !_animator.IsRunning)
        {
            SyncRendererStatic();
        }

        UpdateAllUi();
    }

    private static Brush BrushResource(string key) => (Brush)Application.Current.Resources[key];

    private static FontFamily FontResource(string key) => (FontFamily)Application.Current.Resources[key];

    private void ApplyProfileVisuals()
    {
        var profile = _vm.EffectiveProfile;
        if (_appliedTier == profile.Tier)
        {
            return;
        }

        _appliedTier = profile.Tier;
        _renderer.SetProfile(profile);
        StageGlass.Background = BrushResource(profile.UsesRealtimeBlur ? "BrushStageRealtime" : "BrushStageStatic");
        RailGlass.Background = BrushResource(profile.UsesRealtimeBlur ? "BrushRailRealtime" : "BrushRailStatic");
    }

    private void SyncRendererStatic()
    {
        _renderer.SetStatic(
            _vm.AppliedMinimum,
            _vm.AppliedMaximum,
            _vm.SpentValues,
            _vm.CurrentResult?.Values);
        if (PlateCanvas is not null)
        {
            PlateCanvas.Invalidate();
        }
    }

    private void UpdateAllUi()
    {
        if (!_isLoaded)
        {
            return;
        }

        _uiRefresh = true;
        try
        {
            if (MinInput.Text != _vm.MinText)
            {
                MinInput.Text = _vm.MinText;
            }

            if (MaxInput.Text != _vm.MaxText)
            {
                MaxInput.Text = _vm.MaxText;
            }

            if (CountInput.Text != _vm.CountText)
            {
                CountInput.Text = _vm.CountText;
            }

            var unique = !_vm.AllowDuplicates;
            if (UniqueToggle.IsOn != unique)
            {
                UniqueToggle.IsOn = unique;
            }

            var inputsEnabled = _vm.InputsEnabled && !_dialogOpen;
            MinInput.IsEnabled = inputsEnabled;
            MaxInput.IsEnabled = inputsEnabled;
            CountInput.IsEnabled = inputsEnabled;
            UniqueToggle.IsEnabled = inputsEnabled;
            DecreaseCountButton.IsEnabled = inputsEnabled && _vm.CanDecreaseCount;
            IncreaseCountButton.IsEnabled = inputsEnabled && _vm.CanIncreaseCount;

            ValidationText.Text = _vm.ValidationMessage ?? string.Empty;
            ModeCaption.Text = _vm.ModeCaption;
            StageMeta.Text = _vm.StageMeta;
            StageStatus.Text = _vm.StageStatusLabel;
            StageStatusDot.Opacity = _vm.Phase == SessionPhase.Paused ? 0.45 : 1.0;

            var headerEnabled = _vm.HeaderActionsEnabled && !_dialogOpen;
            HistoryButton.IsEnabled = headerEnabled;
            SettingsButton.IsEnabled = headerEnabled;

            PrimaryButton.Content = _vm.PrimaryLabel;
            PrimaryButton.IsEnabled = _vm.PrimaryEnabled && !_dialogOpen;
            AutomationProperties.SetName(PrimaryButton, _vm.PrimaryLabel);

            SecondaryButton.Content = _vm.SecondaryLabel;
            SecondaryButton.Visibility = _vm.ShowSecondaryButton ? Visibility.Visible : Visibility.Collapsed;
            SecondaryButton.IsEnabled = !_dialogOpen;
            AutomationProperties.SetName(SecondaryButton, _vm.SecondaryLabel);
            TrustLine.Visibility = _vm.ShowTrustLine ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _uiRefresh = false;
        }

        UpdateResultWell();
    }

    private void UpdateResultWell()
    {
        var phase = _vm.Phase;
        var result = _vm.CurrentResult;
        var showingResult = result is not null;
        var showingPlaceholder = phase is SessionPhase.Rolling or SessionPhase.Paused && !showingResult;

        ResultEmpty.Visibility = phase == SessionPhase.Idle && !showingResult ? Visibility.Visible : Visibility.Collapsed;
        ResultPlaceholder.Visibility = showingPlaceholder ? Visibility.Visible : Visibility.Collapsed;
        ResultDisplay.Visibility = showingResult ? Visibility.Visible : Visibility.Collapsed;

        if (showingPlaceholder)
        {
            ResultPlaceholderTitle.Text = phase == SessionPhase.Paused ? "已暂停" : "正在揭晓…";
            ResultPlaceholderHint.Text = phase == SessionPhase.Paused
                ? "可以继续，或直接揭晓已锁定的结果"
                : "结果已经确定 · 扫描与翻转进行中";
            ResultMeta.Text = phase == SessionPhase.Paused ? "已暂停" : "抽取中";
            CopyResultButton.Visibility = Visibility.Collapsed;
            _builtResult = null;
            return;
        }

        if (!showingResult || result is null)
        {
            _builtResult = null;
            ResultMeta.Text = string.Empty;
            CopyResultButton.Visibility = Visibility.Collapsed;
            return;
        }

        if (!ReferenceEquals(_builtResult, result))
        {
            BuildResultDisplay(result);
            _builtResult = result;
        }

        ResultDisplay.Opacity = phase == SessionPhase.Revealed ? 1.0 : 0.38;
        CopyResultButton.Visibility = phase == SessionPhase.Revealed ? Visibility.Visible : Visibility.Collapsed;
        CopyResultButton.IsEnabled = phase == SessionPhase.Revealed && !_dialogOpen;

        if (phase == SessionPhase.Rolling)
        {
            ResultMeta.Text = "正在揭晓…";
        }
        else if (phase == SessionPhase.Paused)
        {
            ResultMeta.Text = "已暂停";
        }
        else
        {
            var request = result.Request;
            ResultMeta.Text = $"{FormatNumber(request.MinValue)}–{FormatNumber(request.MaxValue)} · {FormatNumber(request.Count)} 个";
            var mode = request.Mode == DrawMode.AllowDuplicates ? "允许重复" : "不重复";
            var remaining = result.RemainingAfter is int left ? $" · 本轮剩余 {FormatNumber(left)} 个" : string.Empty;
            ToolTipService.SetToolTip(ResultMeta, $"范围 {FormatNumber(request.MinValue)}–{FormatNumber(request.MaxValue)} · 抽取 {FormatNumber(request.Count)} 个 · {mode}{remaining}");
        }
    }

    private void BuildResultDisplay(DrawResult result)
    {
        HeroViewbox.Visibility = Visibility.Collapsed;
        MultiScroll.Visibility = Visibility.Collapsed;
        OverflowHint.Visibility = Visibility.Collapsed;
        MultiPanel.Children.Clear();
        HeroText.Text = string.Empty;

        var values = result.Values;
        if (values.Length == 1)
        {
            HeroText.Text = FormatNumber(values[0]);
            HeroViewbox.Visibility = Visibility.Visible;
            return;
        }

        const int visibleLimit = 60;
        var shown = Math.Min(values.Length, visibleLimit);
        var numericFont = FontResource("FontNumeric");
        var primaryBrush = BrushResource("BrushTextPrimary");

        for (var i = 0; i < shown; i += 2)
        {
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new TextBlock
            {
                Text = FormatNumber(values[i]),
                FontFamily = numericFont,
                FontSize = 26,
                FontWeight = FontWeights.SemiBold,
                Foreground = primaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
            };
            row.Children.Add(left);

            if (i + 1 < shown)
            {
                var right = new TextBlock
                {
                    Text = FormatNumber(values[i + 1]),
                    FontFamily = numericFont,
                    FontSize = 26,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = primaryBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
            }

            MultiPanel.Children.Add(row);
        }

        if (values.Length > visibleLimit)
        {
            OverflowHint.Text = $"另有 {FormatNumber(values.Length - visibleLimit)} 个结果 · 已保存至历史，可用「复制」获取全部";
            OverflowHint.Visibility = Visibility.Visible;
        }

        MultiScroll.Visibility = Visibility.Visible;
        MultiScroll.ChangeView(null, 0, null, true);
    }

    private static string FormatNumber(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_dialogOpen)
        {
            HandlePrimaryAction();
        }
    }

    private void HandlePrimaryAction()
    {
        switch (_vm.Phase)
        {
            case SessionPhase.Idle:
            case SessionPhase.Revealed:
                StartDraw();
                break;
            case SessionPhase.Rolling:
                PauseAnimation();
                break;
            case SessionPhase.Paused:
                ResumeAnimation();
                break;
        }
    }

    private void StartDraw()
    {
        if (!_vm.CanDraw || _vm.IsAnimating || _dialogOpen)
        {
            UpdateAllUi();
            return;
        }

        _degradeEvents = 0;
        _drawStartTier = _vm.EffectiveProfile.Tier.ToString();
        var timeline = _vm.StartDraw();
        if (timeline is null)
        {
            UpdateAllUi();
            return;
        }

        // Duplicate draws can return more values than there are highlighted tiles, so the
        // report must count result values rather than selected tiles.
        var resultCount = _vm.PendingResult?.Values.Length ?? timeline.SelectedCount;
        if (_vm.IsReduceMotionActive)
        {
            _renderer.BeginTimeline(timeline);
            _renderer.SetTime(timeline.DurationMs);
            PlateCanvas.Invalidate();

            if (!_vm.Reveal())
            {
                return;
            }

            SyncRendererStatic();
            var report = new AnimationReport
            {
                Timestamp = DateTimeOffset.Now,
                StartTier = _drawStartTier,
                EndTier = _vm.EffectiveProfile.Tier.ToString(),
                TargetFps = _vm.EffectiveProfile.FpsCap,
                ResultCount = resultCount,
                TileCount = timeline.TileCount,
                TimelineMs = 0,
                ActiveMs = 0,
                RenderedFrames = 1,
                AverageFrameMs = 0,
                P95FrameMs = 0,
                MaxFrameMs = 0,
                WasReducedMotion = true,
                WasAdaptivelyReduced = false,
                Note = "Reduced motion: the fixed result was revealed without sweep or flips.",
            };
            _vm.RecordReport(report);
            if (_vm.CurrentResult is not null)
            {
                AnnounceResult(_vm.CurrentResult);
            }

            UpdateAllUi();
            return;
        }

        _renderer.BeginTimeline(timeline);
        _animator.Begin(
            timeline.DurationMs,
            _vm.EffectiveProfile.FpsCap,
            _drawStartTier,
            resultCount,
            timeline.TileCount);
        UpdateAllUi();
    }

    private void PauseAnimation()
    {
        if (_vm.Phase != SessionPhase.Rolling)
        {
            return;
        }

        _animator.Pause();
        _vm.PauseDraw();
        UpdateAllUi();
    }

    private void ResumeAnimation()
    {
        if (_vm.Phase != SessionPhase.Paused)
        {
            return;
        }

        _animator.Resume();
        _vm.ResumeDraw();
        UpdateAllUi();
    }

    private void SkipAnimation()
    {
        if (_vm.Phase is SessionPhase.Rolling or SessionPhase.Paused && _animator.IsRunning)
        {
            _animator.CompleteNow();
        }
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_dialogOpen)
        {
            return;
        }

        if (_vm.Phase is SessionPhase.Rolling or SessionPhase.Paused)
        {
            SkipAnimation();
        }
        else if (_vm.Phase == SessionPhase.Revealed)
        {
            _ = ResetRoundAsync();
        }
    }

    private void Animator_Frame(double timeMs)
    {
        _renderer.SetTime(timeMs);
        if (PlateCanvas is not null)
        {
            PlateCanvas.Invalidate();
        }
    }

    private void Animator_Completed(AnimationReport report)
    {
        if (!_vm.Reveal())
        {
            UpdateAllUi();
            return;
        }

        SyncRendererStatic();
        if (_vm.CurrentResult is not null)
        {
            AnnounceResult(_vm.CurrentResult);
        }

        var note = _degradeEvents > 0
            ? $"Cadence guard stepped down {_degradeEvents} time(s) after sustained late UI frames."
            : report.Note;
        var finalReport = report with
        {
            EndTier = _vm.EffectiveProfile.Tier.ToString(),
            WasAdaptivelyReduced = report.WasAdaptivelyReduced || _degradeEvents > 0,
            WasReducedMotion = false,
            Note = note,
        };
        _vm.RecordReport(finalReport);
        UpdateAllUi();
    }

    private void Animator_SlowFramesSustained()
    {
        if (_vm.Phase != SessionPhase.Rolling)
        {
            return;
        }

        if (_vm.TryDegradeTier(out var profile))
        {
            _degradeEvents++;
            _animator.ChangeFrameTarget(profile.FpsCap);
            ApplyProfileVisuals();
            UpdateAllUi();
        }
    }

    private async Task ResetRoundAsync()
    {
        if (_vm.IsAnimating || _dialogOpen)
        {
            return;
        }

        var needsConfirmation = _vm.Phase == SessionPhase.Revealed
            && _vm.RoundDrawCount > 0
            && !_vm.AllowDuplicates;

        if (needsConfirmation)
        {
            _dialogOpen = true;
            UpdateAllUi();
            ContentDialogResult result;
            try
            {
                ResetConfirmDialog.XamlRoot = XamlRoot;
                result = await ResetConfirmDialog.ShowAsync();
            }
            finally
            {
                _dialogOpen = false;
                UpdateAllUi();
            }

            if (result != ContentDialogResult.Primary)
            {
                return;
            }
        }

        _vm.ResetRound();
        UpdateAllUi();
        PrimaryButton.Focus(FocusState.Programmatic);
    }

    private void NumericInput_GotFocus(object sender, RoutedEventArgs e)
    {
        if (_isLoaded && sender is TextBox box)
        {
            box.SelectAll();
        }
    }

    private void NumericInput_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isLoaded)
        {
            UpdateAllUi();
        }
    }

    private void MinInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            ApplyInputText(box, (text) => _vm.MinText = text);
        }
    }

    private void MaxInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            ApplyInputText(box, (text) => _vm.MaxText = text);
        }
    }

    private void CountInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box)
        {
            ApplyInputText(box, (text) => _vm.CountText = text);
        }
    }

    private void ApplyInputText(TextBox box, Action<string> apply)
    {
        if (_uiRefresh || !_isLoaded)
        {
            return;
        }

        var current = box.Text ?? string.Empty;
        string digits;
        if (IsAllAsciiDigits(current))
        {
            digits = current;
        }
        else
        {
            var builder = new StringBuilder(current.Length);
            foreach (var c in current)
            {
                if (c is >= '0' and <= '9')
                {
                    builder.Append(c);
                }
            }

            digits = builder.ToString();
            _uiRefresh = true;
            try
            {
                var caret = box.SelectionStart;
                box.Text = digits;
                box.SelectionStart = Math.Min(caret, digits.Length);
            }
            finally
            {
                _uiRefresh = false;
            }
        }

        apply(digits);
    }

    private static bool IsAllAsciiDigits(string text)
    {
        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private void DecreaseCountButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_dialogOpen)
        {
            _vm.StepCount(-1);
        }
    }

    private void IncreaseCountButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_dialogOpen)
        {
            _vm.StepCount(1);
        }
    }

    private void UniqueToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_uiRefresh || !_isLoaded)
        {
            return;
        }

        _vm.AllowDuplicates = !UniqueToggle.IsOn;
    }

    private void PlateCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs args)
    {
        _renderer.Draw(sender, args);
    }

    private void PlateCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (PlateCanvas is not null)
        {
            PlateCanvas.Invalidate();
        }
    }

    private void MainPage_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isLoaded)
        {
            ApplyResponsiveLayout(e.NewSize.Width, e.NewSize.Height);
        }
    }

    private void ApplyResponsiveLayout(double width, double height)
    {
        var compact = width < 1360 || height < 820;
        _isCompact = compact;

        if (compact)
        {
            LayoutRoot.Padding = new Thickness(24, 12, 24, 18);
            HeaderRowHeight.Height = new GridLength(52);
            TitleText.FontSize = 22;
            ContentGrid.ColumnSpacing = 20;
            RailColumn.Width = new GridLength(312);
            RailGlass.Padding = new Thickness(20);
            RailGrid.RowSpacing = 8;
            StageHeader.Padding = new Thickness(20, 16, 20, 6);
            PlateCanvas.Margin = new Thickness(12, 2, 12, 12);
            ValidationText.Height = 32;
        }
        else
        {
            LayoutRoot.Padding = new Thickness(32, 16, 32, 24);
            HeaderRowHeight.Height = new GridLength(64);
            TitleText.FontSize = 24;
            ContentGrid.ColumnSpacing = 24;
            RailColumn.Width = new GridLength(336);
            RailGlass.Padding = new Thickness(24);
            RailGrid.RowSpacing = 10;
            StageHeader.Padding = new Thickness(24, 20, 24, 8);
            PlateCanvas.Margin = new Thickness(14, 2, 14, 14);
            ValidationText.Height = 34;
        }
    }

    private void AnnounceResult(DrawResult result)
    {
        var values = result.Values;
        string message;
        if (values.Length == 1)
        {
            message = $"揭晓结果：{FormatNumber(values[0])}";
        }
        else if (values.Length <= 12)
        {
            message = "揭晓结果：" + string.Join("、", values.Select(FormatNumber));
        }
        else
        {
            message = $"已揭晓 {FormatNumber(values.Length)} 个结果。第一个 {FormatNumber(values[0])}，最后一个 {FormatNumber(values[^1])}。";
        }

        Announcer.Text = message;
    }

    private async void CopyResultButton_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.CurrentResult is not { } result)
        {
            return;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(string.Join("、", result.Values));
            Clipboard.SetContent(package);
            Clipboard.Flush();
            CopyResultButton.Content = "已复制";
            Announcer.Text = $"已复制 {FormatNumber(result.Values.Length)} 个结果";
            await Task.Delay(1200);
            if (_isLoaded)
            {
                CopyResultButton.Content = "复制";
            }
        }
        catch
        {
            CopyResultButton.Content = "复制失败";
            await Task.Delay(1200);
            if (_isLoaded)
            {
                CopyResultButton.Content = "复制";
            }
        }
    }

    private async void HistoryButton_Click(object sender, RoutedEventArgs e)
    {
        await ShowHistoryDialogAsync();
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        await ShowSettingsDialogAsync();
    }

    private void SyncSettingsDialog()
    {
        _uiRefresh = true;
        try
        {
            QualityAutoRadio.IsChecked = _vm.QualityPreference == QualityPreference.Auto;
            QualityUltraRadio.IsChecked = _vm.QualityPreference == QualityPreference.Ultra;
            QualityHighRadio.IsChecked = _vm.QualityPreference == QualityPreference.High;
            QualityBalancedRadio.IsChecked = _vm.QualityPreference == QualityPreference.Balanced;
            QualityLiteRadio.IsChecked = _vm.QualityPreference == QualityPreference.Lite;
            ReduceMotionToggle.IsOn = _vm.UserReduceMotion;
        }
        finally
        {
            _uiRefresh = false;
        }

        SettingsHardwareText.Text = _vm.HardwareSummary.Replace("\n", " · ");
        SettingsAutoText.Text = _vm.SettingsAutoLine;
        SettingsCadenceText.Text = _vm.LastCadenceText;
    }

    private QualityPreference GetSelectedQualityPreference()
    {
        if (QualityUltraRadio.IsChecked == true)
        {
            return QualityPreference.Ultra;
        }

        if (QualityHighRadio.IsChecked == true)
        {
            return QualityPreference.High;
        }

        if (QualityBalancedRadio.IsChecked == true)
        {
            return QualityPreference.Balanced;
        }

        if (QualityLiteRadio.IsChecked == true)
        {
            return QualityPreference.Lite;
        }

        return QualityPreference.Auto;
    }

    private async Task ShowSettingsDialogAsync()
    {
        if (_dialogOpen || !_vm.HeaderActionsEnabled)
        {
            return;
        }

        _dialogOpen = true;
        UpdateAllUi();
        try
        {
            SyncSettingsDialog();
            SettingsDialog.XamlRoot = XamlRoot;
            var result = await SettingsDialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                bool systemAnimations = true;
                try
                {
                    systemAnimations = _uiSettings.AnimationsEnabled;
                }
                catch
                {
                    // Keep the app-level switch functional even if the shell API is unavailable.
                }

                _vm.ApplySettings(GetSelectedQualityPreference(), ReduceMotionToggle.IsOn, systemAnimations);
            }
        }
        finally
        {
            _dialogOpen = false;
            UpdateAllUi();
            RestorePrimaryFocusAfterDialog();
        }
    }

    private void BuildHistoryList()
    {
        HistoryListPanel.Children.Clear();
        ClearConfirmPanel.Visibility = Visibility.Collapsed;

        var count = _vm.History.Count;
        HistoryEmpty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryScroll.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ClearHistoryButton.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ClearHistoryButton.IsEnabled = count > 0;
        HistorySubtitle.Text = count == 0
            ? "暂无记录"
            : $"{count} 条记录 · 最新在前 · 仅保存在此设备";

        var primary = BrushResource("BrushTextPrimary");
        var secondary = BrushResource("BrushTextSecondary");
        var tertiary = BrushResource("BrushTextTertiary");
        var numericFont = FontResource("FontNumeric");
        var dividerBrush = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255));

        foreach (var entry in _vm.History)
        {
            var content = new StackPanel { Spacing = 2 };
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var time = new TextBlock { Text = entry.TimeLabel, FontSize = 11, Foreground = tertiary, VerticalAlignment = VerticalAlignment.Center };
            top.Children.Add(time);
            var meta = new TextBlock { Text = entry.RequestLine, FontSize = 11, Foreground = tertiary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(meta, 1);
            top.Children.Add(meta);
            content.Children.Add(top);

            var values = new TextBlock
            {
                Text = entry.PreviewLine(30),
                FontFamily = numericFont,
                FontSize = 21,
                FontWeight = FontWeights.SemiBold,
                Foreground = primary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 1, 0, 0),
            };
            content.Children.Add(values);

            var divider = new Border
            {
                BorderBrush = dividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 10, 0, 11),
                Child = content,
            };
            HistoryListPanel.Children.Add(divider);
        }

        _ = secondary;
        HistoryScroll.ChangeView(null, 0, null, true);
    }

    private async Task ShowHistoryDialogAsync()
    {
        if (_dialogOpen || !_vm.HeaderActionsEnabled)
        {
            return;
        }

        _dialogOpen = true;
        UpdateAllUi();
        try
        {
            BuildHistoryList();
            HistoryDialog.XamlRoot = XamlRoot;
            var showOperation = HistoryDialog.ShowAsync().AsTask();
            // ContentDialog's first-focus pass picks the first control inside the content,
            // which is the destructive clear button once the history has entries. Re-assert
            // the safe "done" action after the template has settled, then keep awaiting the
            // same dialog operation until the user closes it.
            for (var pass = 0; pass < 5 && !showOperation.IsCompleted; pass++)
            {
                await Task.Delay(140);
                if (!_dialogOpen || showOperation.IsCompleted)
                {
                    break;
                }

                FindDescendantButton(HistoryDialog, "CloseButton")?.Focus(FocusState.Programmatic);
            }

            await showOperation;
        }
        finally
        {
            _dialogOpen = false;
            UpdateAllUi();
            RestorePrimaryFocusAfterDialog();
        }
    }

    private void RestorePrimaryFocusAfterDialog()
    {
        // The popup can still hold focus for one layout pass while it closes. Move focus on
        // the next pass so keyboard shortcuts work immediately after the dialog disappears.
        DispatcherQueue.TryEnqueue(
            Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
            () =>
            {
                if (!_dialogOpen)
                {
                    PrimaryButton.Focus(FocusState.Programmatic);
                }
            });
    }

    private static Button? FindDescendantButton(DependencyObject root, string name)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Button button && button.Name == name)
            {
                return button;
            }

            var nested = FindDescendantButton(child, name);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private void ClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.History.Count == 0)
        {
            return;
        }

        ClearHistoryButton.Visibility = Visibility.Collapsed;
        ClearConfirmPanel.Visibility = Visibility.Visible;
    }

    private void ConfirmClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        _vm.ClearHistory();
        BuildHistoryList();
    }

    private void CancelClearHistoryButton_Click(object sender, RoutedEventArgs e)
    {
        ClearConfirmPanel.Visibility = Visibility.Collapsed;
        if (_vm.History.Count > 0)
        {
            ClearHistoryButton.Visibility = Visibility.Visible;
        }
    }
}
