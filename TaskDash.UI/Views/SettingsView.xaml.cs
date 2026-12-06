using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using TaskDash.Application.Interfaces;

namespace TaskDash.UI.Views;

public partial class SettingsView : System.Windows.Controls.UserControl
{
    private readonly IExportService _export;

    public SettingsView()
    {
        InitializeComponent();
        _export = App.Services.GetRequiredService<IExportService>();
        DbPathText.Text = _export.GetDatabasePath();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var path = Path.GetDirectoryName(_export.GetDatabasePath());
        if (path != null && Directory.Exists(path))
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ExportStatus.Text = "Exporting JSON…";
            var path = await _export.ExportJsonAsync();
            ExportStatus.Text = $"Saved: {path}";
        }
        catch (Exception ex)
        {
            ExportStatus.Text = "Export failed: " + ex.Message;
        }
    }

    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ExportStatus.Text = "Exporting CSV…";
            var path = await _export.ExportCsvAsync();
            ExportStatus.Text = $"Saved: {path}";
        }
        catch (Exception ex)
        {
            ExportStatus.Text = "Export failed: " + ex.Message;
        }
    }

    private async void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ExportStatus.Text = "Creating backup…";
            var path = await _export.BackupDatabaseAsync();
            ExportStatus.Text = $"Backup saved: {path}";
        }
        catch (Exception ex)
        {
            ExportStatus.Text = "Backup failed: " + ex.Message;
        }
    }
}
