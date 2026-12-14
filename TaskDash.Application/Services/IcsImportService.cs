using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using TaskDash.Application.Interfaces;
using TaskDash.Application.Models;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Services;

public sealed class IcsImportService : IIcsImportService
{
    private const long MaxFileSize = 10 * 1024 * 1024; // 10 MB
    private readonly ITaskService _tasks;

    public IcsImportService(ITaskService tasks)
    {
        _tasks = tasks ?? throw new ArgumentNullException(nameof(tasks));
    }

    public async Task<IcsPreviewResult> PreviewAsync(string filePath)
    {
        var result = new IcsPreviewResult();
        ValidateFile(filePath, result.Warnings);

        if (result.Warnings.Count > 0 && result.Warnings.Exists(w => w.Contains("not found") || w.Contains("exceeds")))
        {
            return result;
        }

        var events = await ParseIcsFileAsync(filePath, result.Warnings);
        result.EventCount = events.Count;

        foreach (var ev in events)
        {
            if (result.SampleTitles.Count < 5 && !string.IsNullOrWhiteSpace(ev.Title))
            {
                result.SampleTitles.Add(ev.Title);
            }
        }

        return result;
    }

    public async Task<IcsImportResult> ImportAsync(string filePath, Guid? categoryId = null)
    {
        var warnings = new List<string>();
        ValidateFile(filePath, warnings);
        if (warnings.Count > 0)
        {
            return new IcsImportResult { ImportedCount = 0, SkippedCount = 0, Message = $"Import failed validation: {string.Join("; ", warnings)}" };
        }

        var events = await ParseIcsFileAsync(filePath, warnings);
        int imported = 0;
        int skipped = 0;

        foreach (var ev in events)
        {
            if (string.IsNullOrWhiteSpace(ev.Title))
            {
                skipped++;
                continue;
            }

            var request = new TaskWriteRequest
            {
                Title = ev.Title,
                Notes = ev.Notes,
                CategoryId = categoryId,
                Deadline = ev.Deadline,
                Type = ev.TaskType,
                RecurrenceType = ev.RecurrenceType,
                RecurrenceInterval = ev.RecurrenceInterval
            };

            var createResult = await _tasks.CreateFromWriteAsync(request);
            if (createResult.Succeeded)
            {
                imported++;
            }
            else
            {
                skipped++;
            }
        }

        return new IcsImportResult
        {
            ImportedCount = imported,
            SkippedCount = skipped,
            Message = $"Successfully imported {imported} items, skipped {skipped} items." + (warnings.Count > 0 ? $" Warnings: {string.Join("; ", warnings)}" : "")
        };
    }

