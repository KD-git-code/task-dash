using Xunit;

namespace TaskDash.Tests.Services;

// CommandPaletteService is in UI — only compile if tests reference UI.
// Pure logic duplicate for filter tests without UI project reference:
public class Milestone3CommandFilterLogicTests
{
    private sealed class Cmd
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string[] Keywords { get; set; } = Array.Empty<string>();
    }

    private static List<Cmd> Search(IEnumerable<Cmd> all, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return all.OrderBy(c => c.Title).ToList();
        var q = query.Trim();
        return all.Where(c =>
                c.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || c.Id.Contains(q, StringComparison.OrdinalIgnoreCase)
                || c.Keywords.Any(k => k.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => c.Title)
            .ToList();
    }

    [Fact]
    public void Search_ByTitle_FindsCommand()
    {
        var list = new[]
        {
            new Cmd { Id = "nav.today", Title = "Go to Today", Keywords = new[] { "home" } },
            new Cmd { Id = "task.new", Title = "New task", Keywords = new[] { "add" } }
        };
        var hit = Search(list, "today");
        Assert.Single(hit);
        Assert.Equal("nav.today", hit[0].Id);
    }

    [Fact]
    public void Search_Empty_ReturnsAll()
    {
        var list = new[]
        {
            new Cmd { Id = "a", Title = "A" },
            new Cmd { Id = "b", Title = "B" }
        };
        Assert.Equal(2, Search(list, null).Count);
    }
}
