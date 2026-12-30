using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Motion;
using TaskDash.UI.Services;
using TaskDash.UI.Toasts;
using TaskDash.UI.Windows;

namespace TaskDash.UI.Views;

public partial class TasksView : UserControl
{
    private readonly ITaskService _taskService;
    private readonly ISettingsService _settings;
    private readonly IMotionService? _motion;
    private readonly DispatcherTimer _searchTimer;
    private bool _stale = true;
    private bool _filtersRestored;
    private bool _restoringFilters;
    private bool _sortDescending = true;
    private bool _cardView;
    private bool _isTransitioningView;
    private List<TaskRow> _currentRows = new();
    private List<SavedSmartView> _savedViews = new();
    private string? _activeSavedViewName;
    private HashSet<Guid> _previousVisibleIds = new();
    private int _selectedIndex = -1;

    public TasksView()
    {
        InitializeComponent();
        _taskService = App.Services.GetRequiredService<ITaskService>();
        _settings = App.Services.GetRequiredService<ISettingsService>();
        _motion = App.Services.GetService<IMotionService>();

        _searchTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(260)
        };
        _searchTimer.Tick += async (_, _) =>
        {
            _searchTimer.Stop();
            await ApplyServerFilterAsync(animateTransition: true);
        };

        AppEvents.DataChanged += OnDataChanged;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_stale)
            await RefreshAsync();
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded)
        {
            _stale = true;
            return;
        }
        await RefreshAsync();
    }

    public void FocusSearchBox()
    {
        void Focus()
        {
            SearchBox.Focusable = true;
            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
        }

        if (IsLoaded)
            Dispatcher.BeginInvoke(Focus, DispatcherPriority.Loaded);
        else
            Loaded += (_, _) =>
                Dispatcher.BeginInvoke(Focus, DispatcherPriority.Loaded);
    }

    private async Task RefreshAsync()
    {
        var cats = (await _taskService.GetCategoriesAsync()).ToList();
        var catItems = new List<Category> { new Category { Id = Guid.Empty, Name = "All categories" } };
        catItems.AddRange(cats);
        var prevCat = FilterCategory.SelectedValue;
        FilterCategory.ItemsSource = catItems;
        if (prevCat is Guid g && catItems.Any(c => c.Id == g))
            FilterCategory.SelectedValue = g;
        else
            FilterCategory.SelectedIndex = 0;

        if (!_filtersRestored)
        {
            _filtersRestored = true;
            await RestoreSavedFiltersAsync(catItems);
        }

        await ApplyServerFilterAsync(persist: false, animateTransition: false);
    }

    private async Task RestoreSavedFiltersAsync(List<Category> catItems)
    {
        try
        {
            var s = await _settings.GetAsync();
            if (string.IsNullOrWhiteSpace(s.TasksFilterJson)) return;
            var saved = JsonSerializer.Deserialize<SavedTasksFilter>(s.TasksFilterJson);
            if (saved == null) return;

            _restoringFilters = true;
            SearchBox.Text = saved.Search ?? "";
            FilterTag.Text = saved.Tag ?? "";
            if (saved.CategoryId is Guid cid && catItems.Any(c => c.Id == cid))
                FilterCategory.SelectedValue = cid;
            FilterPriority.SelectedIndex = Math.Clamp(saved.PriorityIndex, 0, FilterPriority.Items.Count - 1);
            FilterType.SelectedIndex = Math.Clamp(saved.TypeIndex, 0, FilterType.Items.Count - 1);
            ShowArchived.IsChecked = saved.ShowArchived;
            FilterOverdue.IsChecked = saved.OverdueOnly;
            if (SortByBox != null)
                SortByBox.SelectedIndex = Math.Clamp(saved.SortByIndex, 0, SortByBox.Items.Count - 1);
            _sortDescending = saved.SortDescending ?? true;
            UpdateSortDirButton();

            _cardView = saved.CardView ?? false;
            ApplyViewModeImmediate(_cardView);

            if (!string.IsNullOrWhiteSpace(s.SavedViewsJson))
            {
                _savedViews = JsonSerializer.Deserialize<List<SavedSmartView>>(s.SavedViewsJson) ?? new();
                RenderSavedViewsBar();
            }
        }
        catch { }
        finally
        {
            _restoringFilters = false;
        }
    }

    private void UpdateSortDirButton()
    {
        if (SortDirBtn != null)
            SortDirBtn.Content = _sortDescending ? "↓ Desc" : "↑ Asc";
    }

    private void UpdateViewModeButtons()
    {
        ViewListBtn.Style = (Style)FindResource(_cardView ? "BtnGhost" : "BtnSecondary");
        ViewCardsBtn.Style = (Style)FindResource(_cardView ? "BtnSecondary" : "BtnGhost");
    }

    private void ApplyViewModeImmediate(bool cardView)
    {
        _cardView = cardView;
        TaskList.ItemTemplate = (DataTemplate)FindResource(_cardView ? "CardItemTemplate" : "ListItemTemplate");
        TaskList.ItemsPanel = (ItemsPanelTemplate)FindResource(_cardView ? "CardItemsPanel" : "ListItemsPanel");
        UpdateViewModeButtons();
    }

    private async Task PersistFiltersAsync()
    {
        try
        {
            var dto = new SavedTasksFilter
            {
                Search = SearchBox.Text,
                Tag = FilterTag.Text,
                CategoryId = FilterCategory.SelectedValue is Guid g && g != Guid.Empty ? g : null,
                PriorityIndex = FilterPriority.SelectedIndex,
                TypeIndex = FilterType.SelectedIndex,
                ShowArchived = ShowArchived.IsChecked == true,
                OverdueOnly = FilterOverdue.IsChecked == true,
                SortByIndex = SortByBox?.SelectedIndex ?? 0,
                SortDescending = _sortDescending,
                CardView = _cardView
            };
            var s = await _settings.GetAsync();
            s.TasksFilterJson = JsonSerializer.Serialize(dto);
            await _settings.SaveAsync(s);
        }
        catch { }
    }

    private class SavedTasksFilter
    {
        public string? Search { get; set; }
        public string? Tag { get; set; }
        public Guid? CategoryId { get; set; }
        public int PriorityIndex { get; set; }
        public int TypeIndex { get; set; }
        public bool ShowArchived { get; set; }
        public bool OverdueOnly { get; set; }
        public int SortByIndex { get; set; }
        public bool? SortDescending { get; set; }
        public bool? CardView { get; set; }
    }

    private sealed class SavedSmartView : SavedTasksFilter
    {
        public string Name { get; set; } = "";
    }

    private void ToggleSaveView_Click(object sender, RoutedEventArgs e)
    {
        SaveViewPanel.Visibility = SaveViewPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed : Visibility.Visible;
        if (SaveViewPanel.Visibility == Visibility.Visible)
        {
            SaveViewNameBox.Text = "";
            SaveViewNameBox.Focus();
        }
    }

    private void CancelSaveView_Click(object sender, RoutedEventArgs e) => SaveViewPanel.Visibility = Visibility.Collapsed;

    private async void SaveViewNameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; await SaveCurrentSmartViewAsync(); }
        else if (e.Key == Key.Escape) { e.Handled = true; SaveViewPanel.Visibility = Visibility.Collapsed; }
    }

    private async void ConfirmSaveView_Click(object sender, RoutedEventArgs e) => await SaveCurrentSmartViewAsync();

    private async Task SaveCurrentSmartViewAsync()
    {
        var name = SaveViewNameBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        _savedViews.RemoveAll(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));
        _savedViews.Add(new SavedSmartView
        {
            Name = name,
            Search = SearchBox.Text,
            Tag = FilterTag.Text,
            CategoryId = FilterCategory.SelectedValue is Guid g && g != Guid.Empty ? g : null,
            PriorityIndex = FilterPriority.SelectedIndex,
            TypeIndex = FilterType.SelectedIndex,
            ShowArchived = ShowArchived.IsChecked == true,
            OverdueOnly = FilterOverdue.IsChecked == true,
            SortByIndex = SortByBox?.SelectedIndex ?? 0,
            SortDescending = _sortDescending,
            CardView = _cardView
        });
        _activeSavedViewName = name;
        SaveViewPanel.Visibility = Visibility.Collapsed;
        await PersistSavedViewsAsync();
        RenderSavedViewsBar();
        App.Services.GetService<IToastService>()?.Success($"Saved smart view \"{name}\"");
    }

    private async Task PersistSavedViewsAsync()
    {
        try
        {
            var s = await _settings.GetAsync();
            s.SavedViewsJson = JsonSerializer.Serialize(_savedViews);
            await _settings.SaveAsync(s);
        }
        catch { }
    }

    private void RenderSavedViewsBar()
    {
        SavedViewsBar.Children.Clear();
        if (_savedViews.Count == 0)
        {
            SavedViewsBar.Visibility = Visibility.Collapsed;
            return;
        }
        SavedViewsBar.Visibility = Visibility.Visible;

        foreach (var v in _savedViews)
        {
            var view = v;
            var isActive = string.Equals(_activeSavedViewName, view.Name, StringComparison.OrdinalIgnoreCase);

            var pill = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 3, 6, 3),
                Margin = new Thickness(0, 0, 8, 6),
                Cursor = Cursors.Hand
            };
            pill.SetResourceReference(Border.BackgroundProperty, isActive ? "Theme.NavActiveBackground" : "Theme.SurfaceElevated");
            pill.SetResourceReference(Border.BorderBrushProperty, isActive ? "Theme.Accent" : "Theme.BorderSubtle");

            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var lbl = new TextBlock
            {
                Text = "★ " + view.Name,
                FontSize = 11.5,
                FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            lbl.SetResourceReference(TextBlock.ForegroundProperty, isActive ? "Theme.Accent" : "Theme.TextPrimary");
            sp.Children.Add(lbl);

            var del = new Button
            {
                Content = "✕",
                Style = (Style)FindResource("BtnGhost"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 0, 4, 0),
                FontSize = 10,
                ToolTip = "Delete smart view"
            };
            del.Click += async (_, e) =>
            {
                e.Handled = true;
                _savedViews.RemoveAll(x => string.Equals(x.Name, view.Name, StringComparison.OrdinalIgnoreCase));
                if (string.Equals(_activeSavedViewName, view.Name, StringComparison.OrdinalIgnoreCase))
                    _activeSavedViewName = null;
                await PersistSavedViewsAsync();
                RenderSavedViewsBar();
            };
            sp.Children.Add(del);

            pill.Child = sp;
            pill.MouseLeftButtonUp += async (_, e) =>
            {
                if (e.OriginalSource is DependencyObject dep && FindParent<Button>(dep) != null) return;
                await ApplySmartViewAsync(view);
            };
            SavedViewsBar.Children.Add(pill);
        }
    }

    private async Task ApplySmartViewAsync(SavedSmartView view)
    {
        _restoringFilters = true;
        try
        {
            SearchBox.Text = view.Search ?? "";
            FilterTag.Text = view.Tag ?? "";
            if (view.CategoryId is Guid cid)
                FilterCategory.SelectedValue = cid;
            else if (FilterCategory.Items.Count > 0)
                FilterCategory.SelectedIndex = 0;
            FilterPriority.SelectedIndex = Math.Clamp(view.PriorityIndex, 0, FilterPriority.Items.Count - 1);
            FilterType.SelectedIndex = Math.Clamp(view.TypeIndex, 0, FilterType.Items.Count - 1);
            ShowArchived.IsChecked = view.ShowArchived;
            FilterOverdue.IsChecked = view.OverdueOnly;
            if (SortByBox != null)
                SortByBox.SelectedIndex = Math.Clamp(view.SortByIndex, 0, SortByBox.Items.Count - 1);
            _sortDescending = view.SortDescending ?? true;
            UpdateSortDirButton();
            _activeSavedViewName = view.Name;
            if (view.CardView.HasValue && view.CardView.Value != _cardView)
                ApplyViewModeImmediate(view.CardView.Value);
        }
        finally
        {
            _restoringFilters = false;
        }
        RenderSavedViewsBar();
        await ApplyServerFilterAsync(animateTransition: true);
    }

    private TaskFilter BuildFilter()
    {
        var filter = new TaskFilter
        {
            SearchText = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim(),
            Tag = string.IsNullOrWhiteSpace(FilterTag.Text) ? null : FilterTag.Text.Trim(),
            IsArchived = ShowArchived.IsChecked == true ? true : false,
            IsOverdue = FilterOverdue.IsChecked == true ? true : null
        };

        if (FilterCategory.SelectedValue is Guid catId && catId != Guid.Empty)
            filter.CategoryId = catId;

        if (FilterPriority.SelectedIndex > 0)
            filter.Priority = (Priority)(FilterPriority.SelectedIndex - 1);

        switch (FilterType.SelectedIndex)
        {
            case 1: filter.Type = TaskType.OneTime; break;
            case 2: filter.Type = TaskType.Daily; break;
            case 3: filter.Type = TaskType.CustomRecurring; break;
            case 4: filter.IsRecurring = true; break;
        }

        return filter;
    }

    private async Task ApplyServerFilterAsync(bool persist = true, bool animateTransition = false)
    {
        if (persist && !_restoringFilters)
            _ = PersistFiltersAsync();
        var filter = BuildFilter();
        var tasks = (await _taskService.FilterTasksAsync(filter)).ToList();
        var rows = new List<TaskRow>();
        var today = DateTime.Today;
        var todayInstances = (await _taskService.GetInstancesForDateAsync(today)).ToList();
        var overdueInstances = (await _taskService.GetOverdueInstancesAsync()).ToList();

        foreach (var task in tasks)
        {
            var inst = todayInstances.FirstOrDefault(i => i.TaskId == task.Id)
                       ?? overdueInstances.FirstOrDefault(i => i.TaskId == task.Id);
            var row = ToRow(task, inst);
            try
            {
                if (inst != null)
                {
                    var done = inst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
                    var open = !done && inst.Status != CompletionStatus.Skipped;

                    row.CanReopen = done;
                    row.CanClose = open;
                    row.IsCompleted = done;

                    if (done)
                    {
                        row.StatusLabel = "Done";
                        row.IsOverdue = false;
                        row.IsDueToday = false;
                    }
                    else if (inst.Status == CompletionStatus.Overdue
                             || inst.ScheduledDate.Date < today)
                    {
                        row.IsOverdue = true;
                        row.IsDueToday = false;
                        row.StatusLabel = "Overdue";
                    }
                    else if (inst.ScheduledDate.Date == today)
                    {
                        row.IsDueToday = true;
                        row.IsOverdue = false;
                        row.StatusLabel = "Due today";
                    }
                }
                else
                {
                    row.CanReopen = false;
                }
            }
            catch
            {
                row.CanReopen = false;
            }
            rows.Add(row);
        }

        rows = ApplySort(rows);
        var nextIds = rows.Select(r => r.Id).ToHashSet();
        var animate = animateTransition && _motion is { EffectiveEnabled: true } && _currentRows.Count > 0;

        // Smooth exit collapse for ineligible items before swapping ItemsSource
        if (animate)
        {
            var removedIds = _previousVisibleIds.Except(nextIds).ToHashSet();
            if (removedIds.Count > 0)
            {
                var animatedAny = false;
                for (int i = 0; i < Math.Min(_currentRows.Count, 18); i++)
                {
                    if (!removedIds.Contains(_currentRows[i].Id)) continue;
                    if (TaskList.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement container)
                    {
                        animatedAny = true;
                        var sc = new ScaleTransform(1, 1);
                        container.RenderTransform = sc;
                        container.RenderTransformOrigin = new System.Windows.Point(0.5, 0);
                        sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.72, TimeSpan.FromMilliseconds(100)));
                        container.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(100)));
                    }
                }
                if (animatedAny)
                    await Task.Delay(105);
            }
            else
            {
                // Pure sort change: gentle fade dip
                TaskList.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.5, TimeSpan.FromMilliseconds(75)));
                await Task.Delay(80);
            }
        }

        var newlyAddedIds = nextIds.Except(_previousVisibleIds).ToHashSet();
        _currentRows = rows;
        if (_selectedIndex >= _currentRows.Count)
            _selectedIndex = _currentRows.Count > 0 ? _currentRows.Count - 1 : -1;
        if (_selectedIndex >= 0 && _selectedIndex < _currentRows.Count)
            _currentRows[_selectedIndex].IsSelected = true;

        TaskList.ItemsSource = _currentRows;
        if (EmptyState != null)
            EmptyState.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (animate)
        {
            TaskList.BeginAnimation(OpacityProperty, new DoubleAnimation(TaskList.Opacity, 1, TimeSpan.FromMilliseconds(140)));
            _ = StaggerRevealVisibleItemsAsync(onlyIds: newlyAddedIds.Count > 0 ? newlyAddedIds : null, maxCount: 14);
        }

        _previousVisibleIds = nextIds;
        _stale = false;
    }

    private async Task StaggerRevealVisibleItemsAsync(HashSet<Guid>? onlyIds = null, int maxCount = 12)
    {
        if (_motion is not { EffectiveEnabled: true }) return;
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var revealed = 0;
        var limit = Math.Min(_currentRows.Count, 30);

        for (int i = 0; i < limit && revealed < maxCount; i++)
        {
            if (onlyIds != null && !onlyIds.Contains(_currentRows[i].Id))
                continue;
            if (TaskList.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container)
                continue;

            var tt = new TranslateTransform(0, 10);
            container.RenderTransform = tt;
            container.Opacity = 0;

            var delay = TimeSpan.FromMilliseconds(revealed * 18);
            var dur = TimeSpan.FromMilliseconds(180);

            container.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur)
            {
                BeginTime = delay,
                EasingFunction = ease
            });
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, dur)
            {
                BeginTime = delay,
                EasingFunction = ease
            });
            revealed++;
        }
    }

    private async void ViewList_Click(object sender, RoutedEventArgs e)
    {
        if (!_cardView || _isTransitioningView) return;
        await ToggleViewModeAnimatedAsync(toCards: false);
    }

    private async void ViewCards_Click(object sender, RoutedEventArgs e)
    {
        if (_cardView || _isTransitioningView) return;
        await ToggleViewModeAnimatedAsync(toCards: true);
    }

    private async Task ToggleViewModeAnimatedAsync(bool toCards)
    {
        _isTransitioningView = true;
        try
        {
            var animate = _motion is { EffectiveEnabled: true };
            if (animate)
            {
                var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
                var dur = TimeSpan.FromMilliseconds(110);
                TaskList.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, dur) { EasingFunction = easeIn });
                TaskListTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -6, dur) { EasingFunction = easeIn });
                await Task.Delay(115);
            }

            ApplyViewModeImmediate(toCards);
            _ = PersistFiltersAsync();

            if (animate)
            {
                TaskList.BeginAnimation(OpacityProperty, null);
                TaskList.Opacity = 1;
                TaskListTransform.BeginAnimation(TranslateTransform.YProperty, null);
                TaskListTransform.Y = 0;
                await StaggerRevealVisibleItemsAsync(onlyIds: null, maxCount: 12);
            }
        }
        finally
        {
            _isTransitioningView = false;
        }
    }

    private List<TaskRow> ApplySort(List<TaskRow> rows)
    {
        var idx = SortByBox?.SelectedIndex ?? 0;
        IEnumerable<TaskRow> ordered = idx switch
        {
            0 => _sortDescending
                ? rows.OrderByDescending(r => r.Raw.CreatedAt)
                : rows.OrderBy(r => r.Raw.CreatedAt),
            1 => _sortDescending
                ? rows.OrderBy(r => r.Raw.Deadline.HasValue ? 0 : 1)
                      .ThenByDescending(r => r.Raw.Deadline ?? DateTime.MinValue)
                : rows.OrderBy(r => r.Raw.Deadline.HasValue ? 0 : 1)
                      .ThenBy(r => r.Raw.Deadline ?? DateTime.MaxValue),
            2 => _sortDescending
                ? rows.OrderByDescending(r => r.Raw.Priority).ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                : rows.OrderBy(r => r.Raw.Priority).ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase),
            3 => _sortDescending
                ? rows.OrderByDescending(r => r.Title, StringComparer.OrdinalIgnoreCase)
                : rows.OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase),
            4 => _sortDescending
                ? rows.OrderByDescending(r => r.CategoryName, StringComparer.OrdinalIgnoreCase)
                : rows.OrderBy(r => r.CategoryName, StringComparer.OrdinalIgnoreCase),
            5 => _sortDescending
                ? rows.OrderByDescending(r => r.StatusLabel, StringComparer.OrdinalIgnoreCase)
                : rows.OrderBy(r => r.StatusLabel, StringComparer.OrdinalIgnoreCase),
            _ => rows
        };
        return ordered.ToList();
    }

    private async void SortDir_Click(object sender, RoutedEventArgs e)
    {
        _sortDescending = !_sortDescending;
        UpdateSortDirButton();
        await ApplyServerFilterAsync(animateTransition: true);
    }

    private static readonly SolidColorBrush CriticalPriorityBrush = CreateFrozenBrush(0xEF, 0x44, 0x44);
    private static readonly SolidColorBrush HighPriorityBrush = CreateFrozenBrush(0xF5, 0x9E, 0x0B);

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static TaskRow ToRow(TaskItem t, TaskInstance? inst)
    {
        var today = DateTime.Today;
        var due = t.Deadline?.Date ?? t.StartDate?.Date;
        string deadlineLabel = due?.ToString("d MMM yyyy") ?? "—";
        if (due == today) deadlineLabel = "Today";
        else if (due == today.AddDays(1)) deadlineLabel = "Tomorrow";
        else if (due == today.AddDays(-1)) deadlineLabel = "Yesterday";

        string deadlineCardLabel;
        if (t.Deadline.HasValue)
        {
            var d = t.Deadline.Value;
            var dayStr = d.Date == today ? "Today"
                : d.Date == today.AddDays(1) ? "Tomorrow"
                : d.Date == today.AddDays(-1) ? "Yesterday"
                : d.ToString("d MMM yyyy");
            deadlineCardLabel = $"{dayStr} · {d:HH:mm}";
        }
        else if (t.StartDate.HasValue)
        {
            deadlineCardLabel = $"Starts {t.StartDate.Value:d MMM}";
        }
        else
        {
            deadlineCardLabel = "No deadline";
        }

        var est = t.EstimatedMinutes;
        var act = inst?.ActualMinutes;
        var timeCardLabel = (est, act) switch
        {
            (> 0, > 0) => $"{act}/{est}m",
            (> 0, _) => $"{est}m est.",
            (_, > 0) => $"{act}m logged",
            _ => "—"
        };

        var hasNotes = !string.IsNullOrWhiteSpace(t.Notes);
        var overdue = due.HasValue && due.Value < today && !t.IsArchived;
        var dueToday = due == today && !t.IsArchived;
        var subTotal = t.Subtasks?.Count ?? 0;
        var subDone = t.Subtasks?.Count(s => s.IsCompleted) ?? 0;
        var overdueDays = overdue && due.HasValue ? (today - due.Value).Days : 0;
        var agingLabel = Models.TaskRowVm.FormatAging(t.IsArchived, t.DeferredCount, overdueDays);
        string status = t.IsArchived ? "Archived"
            : overdue ? "Overdue"
            : dueToday ? "Due today"
            : "Active";

        return new TaskRow
        {
            Id = t.Id,
            FocusInstanceId = inst?.Id ?? Guid.Empty,
            Title = t.Title,
            NotesPreview = hasNotes ? t.Notes!.Trim() : "No notes",
            HasNotes = hasNotes,
            TypeLabel = t.Type switch
            {
                TaskType.OneTime => "One-time",
                TaskType.Daily => "Daily",
                TaskType.CustomRecurring => "Custom",
                _ => t.Type.ToString()
            },
            CategoryName = t.Category?.Name ?? "General",
            PriorityLabel = t.Priority.ToString(),
            PriorityBadgeVisibility = t.Priority is Priority.High or Priority.Critical
                ? Visibility.Visible : Visibility.Collapsed,
            PriorityBrush = t.Priority switch
            {
                Priority.Critical => CriticalPriorityBrush,
                Priority.High => HighPriorityBrush,
                _ => Brushes.Transparent
            },
            DeadlineLabel = deadlineLabel,
            DeadlineCardLabel = deadlineCardLabel,
            TimeCardLabel = timeCardLabel,
            StatusLabel = status,
            SubtaskLabel = subTotal > 0 ? $"☑ {subDone}/{subTotal}" : "",
            SubtaskVisibility = subTotal > 0 ? Visibility.Visible : Visibility.Collapsed,
            AgingLabel = agingLabel,
            AgingVisibility = string.IsNullOrEmpty(agingLabel) ? Visibility.Collapsed : Visibility.Visible,
            IsOverdue = overdue,
            IsDueToday = dueToday,
            CanClose = !t.IsArchived && (overdue || dueToday || (due.HasValue && due.Value <= today)),
            CanReopen = false,
            FocusButtonVisibility = !t.IsArchived ? Visibility.Visible : Visibility.Collapsed,
            ArchiveVisibility = t.IsArchived ? Visibility.Collapsed : Visibility.Visible,
            RestoreVisibility = t.IsArchived ? Visibility.Visible : Visibility.Collapsed,
            Raw = t
        };
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_restoringFilters) return;
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || _restoringFilters) return;
        await ApplyServerFilterAsync(animateTransition: true);
    }

    private async void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        _restoringFilters = true;
        SearchBox.Text = "";
        FilterTag.Text = "";
        FilterPriority.SelectedIndex = 0;
        FilterType.SelectedIndex = 0;
        ShowArchived.IsChecked = false;
        FilterOverdue.IsChecked = false;
        if (FilterCategory.Items.Count > 0)
            FilterCategory.SelectedIndex = 0;
        if (SortByBox != null)
            SortByBox.SelectedIndex = 0;
        _sortDescending = true;
        UpdateSortDirButton();
        _restoringFilters = false;
        await ApplyServerFilterAsync(animateTransition: true);
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        new AddTaskWindow { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Templates_Click(object sender, RoutedEventArgs e)
    {
        new TemplatePickerWindow { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void FocusTask_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { Tag: Guid id }) return;
        var row = _currentRows.FirstOrDefault(r => r.Id == id);
        if (row == null) return;

        var instId = row.FocusInstanceId;
        if (instId == Guid.Empty)
        {
            var full = await _taskService.GetTaskByIdAsync(id);
            instId = full?.Instances?.OrderByDescending(i => i.ScheduledDate).FirstOrDefault()?.Id ?? Guid.Empty;
        }
        App.Services.GetService<FocusTimerService>()?.Start(row.Id, instId, row.Title, row.Raw.EstimatedMinutes);
    }

    private void MoreDef_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Guid id } btn) return;
        var row = (TaskList.ItemsSource as IEnumerable<TaskRow>)?.FirstOrDefault(r => r.Id == id);
        var menu = new ContextMenu();
        try
        {
            if (System.Windows.Application.Current?.Resources["Theme.SurfaceElevated"] is Brush bg)
                menu.Background = bg;
            if (System.Windows.Application.Current?.Resources["Theme.TextPrimary"] is Brush fg)
                menu.Foreground = fg;
            if (System.Windows.Application.Current?.Resources["Theme.Border"] is Brush bd)
                menu.BorderBrush = bd;
            menu.BorderThickness = new Thickness(1);
        }
        catch { }
        void Add(string h, RoutedEventHandler hnd)
        {
            var mi = new MenuItem { Header = h, Tag = id };
            mi.Click += hnd;
            menu.Items.Add(mi);
        }
        Add("Edit", Edit_Click);
        if (row is { CanClose: true })
            Add("Close", Close_Click);
        if (row is { CanReopen: true })
            Add("Reopen", Reopen_Click);
        menu.Items.Add(new Separator());
        var archived = ShowArchived.IsChecked == true;
        if (!archived)
            Add("Archive", Archive_Click);
        else
            Add("Restore", Restore_Click);
        Add("Delete", Delete_Click);
        menu.PlacementTarget = btn;
        menu.IsOpen = true;
    }

    private async void Close_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;
        await _taskService.CloseTaskAsync(id);
        AppEvents.RaiseDataChanged();
    }

    private async void Reopen_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;
        await _taskService.ReopenTaskAsDueTodayAsync(id);
        AppEvents.RaiseDataChanged();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            var task = await _taskService.GetTaskByIdAsync(id);
            if (task == null) return;
            new AddTaskWindow(task) { Owner = Window.GetWindow(this) }.ShowDialog();
        }
    }

    private async void Archive_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            if (!ConfirmDialog.Ask(
                    Window.GetWindow(this),
                    "Archive task",
                    "Archive this task?",
                    "Historical completions are kept. You can restore it anytime.",
                    confirmLabel: "Archive"))
                return;
            await _taskService.ArchiveTaskAsync(id);
            AppEvents.RaiseDataChanged();
            App.Services.GetService<IToastService>()?.ShowWithUndo("Task archived", async () =>
            {
                await _taskService.RestoreTaskAsync(id);
                AppEvents.RaiseDataChanged();
            });
        }
    }

    private async void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id })
        {
            await _taskService.RestoreTaskAsync(id);
            AppEvents.RaiseDataChanged();
            App.Services.GetService<IToastService>()?.Success("Task restored.");
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Guid id }) return;

        var task = await _taskService.GetTaskByIdAsync(id);
        if (task == null) return;

        var isRecurring = task.Type is TaskType.Daily or TaskType.CustomRecurring;
        if (isRecurring)
        {
            var dlg = new RecurrenceScopeDialog(
                "This is a recurring task. What should be deleted?",
                isDelete: true) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() != true) return;

            var scope = dlg.SelectedScope;
            if (scope == RecurrenceEditScope.ThisOccurrenceOnly)
                scope = RecurrenceEditScope.EntireSeries;

            var hard = scope == RecurrenceEditScope.EntireSeries &&
                       ConfirmDialog.Ask(
                           Window.GetWindow(this),
                           "Delete series permanently",
                           $"Permanently delete \"{task.Title}\" and all its history?",
                           "Cancel to archive the series instead.",
                           confirmLabel: "Delete permanently",
                           isDestructive: true,
                           requiredPhrase: "DELETE");

            await _taskService.DeleteRecurringAsync(id, null, scope, hardDelete: hard);
            AppEvents.RaiseDataChanged();
        }
        else
        {
            if (!ConfirmDialog.Ask(
                    Window.GetWindow(this),
                    "Delete task",
                    $"Permanently delete \"{task.Title}\"?",
                    "This cannot be undone.",
                    confirmLabel: "Delete",
                    isDestructive: true))
                return;
            await _taskService.DeleteTaskAsync(id);
            AppEvents.RaiseDataChanged();
        }
    }

    private void Row_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject dep && FindParent<Button>(dep) != null)
            return;
        if (sender is FrameworkElement { Tag: Guid id })
        {
            (System.Windows.Application.Current?.MainWindow as MainWindow)?.OpenInspector(id, Guid.Empty);
        }
    }

    private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parentObject = child is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(child)
            : LogicalTreeHelper.GetParent(child);
        if (parentObject == null) return null;
        if (parentObject is T parent) return parent;
        return FindParent<T>(parentObject);
    }

    private int GetCardColumns()
    {
        // Each card is Width="276" + right Margin="12" = 288px
        var width = TaskList.ActualWidth > 0 ? TaskList.ActualWidth : TasksScroll.ActualWidth;
        return Math.Max(1, (int)Math.Floor(Math.Max(288.0, width) / 288.0));
    }

    private void SelectRowIndex(int nextIndex)
    {
        if (_currentRows.Count == 0) return;
        if (_selectedIndex >= 0 && _selectedIndex < _currentRows.Count)
            _currentRows[_selectedIndex].IsSelected = false;
        _selectedIndex = Math.Clamp(nextIndex, 0, _currentRows.Count - 1);
        _currentRows[_selectedIndex].IsSelected = true;
        if (TaskList.ItemContainerGenerator.ContainerFromIndex(_selectedIndex) is FrameworkElement container)
            container.BringIntoView();
    }

    public bool HandleKeyDown(Key key)
    {
        if (_currentRows.Count == 0) return false;

        if (key == Key.Right)
        {
            // Guardrail: Left/Right disabled in List view
            if (!_cardView) return false;
            SelectRowIndex(_selectedIndex < 0 ? 0 : _selectedIndex + 1);
            return true;
        }
        else if (key == Key.Left)
        {
            // Guardrail: Left/Right disabled in List view
            if (!_cardView) return false;
            SelectRowIndex(_selectedIndex < 0 ? 0 : _selectedIndex - 1);
            return true;
        }
        else if (key == Key.Down)
        {
            var step = _cardView ? GetCardColumns() : 1;
            SelectRowIndex(_selectedIndex < 0 ? 0 : _selectedIndex + step);
            return true;
        }
        else if (key == Key.Up)
        {
            var step = _cardView ? GetCardColumns() : 1;
            SelectRowIndex(_selectedIndex < 0 ? 0 : _selectedIndex - step);
            return true;
        }
        else if (key == Key.Space)
        {
            if (_selectedIndex >= 0 && _selectedIndex < _currentRows.Count)
            {
                var row = _currentRows[_selectedIndex];
                _ = ToggleTaskCompletionAsync(row.Id);
                return true;
            }
        }
        else if (key == Key.E)
        {
            if (_selectedIndex >= 0 && _selectedIndex < _currentRows.Count)
            {
                var row = _currentRows[_selectedIndex];
                _ = EditTaskAsync(row.Id);
                return true;
            }
        }
        else if (key == Key.Enter)
        {
            if (_selectedIndex >= 0 && _selectedIndex < _currentRows.Count)
            {
                var row = _currentRows[_selectedIndex];
                (System.Windows.Application.Current?.MainWindow as MainWindow)?.OpenInspector(row.Id, Guid.Empty);
                return true;
            }
        }

        return false;
    }

    private async Task ToggleTaskCompletionAsync(Guid id)
    {
        var row = _currentRows.FirstOrDefault(r => r.Id == id);
        if (row == null) return;
        if (row.CanClose)
            await _taskService.CloseTaskAsync(id);
        else if (row.CanReopen)
            await _taskService.ReopenTaskAsDueTodayAsync(id);
        AppEvents.RaiseDataChanged();
    }

    private async Task EditTaskAsync(Guid id)
    {
        var task = await _taskService.GetTaskByIdAsync(id);
        if (task == null) return;
        new AddTaskWindow(task) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
}

