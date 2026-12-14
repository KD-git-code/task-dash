using TaskDash.Application.Common;
using TaskDash.Application.Models;
using TaskDash.Domain.Entities;

namespace TaskDash.Application.Services;

/// <summary>
/// Backend validation for task writes. UI may mirror a subset for instant feedback;
/// this is the authoritative check before persistence.
/// </summary>
public static class TaskWriteValidator
{
    public static Result Validate(TaskWriteRequest request)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.Title))
            errors.Add("Title is required.");
        else if (request.Title.Trim().Length > 500)
            errors.Add("Title must be at most 500 characters.");

        if (request.EstimatedMinutes is < 0 or > 24 * 60 * 14)
            errors.Add("Estimated minutes is out of range.");

        if (request.Type == TaskType.CustomRecurring)
        {
            if (request.RecurrenceType is null)
                errors.Add("Recurrence type is required for custom recurring tasks.");
            if (request.RecurrenceInterval < 1)
                errors.Add("Recurrence interval must be at least 1.");
            if (request.RecurrenceType == RecurrenceType.Weekly
                && string.IsNullOrWhiteSpace(request.DaysOfWeek))
                errors.Add("Select at least one weekday for weekly recurrence.");
            if (request.RecurrenceType == RecurrenceType.Monthly
                && request.MonthlyMode == MonthlyRecurrenceMode.DayOfMonth
                && request.DayOfMonth is < 1 or > 31)
                errors.Add("Day of month must be between 1 and 31.");
        }

        if (request.Deadline.HasValue && request.StartDate.HasValue
            && request.Deadline.Value.Date < request.StartDate.Value.Date
            && request.Type == TaskType.OneTime)
        {
            errors.Add("Deadline cannot be before the start date.");
        }

        if (request.ReminderEnabled && request.ReminderOffsetMinutes < 0)
            errors.Add("Reminder offset cannot be negative.");

        if (request.DependsOnTaskId is Guid dep && request.Id is Guid id && dep == id)
            errors.Add("A task cannot depend on itself.");

        return errors.Count == 0 ? Result.Ok() : Result.Fail(errors);
    }

    /// <summary>
    /// Map a valid request onto a new or existing <see cref="TaskItem"/> (does not touch tags/deps/reminders tables).
    /// </summary>
    public static void ApplyToEntity(TaskWriteRequest request, TaskItem task)
    {
        task.Title = request.Title.Trim();
        task.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        task.Type = request.Type;
        task.Priority = request.Priority;
        task.CategoryId = request.CategoryId;
        task.StartDate = request.StartDate?.Date;
        task.Deadline = request.Deadline;
        task.EstimatedMinutes = request.EstimatedMinutes;

        if (request.Type is TaskType.Daily or TaskType.CustomRecurring)
        {
            task.Recurrence ??= new RecurrenceRule { Id = Guid.NewGuid(), TaskId = task.Id };
            task.Recurrence.TaskId = task.Id;
            if (request.Type == TaskType.Daily)
            {
                task.Recurrence.Type = Domain.Entities.RecurrenceType.Daily;
                task.Recurrence.Interval = Math.Max(1, request.RecurrenceInterval);
            }
            else if (request.RecurrenceType is { } rt)
            {
                task.Recurrence.Type = rt;
                task.Recurrence.Interval = Math.Max(1, request.RecurrenceInterval);
                task.Recurrence.DaysOfWeek = request.DaysOfWeek;
                task.Recurrence.DayOfMonth = request.DayOfMonth;
                task.Recurrence.MonthlyMode = request.MonthlyMode;
                task.Recurrence.Weekday = request.Weekday;
                task.Recurrence.EndDate = request.RecurrenceEndDate;
                task.Recurrence.MaxOccurrences = request.MaxOccurrences;
            }
        }
        else
        {
            task.Recurrence = null;
        }

        task.Reminders ??= new List<Reminder>();
        task.Reminders.Clear();
        if (request.ReminderEnabled)
        {
            task.Reminders.Add(new Reminder
            {
                TaskId = task.Id,
                OffsetBeforeDeadline = TimeSpan.FromMinutes(Math.Max(0, request.ReminderOffsetMinutes)),
                IsEnabled = true
            });
        }
    }
}
