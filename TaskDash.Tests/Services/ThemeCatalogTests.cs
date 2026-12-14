using TaskDash.Domain.Themes;
using Xunit;

namespace TaskDash.Tests.Services;

public class ThemeCatalogTests
{
    [Fact]
    public void BuiltIn_IncludesSixOriginalPlusHighContrast()
    {
        Assert.True(ThemeCatalog.BuiltIn.Count >= 7);
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "midnight-indigo");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "ocean-depth");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "forest-mist");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "warm-earth");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "arctic-glow");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "soft-dawn");
        Assert.Contains(ThemeCatalog.BuiltIn, t => t.Id == "high-contrast");
    }

    [Fact]
    public void LightThemes_AreMarkedLight_OthersAreDark()
    {
        var expectedLight = new HashSet<string> { "soft-dawn", "paper-ink", "matcha-sage" };
        foreach (var t in ThemeCatalog.BuiltIn)
        {
            if (expectedLight.Contains(t.Id))
                Assert.True(t.IsLight, $"{t.Id} should be light");
            else
                Assert.False(t.IsLight, $"{t.Id} should be dark");
        }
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
    [InlineData("high-contrast")]
    [InlineData("nordic-slate")]
    [InlineData("obsidian-violet")]
    [InlineData("paper-ink")]
    [InlineData("matcha-sage")]
    public void Definitions_HaveValidHexTriad(string id)
    {
        var d = ThemeCatalog.Get(id);
        Assert.NotNull(d);
        Assert.True(ThemeCatalog.IsValidHex(d!.BaseHex));
        Assert.True(ThemeCatalog.IsValidHex(d.SecondaryHex));
        Assert.True(ThemeCatalog.IsValidHex(d.AccentHex));
        Assert.False(string.IsNullOrWhiteSpace(d.DisplayName));
    }

    [Theory]
    [InlineData("#AABBCC", true)]
    [InlineData("#fff", false)]
    [InlineData("AABBCC", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidHex_Works(string? hex, bool expected)
    {
        Assert.Equal(expected, ThemeCatalog.IsValidHex(hex));
    }
}