public partial class TaskRow : ObservableObject
{
    public Guid Id { get; set; }
    public Guid FocusInstanceId { get; set; }
    public string Title { get; set; } = "";
    public string NotesPreview { get; set; } = "";
    public bool HasNotes { get; set; }
    public string TypeLabel { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public string PriorityLabel { get; set; } = "";
    public Visibility PriorityBadgeVisibility { get; set; } = Visibility.Collapsed;
    public Brush PriorityBrush { get; set; } = Brushes.Transparent;
    public string DeadlineLabel { get; set; } = "";
    public string DeadlineCardLabel { get; set; } = "";
    public string TimeCardLabel { get; set; } = "";
    public string StatusLabel { get; set; } = "";
    public string SubtaskLabel { get; set; } = "";
    public Visibility SubtaskVisibility { get; set; } = Visibility.Collapsed;
    public string AgingLabel { get; set; } = "";
    public Visibility AgingVisibility { get; set; } = Visibility.Collapsed;
    public bool IsCompleted { get; set; }
    public bool IsOverdue { get; set; }
    public bool IsDueToday { get; set; }
    public bool CanClose { get; set; }
    public bool CanReopen { get; set; }
    public Visibility FocusButtonVisibility { get; set; } = Visibility.Visible;
    public Visibility ArchiveVisibility { get; set; }
    public Visibility RestoreVisibility { get; set; }
    public TaskItem Raw { get; set; } = null!;

    [ObservableProperty]
    private bool _isSelected;
}
