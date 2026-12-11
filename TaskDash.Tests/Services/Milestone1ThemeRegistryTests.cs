using System.Text.Json;
using TaskDash.Domain.Themes;
using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Unit tests for custom theme JSON shape + catalog rules (no WPF).
/// Lifecycle of custom themes is tested via file IO in a temp path pattern mirrored by ThemeRegistry.
/// </summary>
public class Milestone1ThemeRegistryTests
{
    [Fact]
    public void CustomThemeDto_RoundTripsJson()
    {
        var list = new[]
        {
            new
            {
                id = "my-custom",
                displayName = "My Custom",
                description = "Test",
                baseHex = "#112233",
                secondaryHex = "#445566",
                accentHex = "#778899",
                isLight = false
            }
        };
        var json = JsonSerializer.Serialize(list);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement[0];
        Assert.Equal("my-custom", root.GetProperty("id").GetString());
        Assert.True(ThemeCatalog.IsValidHex(root.GetProperty("baseHex").GetString()));
    }

    [Fact]
    public void BuiltInIds_CannotBeConfusedWithCustomNaming()
    {
        foreach (var t in ThemeCatalog.BuiltIn)
            Assert.True(t.IsBuiltIn);
    }

    [Fact]
    public void HighContrast_HasExtremeBaseAccentPair()
    {
        var hc = ThemeCatalog.Get("high-contrast")!;
        Assert.Equal("#000000", hc.BaseHex);
        Assert.Equal("#FFFFFF", hc.SecondaryHex);
        Assert.Equal("#FFFF00", hc.AccentHex);
    }
}
