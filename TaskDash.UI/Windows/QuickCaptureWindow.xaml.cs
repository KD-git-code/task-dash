using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.UI.Motion;
using TaskDash.UI.Toasts;

namespace TaskDash.UI.Windows;

public partial class QuickCaptureWindow : Window
{
    private readonly ITaskService _taskService;
    private readonly IToastService? _toastService;
    private bool _closing;

    public QuickCaptureWindow()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        _toastService = App.Services.GetService<IToastService>();

        Loaded += async (_, _) =>
        {
            try
            {
                // Position centered horizontally near top ~22% of WorkArea
                var workArea = SystemParameters.WorkArea;
                Left = workArea.Left + (workArea.Width - Width) / 2;
                Top = workArea.Top + workArea.Height * 0.22;

                Activate();
                InputBox.Focus();
                Keyboard.Focus(InputBox);
                UpdatePreview();

                var motion = App.Services.GetService<IMotionService>();
                if (motion is { EffectiveEnabled: true } && Content is UIElement el)
                {
                    el.Opacity = 0;
                    await motion.DialogOpacityAsync(el, 0, 1, 130);
                }
            }
            catch { }
        };
    }

    private void SafeClose()
    {
        if (_closing) return;
        _closing = true;
        try { Close(); } catch { }
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (_closing) return;
        System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            if (!_closing) SafeClose();
        }, System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            SafeClose();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitTask();
        }
    }

    private void InputBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePlaceholder();
        UpdatePreview();
    }

    private void UpdatePlaceholder()
    {
        if (PlaceholderText == null || InputBox == null) return;
        PlaceholderText.Visibility = string.IsNullOrEmpty(InputBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdatePreview()
    {
        if (PreviewPanel == null || InputBox == null) return;
        PreviewPanel.Children.Clear();

        var raw = InputBox.Text;
        if (string.IsNullOrWhiteSpace(raw)) return;

        var parsed = QuickAddParser.Parse(raw);

        // 1. Due chip
        if (parsed.Deadline.HasValue)
        {
            AddChip(parsed.Deadline.Value.ToString("ddd MMM d, h:mm tt"));
        }

        // 2. Priority chip if not Normal
        if (parsed.Priority != Priority.Normal)
        {
            AddChip($"!{parsed.Priority.ToString().ToLowerInvariant()}");
        }

        // 3. Estimated minutes chip
        if (parsed.EstimatedMinutes.HasValue)
        {
            AddChip($"~{parsed.EstimatedMinutes.Value}m");
        }

        // 4. Hash tokens
        foreach (var tag in parsed.HashTokens)
        {
            AddChip($"#{tag}");
        }
    }

    private void AddChip(string text)
    {
        var border = new Border
        {
            Background = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Theme.Surface"),
            BorderBrush = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Theme.Border"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(0, 0, 6, 4)
        };

        var tb = new TextBlock
        {
            Text = text,
            FontSize = 11,
            Foreground = (System.Windows.Media.Brush)System.Windows.Application.Current.FindResource("Theme.TextSecondary")
        };
        border.Child = tb;
        PreviewPanel.Children.Add(border);
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        SubmitTask();
    }

    private async void SubmitTask()
    {
        if (_closing) return;
        var raw = InputBox?.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            SafeClose();
            return;
        }

        try
        {
            var parsed = QuickAddParser.Parse(raw);
            if (string.IsNullOrWhiteSpace(parsed.Title))
            {
                SafeClose();
                return;
            }

            // Match hash tokens against categories
            Guid? categoryId = null;
            var extraTags = new List<string>();
            if (parsed.HashTokens.Count > 0)
            {
                var categories = await _taskService.GetCategoriesAsync();
                foreach (var token in parsed.HashTokens)
                {
                    var cat = categories.FirstOrDefault(c => string.Equals(c.Name, token, StringComparison.OrdinalIgnoreCase));
                    if (cat != null && !categoryId.HasValue)
                    {
                        categoryId = cat.Id;
                    }
                    else
                    {
                        extraTags.Add(token);
                    }
                }
            }

            var writeModel = new TaskWriteRequest
            {
                Title = parsed.Title.Trim(),
                Type = TaskType.OneTime,
                Priority = parsed.Priority,
                CategoryId = categoryId,
                EstimatedMinutes = parsed.EstimatedMinutes,
                Deadline = parsed.Deadline, // Note: if !parsed.Deadline.HasValue, Deadline is null!
                TagsText = extraTags.Count > 0 ? string.Join(", ", extraTags) : null
            };

            await _taskService.CreateFromWriteAsync(writeModel);

            // Raise data changed event
            AppEvents.RaiseDataChanged();

            // Show toast
            if (_toastService != null)
            {
                _toastService.Success(parsed.Title.Trim());
            }
            else
            {
                App.ShowToast("Task added", parsed.Title.Trim());
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"QuickCapture error: {ex.Message}");
        }
        finally
        {
            SafeClose();
        }
    }
}
