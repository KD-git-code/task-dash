using Microsoft.EntityFrameworkCore;
using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Integration: settings density / mica / theme persist through SettingsService + SQLite.
/// </summary>
public class Milestone1SettingsLifecycleTests
{
    [Fact]
    public async Task SaveAndReload_DensityThemeMica_RoundTrip()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.ThemeId = "high-contrast";
            s.UiDensity = "compact";
            s.UseMicaBackdrop = false;
            s.CalendarExpandRecurring = true;
            await svc.SaveAsync(s);

            ctx.ChangeTracker.Clear();
            var again = await svc.GetAsync();
            Assert.Equal("high-contrast", again.ThemeId);
            Assert.Equal("compact", again.UiDensity);
            Assert.False(again.UseMicaBackdrop);
            Assert.True(again.CalendarExpandRecurring);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task GetAsync_CoercesEmptyThemeId()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
            await using var ctx = factory.CreateDbContext();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.ThemeId = "";
            await svc.SaveAsync(s);

            // Service Save may write empty; Get coerces on read
            ctx.ChangeTracker.Clear();
            var row = await ctx.AppSettings.AsNoTracking().FirstAsync();
            // Save stores what we sent; GetAsync coerces
            var loaded = await svc.GetAsync();
            Assert.False(string.IsNullOrWhiteSpace(loaded.ThemeId));
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