    private void ValidateFile(string filePath, List<string> warnings)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            warnings.Add($"File not found: {filePath}");
            return;
        }

        var fi = new FileInfo(filePath);
        if (fi.Length > MaxFileSize)
        {
            warnings.Add($"File exceeds maximum allowed size of 10 MB.");
        }
    }

    private class ParsedEvent
    {
        public string Title { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public DateTime? Deadline { get; set; }
        public TaskType TaskType { get; set; } = TaskType.OneTime;
        public RecurrenceType? RecurrenceType { get; set; }
        public int RecurrenceInterval { get; set; } = 1;
    }

    private async Task<List<ParsedEvent>> ParseIcsFileAsync(string filePath, List<string> warnings)
    {
        var parsedEvents = new List<ParsedEvent>();
        var lines = new List<string>();

        // Read and unfold lines (RFC 5545: lines starting with space or tab are continuations)
        using (var reader = new StreamReader(filePath, Encoding.UTF8))
        {
            string? currentLine = null;
            string? line;
            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (line.StartsWith(" ") || line.StartsWith("\t"))
                {
                    if (currentLine != null)
                    {
                        currentLine += line.Substring(1);
                    }
                    else
                    {
                        currentLine = line.TrimStart();
                    }
                }
                else
                {
                    if (currentLine != null)
                    {
                        lines.Add(currentLine);
                    }
                    currentLine = line;
                }
            }
            if (currentLine != null)
            {
                lines.Add(currentLine);
            }
        }

        bool inBlock = false;
        string? blockType = null;
        string currentSummary = string.Empty;
        string? currentDescription = null;
        string? currentDtStart = null;
        string? currentRrule = null;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("BEGIN:"))
            {
                var type = trimmed.Substring(6).Trim().ToUpperInvariant();
                if (type == "VEVENT" || type == "VTODO")
                {
                    inBlock = true;
                    blockType = type;
                    currentSummary = string.Empty;
                    currentDescription = null;
                    currentDtStart = null;
                    currentRrule = null;
                }
            }
            else if (trimmed.StartsWith("END:"))
            {
                var type = trimmed.Substring(4).Trim().ToUpperInvariant();
                if (inBlock && type == blockType)
                {
                    inBlock = false;
                    if (string.IsNullOrWhiteSpace(currentSummary))
                    {
                        // Skip empty summary
                    }
                    else
                    {
                        var ev = new ParsedEvent
                        {
                            Title = UnescapeIcsText(currentSummary),
                            Notes = currentDescription != null ? UnescapeIcsText(currentDescription) : null
                        };

                        if (!string.IsNullOrEmpty(currentDtStart))
                        {
                            ev.Deadline = ParseIcsDate(currentDtStart, warnings, ev.Title);
                        }

                        if (!string.IsNullOrEmpty(currentRrule))
                        {
                            ParseRrule(currentRrule, ev);
                        }

                        parsedEvents.Add(ev);
                    }
                }
            }
            else if (inBlock)
            {
                int colonIdx = trimmed.IndexOf(':');
                if (colonIdx > 0)
                {
                    string propKey = trimmed.Substring(0, colonIdx);
                    string propVal = trimmed.Substring(colonIdx + 1);

                    // Strip TZID or other parameters from property key e.g. DTSTART;TZID=America/New_York
                    string baseKey = propKey.Split(';')[0].ToUpperInvariant();

                    if (baseKey == "SUMMARY")
                    {
                        currentSummary = propVal;
                    }
                    else if (baseKey == "DESCRIPTION")
                    {
                        currentDescription = propVal;
                    }
                    else if (baseKey == "DTSTART")
                    {
                        currentDtStart = trimmed; // Keep full line to parse parameters if needed
                    }
                    else if (baseKey == "RRULE")
                    {
                        currentRrule = propVal;
                    }
                }
            }
        }

        return parsedEvents;
    }

    private string UnescapeIcsText(string text)
    {
        return text
            .Replace("\\,", ",")
            .Replace("\\;", ";")
            .Replace("\\\\", "\\")
            .Replace("\\n", "\n")
            .Replace("\\N", "\n");
    }

    private DateTime? ParseIcsDate(string dtStartLine, List<string> warnings, string taskTitle)
    {
        // Format examples:
        // DTSTART:20261214T100000Z
        // DTSTART:20261214T100000
        // DTSTART:20261214
        // DTSTART;TZID=America/New_York:20261214T100000

        try
        {
            int colonIdx = dtStartLine.LastIndexOf(':');
            if (colonIdx < 0) return null;
            string val = dtStartLine.Substring(colonIdx + 1).Trim();

            if (val.Length == 8 && int.TryParse(val, out _))
            {
                // yyyyMMdd
                if (DateTime.TryParseExact(val, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var dt))
                {
                    return dt;
                }
            }
            else if (val.EndsWith("Z") && val.Length == 16)
            {
                // yyyyMMddTHHmmssZ (UTC)
                if (DateTime.TryParseExact(val, "yyyyMMdd'T'HHmmss'Z'", null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var dt))
                {
                    return dt.ToLocalTime();
                }
            }
            else if (val.Length >= 15 && val[8] == 'T')
            {
                // yyyyMMddTHHmmss
                string sub = val.Substring(0, 15);
                if (DateTime.TryParseExact(sub, "yyyyMMdd'T'HHmmss", null, System.Globalization.DateTimeStyles.None, out var dt))
                {
                    return dt;
                }
            }

            warnings.Add($"Malformed date '{val}' in task '{taskTitle}'; falling back to no deadline.");
            return null;
        }
        catch
        {
            warnings.Add($"Failed to parse date in task '{taskTitle}'; falling back to no deadline.");
            return null;
        }
    }

    private void ParseRrule(string rrule, ParsedEvent ev)
    {
        // FREQ=DAILY -> TaskType.Daily
        // FREQ=WEEKLY -> CustomRecurring Weekly
        // FREQ=MONTHLY -> CustomRecurring Monthly
        var upper = rrule.ToUpperInvariant();
        if (upper.Contains("FREQ=DAILY"))
        {
            ev.TaskType = TaskType.Daily;
            ev.RecurrenceType = RecurrenceType.Daily;
        }
        else if (upper.Contains("FREQ=WEEKLY"))
        {
            ev.TaskType = TaskType.CustomRecurring;
            ev.RecurrenceType = RecurrenceType.Weekly;
        }
        else if (upper.Contains("FREQ=MONTHLY"))
        {
            ev.TaskType = TaskType.CustomRecurring;
            ev.RecurrenceType = RecurrenceType.Monthly;
        }

        // Interval if present e.g. INTERVAL=2
        foreach (var part in rrule.Split(';'))
        {
            if (part.StartsWith("INTERVAL=", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(part.Substring(9), out var interval) && interval > 0)
                {
                    ev.RecurrenceInterval = interval;
                }
            }
        }
    }
}
