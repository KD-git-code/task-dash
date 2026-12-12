using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class SettingsServiceTests
{
    [Fact]
    public async Task Get_CreatesDefault_WhenMissing()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            // EnsureCreated seeds HasData settings; remove to simulate missing
            ctx.AppSettings.RemoveRange(ctx.AppSettings);
            await ctx.SaveChangesAsync();

            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            Assert.Equal(AppSettings.DefaultId, s.Id);
            Assert.True(s.NotificationsEnabled);
        }
        finally { conn.Dispose();  }
    }

    [Fact]
    public async Task Save_PersistsQuietHours()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.QuietHoursEnabled = true;
            s.QuietHoursStartMinutes = 22 * 60;
            s.QuietHoursEndMinutes = 7 * 60;
            s.NotificationsEnabled = true;
            await svc.SaveAsync(s);

            var reloaded = await svc.GetAsync();
            Assert.True(reloaded.QuietHoursEnabled);
            Assert.Equal(22 * 60, reloaded.QuietHoursStartMinutes);
        }
        finally { conn.Dispose();  }
    }

    [Theory]
    [InlineData(22, 0, true)]   // 22:00 in 22–07 window
    [InlineData(3, 0, true)]    // 03:00 in 22–07 window
    [InlineData(12, 0, false)]  // noon outside
    [InlineData(7, 0, false)]   // exactly end → not quiet
    public async Task QuietHours_SpansMidnight(int hour, int minute, bool suppressed)
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.NotificationsEnabled = true;
            s.QuietHoursEnabled = true;
            s.QuietHoursStartMinutes = 22 * 60;
            s.QuietHoursEndMinutes = 7 * 60;
            await svc.SaveAsync(s);

            var now = DateTime.Today.AddHours(hour).AddMinutes(minute);
            Assert.Equal(suppressed, await svc.AreNotificationsSuppressedAsync(now));
        }
        finally { conn.Dispose();  }
    }

    [Fact]
    public async Task NotificationsDisabled_AlwaysSuppressed()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.NotificationsEnabled = false;
            s.QuietHoursEnabled = false;
            await svc.SaveAsync(s);
            Assert.True(await svc.AreNotificationsSuppressedAsync(DateTime.Now));
        }
        finally { conn.Dispose();  }
    }
}
