using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TaskDash.UI.Models;

namespace TaskDash.UI.Controls;

public enum TaskRowMenuMode
{
    /// <summary>Today / Planning / Calendar: Edit + Delete (+ Archive optional).</summary>
    Stream,
    /// <summary>Tasks page: Edit, Close, Reopen, Archive, Delete.</summary>
    Tasks
}

public partial class TaskRowControl : UserControl
{
    public static readonly DependencyProperty VmProperty =
        DependencyProperty.Register(
            nameof(Vm), typeof(TaskRowVm), typeof(TaskRowControl),
            new PropertyMetadata(null, (d, e) =>
            {
                if (d is TaskRowControl c)
                {
                    c.DataContext = e.NewValue;
                    if (e.NewValue is TaskRowVm vm)
                        c.DoneCheck.Visibility = vm.ShowCheckbox ? Visibility.Visible : Visibility.Collapsed;
                }
            }));

    public static readonly DependencyProperty MenuModeProperty =
        DependencyProperty.Register(
            nameof(MenuMode), typeof(TaskRowMenuMode), typeof(TaskRowControl),
            new PropertyMetadata(TaskRowMenuMode.Stream));

    public TaskRowVm? Vm
    {
        get => (TaskRowVm?)GetValue(VmProperty);
        set => SetValue(VmProperty, value);
    }

    public TaskRowMenuMode MenuMode
    {
        get => (TaskRowMenuMode)GetValue(MenuModeProperty);
        set => SetValue(MenuModeProperty, value);
    }

    public event Action<TaskRowVm>? CompleteRequested;
    public event Action<TaskRowVm>? UncompleteRequested;
    public event Action<TaskRowVm>? EditRequested;
    public event Action<TaskRowVm>? FocusRequested;
    public event Action<TaskRowVm>? InspectRequested;
    public event Action<TaskRowVm>? CloseRequested;
    public event Action<TaskRowVm>? ReopenRequested;
    public event Action<TaskRowVm>? ArchiveRequested;
    public event Action<TaskRowVm>? DeleteRequested;

    public void SetSelected(bool selected)
    {
        if (RowBorder == null) return;
        if (selected)
        {
            RowBorder.SetResourceReference(Border.BorderBrushProperty, "Theme.Accent");
            RowBorder.BorderThickness = new Thickness(1.5);
        }
        else
        {
            RowBorder.ClearValue(Border.BorderBrushProperty);
            RowBorder.ClearValue(Border.BorderThicknessProperty);
        }
    }

    public TaskRowControl()
    {
        InitializeComponent();
    }

    private void Row_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        HoverActions.IsHitTestVisible = true;
        HoverActions.Opacity = 1;
    }

    private void Row_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        HoverActions.Opacity = 0;
        HoverActions.IsHitTestVisible = false;
    }

    private void Done_Checked(object sender, RoutedEventArgs e)
    {
        if (Vm is not { IsCompleted: false } vm) return;
        AnimateStatusStripToSuccess();
        CompleteRequested?.Invoke(vm);
        try
        {
            var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
            if (motion != null && RowBorder != null)
            {
                var color = System.Windows.Media.Color.FromRgb(0x34, 0xD3, 0x99);
                try
                {
                    if (System.Windows.Application.Current?.Resources["Theme.Success"] is System.Windows.Media.SolidColorBrush b)
                        color = b.Color;
                }
                catch { }
                _ = motion.WaveFlashAsync(RowBorder, color, 400);
            }
        }
        catch { }
    }

    private void AnimateStatusStripToSuccess()
    {
        if (StatusStrip == null) return;
        var motion = App.Services.GetService<TaskDash.UI.Motion.IMotionService>();
        if (motion is { EffectiveEnabled: false }) return;
        var to = System.Windows.Media.Color.FromRgb(0x22, 0xC5, 0x5E);
        try
        {
            if (System.Windows.Application.Current?.Resources["Theme.Success"] is SolidColorBrush ok)
                to = ok.Color;
        }
        catch { }

        var from = to;
        if (StatusStrip.Background is SolidColorBrush existing)
            from = existing.Color;

        var brush = new SolidColorBrush(from);
        StatusStrip.Background = brush;
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new System.Windows.Media.Animation.QuadraticEase
            {
                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
            }
        });
    }

    private void Done_Unchecked(object sender, RoutedEventArgs e)
    {
        if (Vm is { IsCompleted: true } vm) UncompleteRequested?.Invoke(vm);
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (Vm != null) EditRequested?.Invoke(Vm);
    }

    private void Focus_Click(object sender, RoutedEventArgs e)
    {
        if (Vm != null) FocusRequested?.Invoke(Vm);
    }

    private void Row_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.Handled || Vm == null) return;
        // Ignore clicks originating from buttons or checkbox
        var src = e.OriginalSource as DependencyObject;
        while (src != null && src != RowBorder)
        {
            if (src is Button or CheckBox) return;
            src = src is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(src)
                : LogicalTreeHelper.GetParent(src);
        }
        InspectRequested?.Invoke(Vm);
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (Vm == null) return;
        var menu = BuildThemedMenu();
        void Add(string h, Action a)
        {
            var mi = new MenuItem { Header = h };
            mi.Click += (_, _) => a();
            menu.Items.Add(mi);
        }

        if (MenuMode == TaskRowMenuMode.Stream)
        {
            if (!Vm.IsCompleted && Vm.InstanceId != Guid.Empty)
                Add("Start focus", () => FocusRequested?.Invoke(Vm));
            Add("Inspect", () => InspectRequested?.Invoke(Vm));
            Add("Edit", () => EditRequested?.Invoke(Vm));
            menu.Items.Add(new Separator());
            Add("Archive task", () => ArchiveRequested?.Invoke(Vm));
            Add("Delete task", () => DeleteRequested?.Invoke(Vm));
        }
        else
        {
            Add("Edit", () => EditRequested?.Invoke(Vm));
            if (Vm.CanClose) Add("Close", () => CloseRequested?.Invoke(Vm));
            if (Vm.CanReopen) Add("Reopen", () => ReopenRequested?.Invoke(Vm));
            menu.Items.Add(new Separator());
            Add("Archive task", () => ArchiveRequested?.Invoke(Vm));
            Add("Delete task", () => DeleteRequested?.Invoke(Vm));
        }

        menu.PlacementTarget = MoreBtn;
        menu.IsOpen = true;
    }

    private static ContextMenu BuildThemedMenu()
    {
        var menu = new ContextMenu();
        TrySet(menu, BackgroundProperty, "Theme.SurfaceElevated");
        TrySet(menu, ForegroundProperty, "Theme.TextPrimary");
        TrySet(menu, BorderBrushProperty, "Theme.Border");
        menu.BorderThickness = new Thickness(1);
        menu.Padding = new Thickness(4);
        return menu;
    }

    private static void TrySet(FrameworkElement el, DependencyProperty dp, string key)
    {
        try
        {
            if (System.Windows.Application.Current?.Resources[key] is Brush b)
                el.SetValue(dp, b);
        }
        catch { }
    }
}
