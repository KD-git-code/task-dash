using System.Windows;
using System.Windows.Controls;
using TaskDash.UI.ViewModels;

namespace TaskDash.UI.Views;

public partial class TodayView : UserControl
{
    private readonly TodayViewModel _vm;

    public TodayView()
    {
        InitializeComponent();
        _vm = new TodayViewModel();
        DataContext = _vm;
        Loaded += async (_, _) => await SyncUiAsync();
        Unloaded += (_, _) => _vm.Detach();
        AppEvents.DataChanged += OnDataChanged;
    }

    private async void OnDataChanged()
    {
        if (!IsLoaded) return;
        await SyncUiAsync();
    }

    private async Task SyncUiAsync()
    {
        await _vm.RefreshAsync();

        DateHeader.Text = _vm.DateHeader;
        ProgressText.Text = _vm.ProgressText;
        ProgressBar.Value = _vm.ProgressPercent;
        OverdueList.ItemsSource = _vm.OverdueTasks;
        OverdueCard.Visibility = _vm.OverdueVisibility;
        TodayList.ItemsSource = _vm.TodayTasks;
        UpcomingList.ItemsSource = _vm.UpcomingTasks;
        EmptyUpcoming.Visibility = _vm.EmptyUpcomingVisibility;
        EmptyToday.Visibility = _vm.TodayTasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Task_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: TodayTaskItemVm item })
        {
            item.IsCompleted = true;
            await _vm.ToggleCompleteCommand.ExecuteAsync(item);
        }
    }

    private async void Task_Unchecked(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: TodayTaskItemVm item })
        {
            item.IsCompleted = false;
            await _vm.ToggleCompleteCommand.ExecuteAsync(item);
        }
    }

    private async void AddTask_Click(object sender, RoutedEventArgs e)
    {
        await _vm.AddTaskCommand.ExecuteAsync(null);
        await SyncUiAsync();
    }
}
