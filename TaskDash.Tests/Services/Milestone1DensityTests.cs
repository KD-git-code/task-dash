using TaskDash.Domain.Entities;
using Xunit;

namespace TaskDash.Tests.Services;

public class Milestone1DensityTests
{
    [Theory]
    [InlineData("comfortable")]
    [InlineData("compact")]
    public void AppSettings_UiDensity_AcceptsKnownValues(string density)
    {
        var s = new AppSettings { UiDensity = density };
        Assert.Equal(density, s.UiDensity);
    }

    [Fact]
    public void AppSettings_Defaults_DensityComfortable_MicaOn()
    {
        var s = new AppSettings();
        Assert.Equal("comfortable", s.UiDensity);
        Assert.True(s.UseMicaBackdrop);
    }

    [Fact]
    public void AppSettings_ThemeAndDensity_Independent()
    {
        var s = new AppSettings
        {
            ThemeId = "high-contrast",
            UiDensity = "compact",
            UseMicaBackdrop = false
        };
        Assert.Equal("high-contrast", s.ThemeId);
        Assert.Equal("compact", s.UiDensity);
        Assert.False(s.UseMicaBackdrop);
    }
}
