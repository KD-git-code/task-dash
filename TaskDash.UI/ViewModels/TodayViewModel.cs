using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;
using TaskDash.Domain.Entities;
using TaskDash.UI.Windows;

namespace TaskDash.UI.ViewModels;

public partial class TodayViewModel : ViewModelBase
{
    private readonly ITaskService _taskService;

    [ObservableProperty] private string _dateHeader = "";
    [ObservableProperty] private string _progressText = "0 / 0";
    [ObservableProperty] private double _progressPercent;
    [ObservableProperty] private Visibility _overdueVisibility = Visibility.Collapsed;
    [ObservableProperty] private Visibility _emptyUpcomingVisibility = Visibility.Collapsed;

    public ObservableCollection<TodayTaskItemVm> TodayTasks { get; } = new();
    public ObservableCollection<TodayTaskItemVm> OverdueTasks { get; } = new();
    public ObservableCollection<TodayTaskItemVm> UpcomingTasks { get; } = new();

    public TodayViewModel()
    {
        _taskService = App.Services.GetRequiredService<ITaskService>();
        AppEvents.DataChanged += OnDataChanged;
        _ = RefreshAsync();
    }

    public void Detach() => AppEvents.DataChanged -= OnDataChanged;

    private async void OnDataChanged() => await RefreshAsync();

    public async Task RefreshAsync()
    {
        await _taskService.EnsureInstancesAroundTodayAsync();

        DateHeader = DateTime.Today.ToString("dddd, d MMMM yyyy");

        var today = (await _taskService.GetInstancesForDateAsync(DateTime.Today)).ToList();
        var completed = today.Count(i =>
            i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate);
        ProgressText = $"{completed} / {today.Count} completed";
        ProgressPercent = today.Count == 0 ? 0 : completed * 100.0 / today.Count;

        TodayTasks.Clear();
        foreach (var i in today)
            TodayTasks.Add(ToVm(i));

        var overdue = (await _taskService.GetOverdueInstancesAsync()).ToList();
        OverdueTasks.Clear();
        foreach (var i in overdue)
        {
            var vm = ToVm(i);
            vm.DateLabel = i.ScheduledDate.ToString("ddd d MMM");
            OverdueTasks.Add(vm);
        }
        OverdueVisibility = OverdueTasks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var upcoming = (await _taskService.GetUpcomingInstancesAsync(7)).ToList();
        UpcomingTasks.Clear();
        foreach (var i in upcoming)
        {
            UpcomingTasks.Add(new TodayTaskItemVm
            {
                InstanceId = i.Id,
                Title = i.Task.Title,
                DateLabel = i.ScheduledDate.Date == DateTime.Today.AddDays(1)
                    ? "Tomorrow"
                    : i.ScheduledDate.ToString("ddd d MMM"),
                CategoryName = i.Task.Category?.Name
            });
        }
        EmptyUpcomingVisibility = UpcomingTasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static TodayTaskItemVm ToVm(TaskInstance i)
    {
        var done = i.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        return new TodayTaskItemVm
        {
            InstanceId = i.Id,
            Title = i.Task.Title,
            IsCompleted = done,
            CategoryName = i.Task.Category?.Name,
            Strike = done ? TextDecorations.Strikethrough : null,
            EstimatedMinutes = i.Task.EstimatedMinutes,
            ActualMinutes = i.ActualMinutes
        };
    }

    [RelayCommand]
    private async Task ToggleCompleteAsync(TodayTaskItemVm? item)
    {
        if (item == null) return;
        if (item.IsCompleted)
            await _taskService.CompleteInstanceAsync(item.InstanceId);
        else
            await _taskService.UncompleteInstanceAsync(item.InstanceId);
        AppEvents.RaiseDataChanged();
    }

    [RelayCommand]
    private async Task AddTaskAsync()
    {
        var win = new AddTaskWindow
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };
        if (win.ShowDialog() == true)
            AppEvents.RaiseDataChanged();
        await Task.CompletedTask;
    }
}

public partial class TodayTaskItemVm : ObservableObject
{
    public Guid InstanceId { get; set; }
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private bool _isCompleted;
    public string? CategoryName { get; set; }
    public string? DateLabel { get; set; }
    public TextDecorationCollection? Strike { get; set; }
    public int? EstimatedMinutes { get; set; }
    public int? ActualMinutes { get; set; }
}
