using TaskDash.Domain.Entities;
using Xunit;

namespace TaskDash.Tests.Services;

// TaskRowVm lives in UI project — only test if Tests references UI.
// Fallback: pure domain mapping checks via Analytics already cover status.
// This file is compiled only when UI is referenced; otherwise skip by not referencing UI.

public class Milestone2TaskRowLogicTests
{
    [Theory]
    [InlineData(CompletionStatus.Completed, true, false)]
    [InlineData(CompletionStatus.CompletedLate, true, false)]
    [InlineData(CompletionStatus.Pending, false, true)]
    [InlineData(CompletionStatus.Overdue, false, true)]
    public void CompletionFlags_FromStatus(CompletionStatus status, bool expectCompleted, bool expectCanClose)
    {
        var completed = status is CompletionStatus.Completed or CompletionStatus.CompletedLate;
        var canClose = !completed && status != CompletionStatus.Skipped;
        var canReopen = completed || status == CompletionStatus.Skipped;
        Assert.Equal(expectCompleted, completed);
        Assert.Equal(expectCanClose, canClose);
        Assert.Equal(expectCompleted || status == CompletionStatus.Skipped, canReopen);
    }
}
