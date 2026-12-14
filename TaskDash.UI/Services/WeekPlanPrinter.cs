using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TaskDash.Domain.Entities;

namespace TaskDash.UI.Services;

/// <summary>
/// Builds a clean, ink-friendly WPF FlowDocument for the current week plan
/// and prints via Windows PrintDialog (supports Microsoft Print to PDF natively).
/// </summary>
public static class WeekPlanPrinter
{
    public static void PrintWeek(
        DateTime weekStart,
        IReadOnlyList<TaskInstance> weekInstances,
        IReadOnlyList<TaskItem> unscheduled)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;

        var doc = new FlowDocument
        {
            PagePadding = new Thickness(48),
            ColumnWidth = double.PositiveInfinity,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            Foreground = Brushes.Black,
            Background = Brushes.White
        };

        var weekEnd = weekStart.AddDays(6);
        doc.Blocks.Add(new Paragraph(new Run($"TaskDash — Week Plan ({weekStart:d MMM} – {weekEnd:d MMM yyyy})"))
        {
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 4)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Printed {DateTime.Now:dddd, d MMMM yyyy · HH:mm}"))
        {
            FontSize = 10,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 0, 0, 16)
        });

        for (int i = 0; i < 7; i++)
        {
            var day = weekStart.AddDays(i);
            var dayItems = weekInstances.Where(x => x.ScheduledDate.Date == day).ToList();

            doc.Blocks.Add(new Paragraph(new Run(day.ToString("dddd, d MMMM")))
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 4),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 2)
            });

            if (dayItems.Count == 0)
            {
                doc.Blocks.Add(new Paragraph(new Run("No tasks scheduled"))
                {
                    Foreground = Brushes.Gray,
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(12, 2, 0, 4)
                });
                continue;
            }

            foreach (var inst in dayItems)
            {
                var done = inst.Status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
                var check = done ? "[x]" : "[ ]";
                var cat = inst.Task.Category?.Name;
                var meta = string.Join(" · ", new[]
                {
                    string.IsNullOrWhiteSpace(cat) ? null : cat,
                    inst.Task.Priority != Priority.Normal ? inst.Task.Priority.ToString() : null,
                    inst.Task.EstimatedMinutes is > 0 ? $"{inst.Task.EstimatedMinutes}m" : null
                }.Where(s => s != null));

                var p = new Paragraph { Margin = new Thickness(12, 2, 0, 2) };
                p.Inlines.Add(new Run($"{check}  {inst.Task.Title}")
                {
                    FontWeight = done ? FontWeights.Normal : FontWeights.Medium
                });
                if (!string.IsNullOrEmpty(meta))
                    p.Inlines.Add(new Run($"   ({meta})") { Foreground = Brushes.DimGray, FontSize = 10 });
                doc.Blocks.Add(p);
            }
        }

        if (unscheduled.Count > 0)
        {
            doc.Blocks.Add(new Paragraph(new Run($"Unscheduled ({unscheduled.Count})"))
            {
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 14, 0, 4),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 2)
            });

            foreach (var t in unscheduled)
            {
                doc.Blocks.Add(new Paragraph(new Run($"[ ]  {t.Title}"))
                {
                    Margin = new Thickness(12, 2, 0, 2)
                });
            }
        }

        var paginator = ((IDocumentPaginatorSource)doc).DocumentPaginator;
        dlg.PrintDocument(paginator, $"TaskDash Week Plan {weekStart:yyyy-MM-dd}");
    }
}
