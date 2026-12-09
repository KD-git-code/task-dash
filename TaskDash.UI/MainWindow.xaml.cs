using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TaskDash.UI.Views;
using TaskDash.UI.Windows;
using TaskDash.UI.Themes;
using TaskDash.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Forms = System.Windows.Forms;

namespace TaskDash.UI;

public partial class MainWindow : Window
{
    private Forms.NotifyIcon? _trayIcon;
    private bool _reallyExit;

    public MainWindow()
    {
        InitializeComponent();
        InitTray();
        NavigateToToday();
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
            var win = new AddTaskWindow { Owner = this };
            win.ShowDialog();
        });
        menu.Items.Add("Today's Tasks", null, (_, _) =>
        {
            ShowFromTray();
            NavigateToToday();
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

    private void ShowFromTray()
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
            if (_trayIcon != null)
                _trayIcon.ShowBalloonTip(1000, "TaskDash", "Still running in the tray.", Forms.ToolTipIcon.Info);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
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

    private void SetActiveNav(string tag)
    {
        var buttons = new[] { NavToday, NavTasks, NavPlanning, NavCalendar, NavAnalytics, NavSettings };
        foreach (var btn in buttons)
        {
            var isActive = string.Equals(btn.Tag as string, tag, StringComparison.OrdinalIgnoreCase);
            btn.Style = (Style)FindResource(isActive ? "NavButtonActive" : "NavButton");
        }
    }

    private void NavigateToToday()
    {
        ContentArea.Content = new TodayView();
        SetActiveNav("Today");
    }

    private void NavToday_Click(object sender, RoutedEventArgs e) => NavigateToToday();

    private void NavTasks_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new TasksView();
        SetActiveNav("Tasks");
    }

    private void NavPlanning_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new PlanningView();
        SetActiveNav("Planning");
    }

    private void NavCalendar_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new CalendarView();
        SetActiveNav("Calendar");
    }

    private void NavAnalytics_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new AnalyticsView();
        SetActiveNav("Analytics");
    }

    private void NavSettings_Click(object sender, RoutedEventArgs e)
    {
        ContentArea.Content = new SettingsView();
        SetActiveNav("Settings");
    }


    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var settings = App.Services.GetRequiredService<ISettingsService>();
            var s = await settings.GetAsync();
            var dark = !(ThemeManager.Current.Definition.IsLight);
            WindowBackdrop.Apply(this, s.UseMicaBackdrop, dark);
            ThemeManager.ThemeChanged += OnThemeChanged;
        }
        catch
        {
            WindowBackdrop.Apply(this, false, true);
        }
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

    private void Minimize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void MaxRestore_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e)
        => Close();

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.N:
                {
                    var win = new AddTaskWindow { Owner = this };
                    if (win.ShowDialog() == true)
                    {
                        if (ContentArea.Content is TodayView)
                            ContentArea.Content = new TodayView();
                        else if (ContentArea.Content is TasksView)
                            ContentArea.Content = new TasksView();
                    }
                    e.Handled = true;
                    break;
                }
                case Key.D1:
                case Key.NumPad1:
                    NavigateToToday();
                    e.Handled = true;
                    break;
                case Key.D2:
                case Key.NumPad2:
                    ContentArea.Content = new TasksView();
                    SetActiveNav("Tasks");
                    e.Handled = true;
                    break;
                case Key.D3:
                case Key.NumPad3:
                    ContentArea.Content = new PlanningView();
                    SetActiveNav("Planning");
                    e.Handled = true;
                    break;
                case Key.D4:
                case Key.NumPad4:
                    ContentArea.Content = new CalendarView();
                    SetActiveNav("Calendar");
                    e.Handled = true;
                    break;
                case Key.D5:
                case Key.NumPad5:
                    ContentArea.Content = new AnalyticsView();
                    SetActiveNav("Analytics");
                    e.Handled = true;
                    break;
                case Key.D6:
                case Key.NumPad6:
                    ContentArea.Content = new SettingsView();
                    SetActiveNav("Settings");
                    e.Handled = true;
                    break;
                case Key.F:
                {
                    var tasksView = new TasksView();
                    ContentArea.Content = tasksView;
                    SetActiveNav("Tasks");
                    tasksView.FocusSearchBox();
                    e.Handled = true;
                    break;
                }
            }
        }
    }
}
