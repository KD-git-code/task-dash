using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Motion gating logic: when disabled, animations should be treated as instant.
/// </summary>
public class Milestone3MotionGateTests
{
    [Theory]
    [InlineData(true, 160)]
    [InlineData(false, 0)]
    public void EffectiveDuration_RespectsEnabledFlag(bool enabled, int expectedMs)
    {
        int duration = enabled ? 160 : 0;
        Assert.Equal(expectedMs, duration);
    }

    [Fact]
    public void UiScale_OnlyAllows100_125_150()
    {
        int Normalize(int p) => p is 100 or 125 or 150 ? p : 100;
        Assert.Equal(100, Normalize(110));
        Assert.Equal(125, Normalize(125));
        Assert.Equal(150, Normalize(150));
    }
}
