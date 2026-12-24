using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.UI.Commands;
using TaskDash.UI.Motion;
using TaskDash.UI.Navigation;
using TaskDash.UI.Services;
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;
using TaskDash.UI.Views;
using TaskDash.UI.Windows;

namespace TaskDash.UI;

public partial class MainWindow : Window
{
    private TrayIconService? _trayIcon;
    private bool _reallyExit;
    private IMotionService? _motion;
    private IToastService? _toasts;
    private CommandPaletteService? _palette;
    private ISettingsService? _settings;
    private INavigationService? _nav;
    private FocusTimerService? _focusTimer;
    private string _currentView = "Today";
    private bool _startupToastShown;
    private int _pageTransitionMs = 160;
    private bool _useMicaBackdrop = true;
    private bool _keepRunningInTrayOnClose = true;
    private int _navVersion;
    private bool _sidebarCollapsed;

    // Global hotkeys
    private const int HOTKEY_RESTORE_ID = 0x5464; // Win+Ctrl+T
    private const int HOTKEY_QUICKADD_OEM_ID = 0x5465; // Win+Ctrl++ (main keyboard =)
    private const int HOTKEY_QUICKADD_NUM_ID = 0x5466; // Win+Ctrl++ (numpad +)
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_WIN = 0x0008;
    private const uint VK_T = 0x54;
    private const uint VK_OEM_PLUS = 0xBB;
    private const uint VK_ADD = 0x6B;
    private QuickCaptureWindow? _quickCaptureWindow;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            _motion = App.Services.GetService<IMotionService>();
            _toasts = App.Services.GetService<IToastService>();
            _palette = App.Services.GetService<CommandPaletteService>();
            _settings = App.Services.GetService<ISettingsService>();
            _nav = App.Services.GetService<INavigationService>();
            _focusTimer = App.Services.GetService<FocusTimerService>();
        }
        catch { }

        if (_toasts != null && _motion != null)
            ToastHostControl.Attach(_toasts, _motion, "bottom-right");

        if (_focusTimer != null)
            _focusTimer.StateChanged += OnFocusTimerStateChanged;

        InspectorDrawer.CloseRequested += CloseInspector;
        AppEvents.DataChanged += OnGlobalDataChanged;
        ContentRendered += (_, _) =>
        {
            UpdateLayout();
            InvalidateVisual();
        };

        RegisterCommands();
    }

    private void RegisterCommands()
    {
        if (_palette == null) return;
        _palette.Register(new AppCommand
        {
            Id = "nav.today", Title = "Go to Today", Keywords = new[] { "home", "today" },
            Execute = () => { Navigate("Today"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "nav.tasks", Title = "Go to Tasks", Keywords = new[] { "list" },
            Execute = () => { Navigate("Tasks"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "nav.planning", Title = "Go to Planning", Keywords = new[] { "week" },
            Execute = () => { Navigate("Planning"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "nav.calendar", Title = "Go to Calendar", Keywords = new[] { "month" },
            Execute = () => { Navigate("Calendar"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "nav.analytics", Title = "Go to Analytics", Keywords = new[] { "stats" },
            Execute = () => { Navigate("Analytics"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "nav.settings", Title = "Open Settings", Keywords = new[] { "prefs" },
            Execute = () => { Navigate("Settings"); return Task.CompletedTask; }
        });
        _palette.Register(new AppCommand
        {
            Id = "task.new", Title = "New task", Keywords = new[] { "add", "create" },
            Execute = () =>
            {
                var win = new AddTaskWindow { Owner = this };
                win.ShowDialog();
                return Task.CompletedTask;
            }
        });
        _palette.Register(new AppCommand
        {
            Id = "task.templates", Title = "Routine packs & templates", Keywords = new[] { "template", "routine", "pack" },
            Execute = () =>
            {
                new TemplatePickerWindow { Owner = this }.ShowDialog();
                return Task.CompletedTask;
            }
        });
        _palette.Register(new AppCommand
        {
            Id = "help.guide", Title = "Open App Guide", Keywords = new[] { "guide", "onboarding", "tour", "wizard" },
            Execute = () =>
            {
                new OnboardingWindow(isReplay: true) { Owner = this }.ShowDialog();
                return Task.CompletedTask;
            }
        });
        _palette.Register(new AppCommand
        {
            Id = "help.keyboard", Title = "Keyboard shortcuts", Keywords = new[] { "help", "hotkeys" },
            Execute = () =>
            {
                new KeyboardHelpWindow { Owner = this }.ShowDialog();
                return Task.CompletedTask;
            }
        });
        foreach (var theme in ThemeManager.AllThemes)
        {
            var id = theme.Id;
            var name = theme.DisplayName;
            _palette.Register(new AppCommand
            {
                Id = "theme." + id,
                Title = "Theme: " + name,
                Subtitle = "Switch colour theme",
                Keywords = new[] { "theme", id },
                Execute = async () =>
                {
                    ThemeManager.SetTheme(id);
                    if (_settings != null)
                    {
                        var s = await _settings.GetAsync();
                        s.ThemeId = id;
                        await _settings.SaveAsync(s);
                    }
                }
            });
        }
    }

    private void InitTray()
    {
        if (_trayIcon != null) return;
        _trayIcon = new TrayIconService();
        _trayIcon.OpenRequested += ShowFromTray;
        _trayIcon.AddTaskRequested += () =>
        {
            ShowFromTray();
            new AddTaskWindow { Owner = this }.ShowDialog();
        };
        _trayIcon.TodayRequested += () =>
        {
            ShowFromTray();
            Navigate("Today");
        };
        _trayIcon.ExitRequested += () =>
        {
            _reallyExit = true;
            Close();
        };
        _trayIcon.Attach(this, "TaskDash");
    }

    private bool _inspectorOpen;
    private Guid _inspectedTaskId;
    private Guid _inspectedInstanceId;

    public async void OpenInspector(Guid taskId, Guid instanceId)
    {
        // Clicking or pressing Enter on the already-inspected task toggles the drawer closed
        if (_inspectorOpen && _inspectedTaskId == taskId
            && (_inspectedInstanceId == instanceId || instanceId == Guid.Empty))
        {
            CloseInspector();
            return;
        }

        var wasOpen = _inspectorOpen;
        _inspectorOpen = true;
        _inspectedTaskId = taskId;
        _inspectedInstanceId = instanceId;
        InspectorDrawer.Visibility = Visibility.Visible;
        await InspectorDrawer.LoadAsync(taskId, instanceId);

        if (!wasOpen)
        {
            if (_motion is { EffectiveEnabled: true })
            {
                var anim = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = InspectorDrawer.ActualWidth,
                    To = 356,
                    Duration = TimeSpan.FromMilliseconds(220),
                    EasingFunction = new System.Windows.Media.Animation.CubicEase
                    {
                        EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
                    }
                };
                InspectorDrawer.BeginAnimation(FrameworkElement.WidthProperty, anim);
                await _motion.FadeAsync(InspectorDrawer, 0.2, 1, 180);
            }
            else
            {
                InspectorDrawer.BeginAnimation(FrameworkElement.WidthProperty, null);
                InspectorDrawer.Width = 356;
                InspectorDrawer.Opacity = 1;
            }
        }
    }

    public async void CloseInspector()
    {
        if (!_inspectorOpen) return;
        _inspectorOpen = false;
        _inspectedTaskId = Guid.Empty;
        _inspectedInstanceId = Guid.Empty;

        if (_motion is { EffectiveEnabled: true })
        {
            var tcs = new TaskCompletionSource();
            var anim = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = InspectorDrawer.ActualWidth,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(190),
                EasingFunction = new System.Windows.Media.Animation.CubicEase
                {
                    EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut
                }
            };
            anim.Completed += (_, _) => tcs.TrySetResult();
            InspectorDrawer.BeginAnimation(FrameworkElement.WidthProperty, anim);
            _ = _motion.FadeAsync(InspectorDrawer, 1, 0, 150);
            await tcs.Task;
            if (!_inspectorOpen)
            {
                InspectorDrawer.Visibility = Visibility.Collapsed;
                InspectorDrawer.BeginAnimation(FrameworkElement.WidthProperty, null);
                InspectorDrawer.Width = 0;
            }
        }
        else
        {
            InspectorDrawer.BeginAnimation(FrameworkElement.WidthProperty, null);
            InspectorDrawer.Width = 0;
            InspectorDrawer.Visibility = Visibility.Collapsed;
        }
    }

    private bool _focusVeilVisible;
    private bool _focusVeilInspectorMode;

    private void OnFocusTimerStateChanged()
    {
        Dispatcher.Invoke(() =>
        {
            if (_focusTimer is not { IsActive: true })
            {
                FocusPill.Visibility = Visibility.Collapsed;
                if (TaskbarInfo != null)
                {
                    TaskbarInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
                    TaskbarInfo.ProgressValue = 0;
                }
                if (_focusVeilVisible)
                {
                    _focusVeilVisible = false;
                    _ = HideFocusVeilsAsync();
                }
                return;
            }

            // Update Windows taskbar progress indicator
            if (TaskbarInfo != null)
            {
                TaskbarInfo.ProgressValue = _focusTimer.ProgressFraction;
                TaskbarInfo.ProgressState = _focusTimer.IsPaused
                    ? System.Windows.Shell.TaskbarItemProgressState.Paused
                    : System.Windows.Shell.TaskbarItemProgressState.Normal;
            }

            // Timer moves out of topbar into either CenteredFocusCard or InspectorFocusPanel
            FocusPill.Visibility = Visibility.Collapsed;

            var rem = _focusTimer.Remaining;
            var timeStr = $"{(int)rem.TotalMinutes:00}:{rem.Seconds:00}";
            var fromInspector = _focusTimer.StartedFromInspector;

            if (!fromInspector)
            {
                CenteredFocusTimeText.Text = timeStr;
                CenteredFocusTitleText.Text = _focusTimer.TaskTitle;
                CenteredFocusProgress.Value = _focusTimer.ProgressFraction;
                CenteredFocusPauseBtn.Content = _focusTimer.IsPaused ? "▶ Resume" : "⏸ Pause";
                CenteredFocusPhaseText.Text = _focusTimer.IsBreak
                    ? $"BREAK · BLOCK #{_focusTimer.CompletedPomodoros}"
                    : (_focusTimer.PomodoroEnabled ? $"POMODORO #{_focusTimer.CompletedPomodoros + 1}" : "FOCUSING ON");
                CenteredSkipBreakBtn.Visibility = _focusTimer.IsBreak ? Visibility.Visible : Visibility.Collapsed;
                CenteredFocusSubText.Text = _focusTimer.IsBreak
                    ? "Step back, stretch, and recharge before the next block."
                    : (_focusTimer.IsPaused
                        ? "Timer paused — resume when ready."
                        : "Stay with this one task — distraction-free.");
            }

            if (!_focusVeilVisible || _focusVeilInspectorMode != fromInspector)
            {
                _focusVeilVisible = true;
                _focusVeilInspectorMode = fromInspector;
                _ = ShowFocusVeilsAsync(fromInspector);
            }
        });
    }

    private async Task ShowFocusVeilsAsync(bool inspectorMode)
    {
        TitleBarFocusVeil.Visibility = Visibility.Visible;
        if (inspectorMode)
        {
            FullFocusOverlay.Visibility = Visibility.Collapsed;
            FullFocusOverlay.Opacity = 0;
            SidebarFocusVeil.Visibility = Visibility.Visible;
            ContentFocusVeil.Visibility = Visibility.Visible;

            if (_motion is { EffectiveEnabled: true })
            {
                await Task.WhenAll(
                    _motion.FadeAsync(TitleBarFocusVeil, 0, 1, 200),
                    _motion.FadeAsync(SidebarFocusVeil, 0, 1, 200),
                    _motion.FadeAsync(ContentFocusVeil, 0, 1, 200));
            }
            else
            {
                TitleBarFocusVeil.Opacity = 1;
                SidebarFocusVeil.Opacity = 1;
                ContentFocusVeil.Opacity = 1;
            }
        }
        else
        {
            SidebarFocusVeil.Visibility = Visibility.Collapsed;
            SidebarFocusVeil.Opacity = 0;
            ContentFocusVeil.Visibility = Visibility.Collapsed;
            ContentFocusVeil.Opacity = 0;
            FullFocusOverlay.Visibility = Visibility.Visible;

            if (_motion is { EffectiveEnabled: true })
            {
                await Task.WhenAll(
                    _motion.FadeAsync(TitleBarFocusVeil, 0, 1, 200),
                    _motion.FadeAsync(FullFocusOverlay, 0, 1, 200),
                    _motion.FadeAndTranslateAsync(CenteredFocusCard, 0, 1, 12, 0, 220));
            }
            else
            {
                TitleBarFocusVeil.Opacity = 1;
                FullFocusOverlay.Opacity = 1;
                CenteredFocusCard.Opacity = 1;
                CenteredFocusTransform.Y = 0;
            }
        }
    }

    private async Task HideFocusVeilsAsync()
    {
        if (_motion is { EffectiveEnabled: true })
        {
            var tasks = new List<Task>();
            if (TitleBarFocusVeil.Visibility == Visibility.Visible)
                tasks.Add(_motion.FadeAsync(TitleBarFocusVeil, TitleBarFocusVeil.Opacity, 0, 160));
            if (SidebarFocusVeil.Visibility == Visibility.Visible)
                tasks.Add(_motion.FadeAsync(SidebarFocusVeil, SidebarFocusVeil.Opacity, 0, 160));
            if (ContentFocusVeil.Visibility == Visibility.Visible)
                tasks.Add(_motion.FadeAsync(ContentFocusVeil, ContentFocusVeil.Opacity, 0, 160));
            if (FullFocusOverlay.Visibility == Visibility.Visible)
                tasks.Add(_motion.FadeAsync(FullFocusOverlay, FullFocusOverlay.Opacity, 0, 160));
            if (tasks.Count > 0)
                await Task.WhenAll(tasks);
        }

        if (!_focusVeilVisible)
        {
            TitleBarFocusVeil.Visibility = Visibility.Collapsed;
            TitleBarFocusVeil.Opacity = 0;
            SidebarFocusVeil.Visibility = Visibility.Collapsed;
            SidebarFocusVeil.Opacity = 0;
            ContentFocusVeil.Visibility = Visibility.Collapsed;
            ContentFocusVeil.Opacity = 0;
            FullFocusOverlay.Visibility = Visibility.Collapsed;
            FullFocusOverlay.Opacity = 0;
        }
    }

    private void FocusPause_Click(object sender, RoutedEventArgs e) => _focusTimer?.TogglePause();
    private void FocusSkipBreak_Click(object sender, RoutedEventArgs e) => _focusTimer?.SkipBreakAndStartNextBlock();
    private async void FocusComplete_Click(object sender, RoutedEventArgs e)
    {
        if (_focusTimer != null) await _focusTimer.StopAsync(completeTask: true);
    }
    private async void FocusStop_Click(object sender, RoutedEventArgs e)
    {
        if (_focusTimer != null) await _focusTimer.StopAsync(completeTask: false);
    }

    private void OnGlobalDataChanged() => _ = RefreshSidebarBadgesAsync();

    private async Task RefreshSidebarBadgesAsync()
    {
        try
        {
            var tasks = App.Services.GetRequiredService<ITaskService>();
            var overdueCount = (await tasks.GetOverdueInstancesAsync()).Count();
            var todayOpen = (await tasks.GetInstancesForDateAsync(DateTime.Today))
                .Count(i => i.Status is Domain.Entities.CompletionStatus.Pending or Domain.Entities.CompletionStatus.Overdue);

            Dispatcher.Invoke(() =>
            {
                OverdueDot.Visibility = overdueCount > 0 && !_sidebarCollapsed ? Visibility.Visible : Visibility.Collapsed;
                if (todayOpen > 0 && !_sidebarCollapsed)
                {
                    TodayCountText.Text = todayOpen.ToString();
                    TodayCountPill.Visibility = Visibility.Visible;
                }
                else
                {
                    TodayCountPill.Visibility = Visibility.Collapsed;
                }
            });
        }
        catch { }
    }

    public void ApplyToastPositionFromSettings(string position)
    {
        ToastHostControl.SetPosition(position);
        ApplyToastAlignment(position);
    }

    public void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        // Normal minimize stays on taskbar; only Close (X) sends TaskDash to the tray.
        UpdateMaximizedChrome();
    }

    private void UpdateMaximizedChrome()
    {
        if (MaxRestoreButton != null)
        {
            MaxRestoreButton.Content = WindowState == WindowState.Maximized ? "\u2750" : "\u25A1";
            MaxRestoreButton.ToolTip = WindowState == WindowState.Maximized ? "Restore" : "Maximize";
        }
        if (Content is FrameworkElement root)
        {
            root.Margin = WindowState == WindowState.Maximized
                ? new Thickness(7)
                : new Thickness(0);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_reallyExit && _keepRunningInTrayOnClose)
        {
            _ = PersistUiStateAsync();
            e.Cancel = true;
            Hide();
            _trayIcon?.ShowBalloon("TaskDash", "Running in the tray. Press Win+Ctrl+T to restore.");
            return;
        }

        // True exit: flush window state and any active focus session synchronously
        try { PersistUiStateAsync().Wait(TimeSpan.FromSeconds(2)); } catch { }
        try
        {
            if (_focusTimer is { IsActive: true })
                _focusTimer.StopAsync(completeTask: false).Wait(TimeSpan.FromSeconds(2));
        }
        catch { }

        ThemeManager.ThemeChanged -= OnThemeChanged;
        AppEvents.DataChanged -= OnGlobalDataChanged;
        if (_focusTimer != null)
            _focusTimer.StateChanged -= OnFocusTimerStateChanged;
        try
        {
            var helper = new WindowInteropHelper(this);
            if (helper.Handle != IntPtr.Zero)
            {
                UnregisterHotKey(helper.Handle, HOTKEY_RESTORE_ID);
                UnregisterHotKey(helper.Handle, HOTKEY_QUICKADD_OEM_ID);
                UnregisterHotKey(helper.Handle, HOTKEY_QUICKADD_NUM_ID);
            }
        }
        catch { }

        if (_trayIcon != null)
        {
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private async Task PersistUiStateAsync()
    {
        if (_settings == null) return;
        try
        {
            var s = await _settings.GetAsync();
            s.LastView = _currentView;
            s.WindowMaximized = WindowState == WindowState.Maximized;
            if (WindowState == WindowState.Normal)
            {
                s.WindowWidth = Width;
                s.WindowHeight = Height;
                s.WindowLeft = Left;
                s.WindowTop = Top;
            }
            await _settings.SaveAsync(s);
        }
        catch { }
    }

    private void SetActiveNav(string tag)
    {
        _currentView = tag;
        var buttons = new[] { NavToday, NavTasks, NavPlanning, NavCalendar, NavAnalytics, NavSettings };
        foreach (var b in buttons)
        {
            if (b == null) continue;
            b.Style = (Style)FindResource(
                string.Equals(b.Tag as string, tag, StringComparison.OrdinalIgnoreCase)
                    ? "NavButtonActive"
                    : "NavButton");
        }
    }

    private void Navigate(string tag) => _ = NavigateAsync(tag);

    private async Task NavigateAsync(string tag)
    {
        var version = ++_navVersion;
        _nav ??= App.Services.GetService<INavigationService>();
        var view = _nav != null ? _nav.GetOrCreate(tag) : tag switch
        {
            "Tasks" => new TasksView(),
            "Planning" => new PlanningView(),
            "Calendar" => new CalendarView(),
            "Analytics" => new AnalyticsView(),
            "Settings" => new SettingsView(),
            _ => new TodayView()
        };
        _nav?.Navigate(tag);
        SetActiveNav(tag);

        var ms = Math.Clamp(_pageTransitionMs, 80, 400);
        var outMs = Math.Max(60, (int)(ms * 0.55));

        if (_motion is { EffectiveEnabled: true } && ContentArea.Content is UIElement && !ReferenceEquals(ContentArea.Content, view))
        {
            await _motion.FadeAndTranslateAsync(ContentArea, 1, 0, 0, 6, outMs);
            if (version != _navVersion) return;
            ContentArea.Content = view;
            ContentArea.Opacity = 0;
            if (ContentArea.RenderTransform is not System.Windows.Media.TranslateTransform)
                ContentArea.RenderTransform = new System.Windows.Media.TranslateTransform();
            await _motion.FadeAndTranslateAsync(ContentArea, 0, 1, 8, 0, ms);
            if (version != _navVersion) return;
        }
        else
        {
            ContentArea.Content = view;
            ContentArea.Opacity = 1;
            if (ContentArea.RenderTransform is System.Windows.Media.TranslateTransform tt)
                tt.Y = 0;
        }
    }

    public void ApplyKeepInTrayFromSettings(bool keepInTray)
    {
        _keepRunningInTrayOnClose = keepInTray;
    }

    public void ApplyBackdropFromSettings(bool useMica)
    {
        _useMicaBackdrop = useMica;
        var dark = !ThemeManager.Current.Definition.IsLight;
        WindowBackdrop.Apply(this, _useMicaBackdrop, dark);
        ApplyMicaSurfaceTint();
    }

    private void ApplyMicaSurfaceTint()
    {
        try
        {
            if (_useMicaBackdrop && Environment.OSVersion.Version.Build >= 22000)
            {
                var p = ThemeManager.Current;
                var side = Color.FromArgb(224, p.SidebarBackground.R, p.SidebarBackground.G, p.SidebarBackground.B);
                var bg = Color.FromArgb(240, p.Background.R, p.Background.G, p.Background.B);
                var sideBrush = new SolidColorBrush(side); sideBrush.Freeze();
                var bgBrush = new SolidColorBrush(bg); bgBrush.Freeze();
                TitleBarBorder.Background = sideBrush;
                SidebarBorder.Background = sideBrush;
                ContentBorder.Background = bgBrush;
            }
            else
            {
                TitleBarBorder.SetResourceReference(Border.BackgroundProperty, "Theme.SidebarBackground");
                SidebarBorder.SetResourceReference(Border.BackgroundProperty, "Theme.SidebarBackground");
                ContentBorder.SetResourceReference(Border.BackgroundProperty, "Theme.Background");
            }
        }
        catch { }
    }

    public void ApplyPageTransitionMs(int ms)
    {
        _pageTransitionMs = Math.Clamp(ms is 0 ? 160 : ms, 80, 400);
    }

    public void ApplyUiScaleFromSettings(int percent)
    {
        UiScale.Apply(percent);
        // Layout transform on the shell so chrome + content actually change size.
        // Font tokens alone are insufficient because most XAML uses fixed FontSize.
        if (Content is FrameworkElement root)
        {
            var factor = (percent is 100 or 125 or 150 ? percent : 100) / 100.0;
            if (Math.Abs(factor - 1.0) < 0.001)
                root.LayoutTransform = Transform.Identity;
            else
                root.LayoutTransform = new ScaleTransform(factor, factor);
        }
    }

    private void NavigateToToday() => Navigate("Today");
    private void NavToday_Click(object sender, RoutedEventArgs e) => Navigate("Today");
    private void NavTasks_Click(object sender, RoutedEventArgs e) => Navigate("Tasks");
    private void NavPlanning_Click(object sender, RoutedEventArgs e) => Navigate("Planning");
    private void NavCalendar_Click(object sender, RoutedEventArgs e) => Navigate("Calendar");
    private void NavAnalytics_Click(object sender, RoutedEventArgs e) => Navigate("Analytics");
    private void NavSettings_Click(object sender, RoutedEventArgs e) => Navigate("Settings");

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _settings ??= App.Services.GetRequiredService<ISettingsService>();
            var s = await _settings.GetAsync();
            _useMicaBackdrop = s.UseMicaBackdrop;
            _keepRunningInTrayOnClose = s.KeepRunningInTrayOnClose;
            var dark = !(ThemeManager.Current.Definition.IsLight);
            WindowBackdrop.Apply(this, _useMicaBackdrop, dark);
            ApplyMicaSurfaceTint();
            ThemeManager.ThemeChanged += OnThemeChanged;
            InitTray();

            if (_motion != null)
                _motion.Enabled = s.AnimationsEnabled;

            _focusTimer?.ConfigurePomodoro(s.PomodoroEnabled, s.PomodoroWorkMinutes, s.PomodoroBreakMinutes);

            ApplyPageTransitionMs(s.PageTransitionMs);
            ToastHostControl.SetPosition(s.ToastPosition);
            ApplyToastAlignment(s.ToastPosition);
            ApplyUiScaleFromSettings(s.UiScalePercent);

            // Restore window bounds safely within visible virtual screen
            if (s.WindowWidth > 200 && s.WindowHeight > 200)
            {
                Width = Math.Min(s.WindowWidth, SystemParameters.VirtualScreenWidth);
                Height = Math.Min(s.WindowHeight, SystemParameters.VirtualScreenHeight);
                if (!double.IsNaN(s.WindowLeft) && !double.IsNaN(s.WindowTop)
                    && (Math.Abs(s.WindowLeft) > 0.5 || Math.Abs(s.WindowTop) > 0.5))
                {
                    var minX = SystemParameters.VirtualScreenLeft;
                    var minY = SystemParameters.VirtualScreenTop;
                    var maxX = minX + SystemParameters.VirtualScreenWidth - 120;
                    var maxY = minY + SystemParameters.VirtualScreenHeight - 80;
                    if (s.WindowLeft >= minX - 20 && s.WindowLeft <= maxX
                        && s.WindowTop >= minY - 20 && s.WindowTop <= maxY)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual;
                        Left = s.WindowLeft;
                        Top = s.WindowTop;
                    }
                }
            }
            if (s.WindowMaximized)
                WindowState = WindowState.Maximized;
            UpdateMaximizedChrome();

            // Navigate once to the restored last view (or Today)
            var initialView = string.IsNullOrWhiteSpace(s.LastView) ? "Today" : s.LastView;
            await NavigateAsync(initialView);

            RegisterGlobalHotkey();
            await RefreshSidebarBadgesAsync();

            if (App.StartMinimizedToTray)
            {
                Hide();
            }
            else
            {
                await ShowStartupToastAsync();
                if (!s.HasCompletedOnboarding)
                {
                    new OnboardingWindow(isReplay: false) { Owner = this }.ShowDialog();
                }
            }
        }
        catch
        {
            WindowBackdrop.Apply(this, false, true);
            await NavigateAsync("Today");
        }
    }

    private void ApplyToastAlignment(string pos)
    {
        // ToastHost lives in the content column (adjacent to the sidebar), not the full window.
        // Use matching corner margins so left positions sit next to the sidebar edge.
        switch (pos)
        {
            case "bottom-left":
                ToastHostControl.HorizontalAlignment = HorizontalAlignment.Left;
                ToastHostControl.VerticalAlignment = VerticalAlignment.Bottom;
                ToastHostControl.Margin = new Thickness(16, 0, 0, 16);
                break;
            case "top-right":
                ToastHostControl.HorizontalAlignment = HorizontalAlignment.Right;
                ToastHostControl.VerticalAlignment = VerticalAlignment.Top;
                ToastHostControl.Margin = new Thickness(0, 16, 16, 0);
                break;
            case "top-left":
                ToastHostControl.HorizontalAlignment = HorizontalAlignment.Left;
                ToastHostControl.VerticalAlignment = VerticalAlignment.Top;
                ToastHostControl.Margin = new Thickness(16, 16, 0, 0);
                break;
            default:
                ToastHostControl.HorizontalAlignment = HorizontalAlignment.Right;
                ToastHostControl.VerticalAlignment = VerticalAlignment.Bottom;
                ToastHostControl.Margin = new Thickness(0, 0, 16, 16);
                break;
        }
    }

    private async Task ShowStartupToastAsync()
    {
        if (_startupToastShown || _toasts == null) return;
        _startupToastShown = true;
        try
        {
            var tasks = App.Services.GetRequiredService<ITaskService>();
            await tasks.EnsureInstancesAroundTodayAsync();
            var overdue = (await tasks.GetOverdueInstancesAsync()).Count();
            var today = (await tasks.GetInstancesForDateAsync(DateTime.Today)).Count(i =>
                i.Status is Domain.Entities.CompletionStatus.Pending or Domain.Entities.CompletionStatus.Overdue);
            if (overdue + today > 0)
                _toasts.Info($"You have {overdue} overdue and {today} due today.");
            else
                _toasts.Success("You're clear — no overdue or due tasks.");
        }
        catch { }
    }

    private void RegisterGlobalHotkey()
    {
        try
        {
            var helper = new WindowInteropHelper(this);
            var source = HwndSource.FromHwnd(helper.EnsureHandle());
            source?.AddHook(WndProc);
            RegisterHotKey(helper.Handle, HOTKEY_RESTORE_ID, MOD_WIN | MOD_CONTROL, VK_T);
            RegisterHotKey(helper.Handle, HOTKEY_QUICKADD_OEM_ID, MOD_WIN | MOD_CONTROL, VK_OEM_PLUS);
            RegisterHotKey(helper.Handle, HOTKEY_QUICKADD_NUM_ID, MOD_WIN | MOD_CONTROL, VK_ADD);
        }
        catch { }
    }

    public void ShowQuickCapture()
    {
        if (_quickCaptureWindow is { IsLoaded: true })
        {
            _quickCaptureWindow.Activate();
            return;
        }
        _quickCaptureWindow = new QuickCaptureWindow();
        _quickCaptureWindow.Closed += (_, _) => _quickCaptureWindow = null;
        _quickCaptureWindow.Show();
        _quickCaptureWindow.Activate();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_HOTKEY = 0x0312;
        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (id == HOTKEY_RESTORE_ID)
            {
                ShowFromTray();
                handled = true;
            }
            else if (id is HOTKEY_QUICKADD_OEM_ID or HOTKEY_QUICKADD_NUM_ID)
            {
                ShowQuickCapture();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private void OnThemeChanged(ThemePalette p)
    {
        try
        {
            WindowBackdrop.Apply(this, _useMicaBackdrop, !p.Definition.IsLight);
            ApplyMicaSurfaceTint();
        }
        catch { }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxRestore_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void OpenPalette_Click(object sender, RoutedEventArgs e) => OpenPalette();
    private void QuickAdd_Click(object sender, RoutedEventArgs e) => new AddTaskWindow { Owner = this }.ShowDialog();

    private void SidebarToggle_Click(object sender, RoutedEventArgs e)
    {
        _sidebarCollapsed = !_sidebarCollapsed;
        SidebarColumn.Width = new GridLength(_sidebarCollapsed ? 62 : 216);
        var vis = _sidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        LblToday.Visibility = vis;
        LblTasks.Visibility = vis;
        LblPlanning.Visibility = vis;
        LblCalendar.Visibility = vis;
        LblAnalytics.Visibility = vis;
        LblSettings.Visibility = vis;
        SidebarQuickAddLabel.Visibility = vis;
        ShortcutHint.Visibility = vis;
        _ = RefreshSidebarBadgesAsync();
    }

    private static bool IsEditableFocused()
    {
        var fe = Keyboard.FocusedElement as FrameworkElement;
        return fe is System.Windows.Controls.TextBox or System.Windows.Controls.PasswordBox or System.Windows.Controls.ComboBox
               || (fe != null && fe.GetType().Name.Contains("TextBox"));
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // While immersed in Focus Mode, suppress app-wide navigation/editing hotkeys
        if (_focusTimer is { IsActive: true })
        {
            if (e.Key == Key.Space && !IsEditableFocused())
            {
                _focusTimer.TogglePause();
                e.Handled = true;
            }
            return;
        }

        // Always allow Ctrl+K and Esc
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OpenPalette();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape && InspectorDrawer.Visibility == Visibility.Visible)
        {
            CloseInspector();
            e.Handled = true;
            return;
        }

        if (IsEditableFocused())
            return;

        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            if (ContentArea.Content is TodayView todayView && todayView.HandleKeyDown(e.Key))
            {
                e.Handled = true;
                return;
            }
            if (ContentArea.Content is TasksView tasksView && tasksView.HandleKeyDown(e.Key))
            {
                e.Handled = true;
                return;
            }

            switch (e.Key)
            {
                case Key.N:
                    new AddTaskWindow { Owner = this }.ShowDialog();
                    e.Handled = true;
                    return;
                case Key.F:
                    _ = NavigateAndFocusSearchAsync();
                    e.Handled = true;
                    return;
                case Key.D1: case Key.NumPad1: Navigate("Today"); e.Handled = true; return;
                case Key.D2: case Key.NumPad2: Navigate("Tasks"); e.Handled = true; return;
                case Key.D3: case Key.NumPad3: Navigate("Planning"); e.Handled = true; return;
                case Key.D4: case Key.NumPad4: Navigate("Calendar"); e.Handled = true; return;
                case Key.D5: case Key.NumPad5: Navigate("Analytics"); e.Handled = true; return;
                case Key.D6: case Key.NumPad6: Navigate("Settings"); e.Handled = true; return;
            }
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N:
                    new AddTaskWindow { Owner = this }.ShowDialog();
                    e.Handled = true;
                    break;
                case Key.D1: case Key.NumPad1: Navigate("Today"); e.Handled = true; break;
                case Key.D2: case Key.NumPad2: Navigate("Tasks"); e.Handled = true; break;
                case Key.D3: case Key.NumPad3: Navigate("Planning"); e.Handled = true; break;
                case Key.D4: case Key.NumPad4: Navigate("Calendar"); e.Handled = true; break;
                case Key.D5: case Key.NumPad5: Navigate("Analytics"); e.Handled = true; break;
                case Key.D6: case Key.NumPad6: Navigate("Settings"); e.Handled = true; break;
                case Key.F:
                    _ = NavigateAndFocusSearchAsync();
                    e.Handled = true;
                    break;
            }
        }
    }

    private async Task NavigateAndFocusSearchAsync()
    {
        await NavigateAsync("Tasks");
        if (ContentArea.Content is TasksView tv)
            tv.FocusSearchBox();
    }

    private CommandPaletteWindow? _paletteWindow;

    private void OpenPalette()
    {
        if (_palette == null) return;
        if (_paletteWindow != null)
        {
            try { _paletteWindow.Close(); } catch { }
            _paletteWindow = null;
            return;
        }

        var win = new CommandPaletteWindow(_palette) { Owner = this };
        _paletteWindow = win;
        win.Closed += (_, _) =>
        {
            if (ReferenceEquals(_paletteWindow, win))
                _paletteWindow = null;
        };
        win.Show();
        win.Activate();
    }
}
