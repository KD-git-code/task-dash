using TaskDash.Domain.Themes;
using Xunit;

namespace TaskDash.Tests.Services;

public class ThemeCatalogTests
{
    [Fact]
    public void All_ContainsSixNamedSets()
    {
        Assert.Equal(6, ThemeCatalog.All.Count);
        Assert.Contains(ThemeCatalog.All, t => t.Id == "midnight-indigo");
        Assert.Contains(ThemeCatalog.All, t => t.Id == "ocean-depth");
        Assert.Contains(ThemeCatalog.All, t => t.Id == "forest-mist");
        Assert.Contains(ThemeCatalog.All, t => t.Id == "warm-earth");
        Assert.Contains(ThemeCatalog.All, t => t.Id == "arctic-glow");
        Assert.Contains(ThemeCatalog.All, t => t.Id == "soft-dawn");
    }

    [Fact]
    public void SoftDawn_IsLight_OthersAreDark()
    {
        var dawn = ThemeCatalog.Get("soft-dawn");
        Assert.NotNull(dawn);
        Assert.True(dawn!.IsLight);

        foreach (var t in ThemeCatalog.All.Where(x => x.Id != "soft-dawn"))
            Assert.False(t.IsLight);
    }

    [Fact]
    public void Get_Unknown_ReturnsNull()
    {
        Assert.Null(ThemeCatalog.Get("does-not-exist"));
    }

    [Fact]
    public void DefaultId_IsMidnightIndigo()
    {
        Assert.Equal("midnight-indigo", ThemeCatalog.DefaultId);
    }

    [Theory]
    [InlineData("midnight-indigo")]
    [InlineData("ocean-depth")]
    [InlineData("forest-mist")]
    [InlineData("warm-earth")]
    [InlineData("arctic-glow")]
    [InlineData("soft-dawn")]
    public void Definitions_HaveValidHexTriad(string id)
    {
        var d = ThemeCatalog.Get(id);
        Assert.NotNull(d);
        Assert.Matches("^#[0-9A-Fa-f]{6}$", d!.BaseHex);
        Assert.Matches("^#[0-9A-Fa-f]{6}$", d.SecondaryHex);
        Assert.Matches("^#[0-9A-Fa-f]{6}$", d.AccentHex);
        Assert.False(string.IsNullOrWhiteSpace(d.DisplayName));
    }
}
