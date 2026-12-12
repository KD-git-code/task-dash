using TaskDash.Application.Services;
using TaskDash.Domain.Entities;
using TaskDash.Tests.Helpers;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone3SettingsTests
{
    [Fact]
    public async Task Save_RoundTrips_M3Fields()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            s.AnimationsEnabled = false;
            s.UiScalePercent = 125;
            s.ToastPosition = "top-left";
            s.LastView = "Tasks";
            s.WindowWidth = 1000;
            s.WindowHeight = 700;
            s.RestoreHotkey = "Ctrl+Shift+T";
            await svc.SaveAsync(s);

            var loaded = await svc.GetAsync();
            Assert.False(loaded.AnimationsEnabled);
            Assert.Equal(125, loaded.UiScalePercent);
            Assert.Equal("top-left", loaded.ToastPosition);
            Assert.Equal("Tasks", loaded.LastView);
            Assert.Equal(1000, loaded.WindowWidth);
            Assert.Equal(700, loaded.WindowHeight);
        }
        finally
        {
            conn.Dispose();
            
        }
    }

    [Fact]
    public async Task Get_Defaults_AnimationsOn_ToastBottomRight()
    {
        var (factory, conn) = TestDbFactory.CreateSqliteFactory();
        try
        {
            var svc = new SettingsService(factory);
            var s = await svc.GetAsync();
            Assert.True(s.AnimationsEnabled);
            Assert.Equal(100, s.UiScalePercent);
            Assert.Equal("bottom-right", s.ToastPosition);
            Assert.Equal("Today", s.LastView);
        }
        finally
        {
            conn.Dispose();
            
        }
    }
}
