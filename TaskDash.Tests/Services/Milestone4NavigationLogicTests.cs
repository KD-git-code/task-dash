using Xunit;

namespace TaskDash.Tests.Services;

/// <summary>
/// Pure cache / tag logic mirror of NavigationService (UI assembly not referenced by tests).
/// </summary>
public class Milestone4NavigationLogicTests
{
    private sealed class FakeNav
    {
        private readonly Dictionary<string, object> _cache = new(StringComparer.OrdinalIgnoreCase);
        public string Current { get; private set; } = "Today";

        public object GetOrCreate(string tag, Func<string, object> factory)
        {
            tag = string.IsNullOrWhiteSpace(tag) ? "Today" : tag.Trim();
            if (_cache.TryGetValue(tag, out var v)) return v;
            var created = factory(tag);
            _cache[tag] = created;
            return created;
        }

        public void Navigate(string tag) => Current = string.IsNullOrWhiteSpace(tag) ? "Today" : tag.Trim();

        public void Invalidate(string? tag = null)
        {
            if (string.IsNullOrWhiteSpace(tag)) _cache.Clear();
            else _cache.Remove(tag.Trim());
        }

        public int CacheCount => _cache.Count;
    }

    [Fact]
    public void GetOrCreate_ReusesCachedInstance()
    {
        var nav = new FakeNav();
        var a = nav.GetOrCreate("Tasks", _ => new object());
        var b = nav.GetOrCreate("Tasks", _ => new object());
        Assert.Same(a, b);
        Assert.Equal(1, nav.CacheCount);
    }

    [Fact]
    public void Invalidate_DropsEntry()
    {
        var nav = new FakeNav();
        nav.GetOrCreate("Today", _ => new object());
        nav.GetOrCreate("Tasks", _ => new object());
        nav.Invalidate("Tasks");
        Assert.Equal(1, nav.CacheCount);
        nav.Invalidate();
        Assert.Equal(0, nav.CacheCount);
    }

    [Fact]
    public void Navigate_UpdatesCurrentTag()
    {
        var nav = new FakeNav();
        nav.Navigate("Analytics");
        Assert.Equal("Analytics", nav.Current);
    }
}
