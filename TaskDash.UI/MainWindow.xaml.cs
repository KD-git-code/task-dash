using System.Drawing;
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
using TaskDash.UI.Themes;
using TaskDash.UI.Toasts;
using TaskDash.UI.Views;
using TaskDash.UI.Windows;
using Forms = System.Windows.Forms;

namespace TaskDash.UI;

public partial class MainWindow : Window
{
    private Forms.NotifyIcon? _trayIcon;
    private bool _reallyExit;
    private IMotionService? _motion;
    private IToastService? _toasts;
    private CommandPaletteService? _palette;
    private ISettingsService? _settings;
    private INavigationService? _nav;
    private string _currentView = "Today";
    private bool _startupToastShown;
    private int _pageTransitionMs = 160;

    // Global hotkey
    private const int HOTKEY_ID = 0x5464; // T D
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint VK_T = 0x54;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public MainWindow()
    {
        InitializeComponent();
        InitTray();
        try
        {
            _motion = App.Services.GetService<IMotionService>();
            _toasts = App.Services.GetService<IToastService>();
            _palette = App.Services.GetService<CommandPaletteService>();
            _settings = App.Services.GetService<ISettingsService>();
            _nav = App.Services.GetService<INavigationService>();
        }
        catch { }

        if (_toasts != null && _motion != null)
            ToastHostControl.Attach(_toasts, _motion, "bottom-right");

        RegisterCommands();
        NavigateToToday();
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
                if (win.ShowDialog() == true)
                    AppEvents.RaiseDataChanged();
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
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "TaskDash",
            Visible = true,
            Icon = SystemIcons.Application
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Dashboard", null, (_, _) => ShowFromTray());
        menu.Items.Add("Add Task", null, (_, _) =>
        {
            ShowFromTray();
            if (new AddTaskWindow { Owner = this }.ShowDialog() == true)
                AppEvents.RaiseDataChanged();
        });
        menu.Items.Add("Today's Tasks", null, (_, _) =>
        {
            ShowFromTray();
            Navigate("Today");
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) =>
        {
            _reallyExit = true;
            Close();
        });
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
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
        if (WindowState == WindowState.Minimized)
        {
            Hide();
            _trayIcon?.ShowBalloonTip(1000, "TaskDash", "Still running in the tray. Ctrl+Shift+T to restore.", Forms.ToolTipIcon.Info);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        try
        {
            var helper = new WindowInteropHelper(this);
            if (helper.Handle != IntPtr.Zero)
                UnregisterHotKey(helper.Handle, HOTKEY_ID);
        }
        catch { }

        _ = PersistUiStateAsync();

        if (!_reallyExit)
        {
            e.Cancel = true;
            WindowState = WindowState.Minimized;
            return;
        }

        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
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

    private async void Navigate(string tag)
    {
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

        var ms = Math.Clamp(_pageTransitionMs, 80, 400);
        var outMs = Math.Max(80, (int)(ms * 0.65));

        if (_motion is { Enabled: true } && ContentArea.Content is UIElement)
        {
            await _motion.FadeAndTranslateAsync(ContentArea, 1, 0, 0, 8, outMs);
            ContentArea.Content = view;
            ContentArea.Opacity = 0;
            if (ContentArea.RenderTransform is not System.Windows.Media.TranslateTransform)
                ContentArea.RenderTransform = new System.Windows.Media.TranslateTransform();
            await _motion.FadeAndTranslateAsync(ContentArea, 0, 1, 10, 0, ms);
        }
        else
        {
            ContentArea.Content = view;
            ContentArea.Opacity = 1;
        }
        SetActiveNav(tag);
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
            var dark = !(ThemeManager.Current.Definition.IsLight);
            WindowBackdrop.Apply(this, s.UseMicaBackdrop, dark);
            ThemeManager.ThemeChanged += OnThemeChanged;

            if (_motion != null)
                _motion.Enabled = s.AnimationsEnabled;

            ApplyPageTransitionMs(s.PageTransitionMs);
            ToastHostControl.SetPosition(s.ToastPosition);
            ApplyToastAlignment(s.ToastPosition);
            ApplyUiScaleFromSettings(s.UiScalePercent);

            // Restore window bounds (ignore 0,0 sentinel from first-run schema defaults)
            if (s.WindowWidth > 200 && s.WindowHeight > 200)
            {
                Width = s.WindowWidth;
                Height = s.WindowHeight;
                if (!double.IsNaN(s.WindowLeft) && !double.IsNaN(s.WindowTop)
                    && (Math.Abs(s.WindowLeft) > 0.5 || Math.Abs(s.WindowTop) > 0.5))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = s.WindowLeft;
                    Top = s.WindowTop;
                }
            }
            if (s.WindowMaximized)
                WindowState = WindowState.Maximized;

            // Restore last view
            if (!string.IsNullOrWhiteSpace(s.LastView) && s.LastView != "Today")
                Navigate(s.LastView);

            RegisterGlobalHotkey();
            await ShowStartupToastAsync();
        }
        catch
        {
            WindowBackdrop.Apply(this, false, true);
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
            RegisterHotKey(helper.Handle, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT, VK_T);
        }
        catch { }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_HOTKEY = 0x0312;
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            ShowFromTray();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void OnThemeChanged(ThemePalette p)
    {
        try
        {
            var settings = App.Services.GetRequiredService<ISettingsService>();
            var s = settings.GetAsync().GetAwaiter().GetResult();
            WindowBackdrop.Apply(this, s.UseMicaBackdrop, !p.Definition.IsLight);
        }
        catch { }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaxRestore_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private static bool IsEditableFocused()
    {
        var fe = Keyboard.FocusedElement as FrameworkElement;
        return fe is System.Windows.Controls.TextBox or System.Windows.Controls.PasswordBox or System.Windows.Controls.ComboBox
               || (fe != null && fe.GetType().Name.Contains("TextBox"));
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // Always allow Ctrl+K and Esc
        if (e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OpenPalette();
            e.Handled = true;
            return;
        }

        if (IsEditableFocused())
            return;

        if (Keyboard.Modifiers == ModifierKeys.None)
        {
            switch (e.Key)
            {
                case Key.N:
                    if (new AddTaskWindow { Owner = this }.ShowDialog() == true)
                        AppEvents.RaiseDataChanged();
                    e.Handled = true;
                    return;
                case Key.F:
                    Navigate("Tasks");
                    if (ContentArea.Content is TasksView tv) tv.FocusSearchBox();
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
                    if (new AddTaskWindow { Owner = this }.ShowDialog() == true)
                        AppEvents.RaiseDataChanged();
                    e.Handled = true;
                    break;
                case Key.D1: case Key.NumPad1: Navigate("Today"); e.Handled = true; break;
                case Key.D2: case Key.NumPad2: Navigate("Tasks"); e.Handled = true; break;
                case Key.D3: case Key.NumPad3: Navigate("Planning"); e.Handled = true; break;
                case Key.D4: case Key.NumPad4: Navigate("Calendar"); e.Handled = true; break;
                case Key.D5: case Key.NumPad5: Navigate("Analytics"); e.Handled = true; break;
                case Key.D6: case Key.NumPad6: Navigate("Settings"); e.Handled = true; break;
                case Key.F:
                    Navigate("Tasks");
                    if (ContentArea.Content is TasksView tv) tv.FocusSearchBox();
                    e.Handled = true;
                    break;
            }
        }
    }

    private void OpenPalette()
    {
        if (_palette == null) return;
        var win = new CommandPaletteWindow(_palette) { Owner = this };
        win.ShowDialog();
    }
}
