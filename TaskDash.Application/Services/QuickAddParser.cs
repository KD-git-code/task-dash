using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Services;

public sealed class QuickAddResult
{
    public string Title { get; set; } = string.Empty;
    public DateTime? Deadline { get; set; }
    public Priority Priority { get; set; } = Priority.Normal;
    public List<string> HashTokens { get; set; } = new();
    public int? EstimatedMinutes { get; set; }
}

public static class QuickAddParser
{
    public static QuickAddResult Parse(string input, DateTime? referenceDate = null)
    {
        var result = new QuickAddResult();
        if (string.IsNullOrWhiteSpace(input))
        {
            return result;
        }

        var refDate = referenceDate ?? DateTime.Today;
        var tokens = input.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var remainingTokens = new List<string>();

        bool hasDate = false;
        bool hasTime = false;
        DateTime parsedDate = refDate.Date;
        TimeSpan parsedTime = TimeSpan.FromHours(21); // Default time 21:00 if date without time

        foreach (var rawToken in tokens)
        {
            var token = rawToken.Trim();
            if (string.IsNullOrEmpty(token)) continue;

            // 1. Hashtags: #word
            if (token.StartsWith("#") && token.Length > 1)
            {
                var tag = token.Substring(1).ToLowerInvariant();
                result.HashTokens.Add(tag);
                continue;
            }

            // 2. Priority: !low, !normal, !high, !critical, !crit
            if (token.StartsWith("!"))
            {
                var prioStr = token.Substring(1).ToLowerInvariant();
                if (prioStr == "low")
                {
                    result.Priority = Priority.Low;
                    continue;
                }
                else if (prioStr == "normal")
                {
                    result.Priority = Priority.Normal;
                    continue;
                }
                else if (prioStr == "high")
                {
                    result.Priority = Priority.High;
                    continue;
                }
                else if (prioStr == "critical" || prioStr == "crit")
                {
                    result.Priority = Priority.Critical;
                    continue;
                }
            }

            // 3. Estimated minutes/hours: ~30m, ~1h, ~1.5h, ~90m
            if (token.StartsWith("~") && token.Length > 1)
            {
                var estStr = token.Substring(1).ToLowerInvariant();
                if (estStr.EndsWith("m") && int.TryParse(estStr.Substring(0, estStr.Length - 1), out var mins))
                {
                    result.EstimatedMinutes = mins;
                    continue;
                }
                else if (estStr.EndsWith("h") && double.TryParse(estStr.Substring(0, estStr.Length - 1), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var hours))
                {
                    result.EstimatedMinutes = (int)Math.Round(hours * 60);
                    continue;
                }
            }

            // 4. Date keywords: today, tomorrow (tmr), mon..sun / monday..sunday
            var lowerToken = token.ToLowerInvariant();
            if (lowerToken == "today")
            {
                parsedDate = refDate.Date;
                hasDate = true;
                continue;
            }
            if (lowerToken == "tomorrow" || lowerToken == "tmr")
            {
                parsedDate = refDate.Date.AddDays(1);
                hasDate = true;
                continue;
            }

            // Weekdays: mon..sun / monday..sunday
            var weekdayMap = new Dictionary<string, DayOfWeek>
            {
                {"mon", DayOfWeek.Monday}, {"monday", DayOfWeek.Monday},
                {"tue", DayOfWeek.Tuesday}, {"tuesday", DayOfWeek.Tuesday},
                {"wed", DayOfWeek.Wednesday}, {"wednesday", DayOfWeek.Wednesday},
                {"thu", DayOfWeek.Thursday}, {"thursday", DayOfWeek.Thursday},
                {"fri", DayOfWeek.Friday}, {"friday", DayOfWeek.Friday},
                {"sat", DayOfWeek.Saturday}, {"saturday", DayOfWeek.Saturday},
                {"sun", DayOfWeek.Sunday}, {"sunday", DayOfWeek.Sunday}
            };
            if (weekdayMap.TryGetValue(lowerToken, out var targetDay))
            {
                int daysToAdd = ((int)targetDay - (int)refDate.DayOfWeek + 7) % 7;
                if (daysToAdd == 0) daysToAdd = 7; // Next occurrence
                parsedDate = refDate.Date.AddDays(daysToAdd);
                hasDate = true;
                continue;
            }

            // 5. Time tokens: 7am, 7:30pm, 14:00, 9:15
            if (TryParseTimeToken(token, out var timeVal))
            {
                parsedTime = timeVal;
                hasTime = true;
                continue;
            }

            // Otherwise, keep as part of Title
            remainingTokens.Add(rawToken);
        }

        // Finalize deadline computation
        if (hasDate && hasTime)
        {
            result.Deadline = parsedDate + parsedTime;
        }
        else if (hasDate && !hasTime)
        {
            result.Deadline = parsedDate + TimeSpan.FromHours(21); // Default time 21:00
        }
        else if (!hasDate && hasTime)
        {
            result.Deadline = refDate.Date + parsedTime; // Assume today
        }
        else
        {
            result.Deadline = null;
        }

        result.Title = string.Join(" ", remainingTokens);
        return result;
    }

    private static bool TryParseTimeToken(string token, out TimeSpan time)
    {
        time = default;
        if (string.IsNullOrEmpty(token)) return false;
        var t = token.ToLowerInvariant();

        // 1. am/pm format e.g. 7am, 7:30pm, 12:15am
        bool isAm = t.EndsWith("am");
        bool isPm = t.EndsWith("pm");
        if (isAm || isPm)
        {
            var numPart = t.Substring(0, t.Length - 2);
            int hour = 0;
            int minute = 0;
            if (numPart.Contains(":"))
            {
                var parts = numPart.Split(':');
                if (parts.Length == 2 && int.TryParse(parts[0], out hour) && int.TryParse(parts[1], out minute))
                {
                    // valid
                }
                else return false;
            }
            else
            {
                if (int.TryParse(numPart, out hour)) { }
                else return false;
            }

            if (isAm && hour == 12) hour = 0;
            if (isPm && hour < 12) hour += 12;

            if (hour >= 0 && hour < 24 && minute >= 0 && minute < 60)
            {
                time = new TimeSpan(hour, minute, 0);
                return true;
            }
        }

        // 2. 24-hour format e.g. 14:00, 9:15, 0915
        if (t.Contains(":"))
        {
            var parts = t.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out var hour) && int.TryParse(parts[1], out var minute))
            {
                if (hour >= 0 && hour < 24 && minute >= 0 && minute < 60)
                {
                    time = new TimeSpan(hour, minute, 0);
                    return true;
                }
            }
        }

        return false;
    }
}
