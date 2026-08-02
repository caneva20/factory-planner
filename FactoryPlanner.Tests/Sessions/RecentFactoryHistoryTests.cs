using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class RecentFactoryHistoryTests {
    [Fact]
    public void RecordNormalizesDeduplicatesAndOrdersMostRecentFirst() {
        var root = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");

        var older = new RecentFactory {
            Path = Path.Combine(root, "older"),
            Name = "Older",
            OpenedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

        var original = new RecentFactory {
            Path = Path.Combine(root, "factory", "."),
            Name = "Original",
            OpenedAtUtc = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)
        };

        var history = RecentFactoryHistory.Record(
            [older, original],
            Path.Combine(root, "factory"),
            "Renamed",
            new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero)
        );

        Assert.Equal(["Renamed", "Older"], history.Select(recent => recent.Name));

        Assert.Equal(
            RecentFactoryHistory.NormalizePath(Path.Combine(root, "factory")),
            history[0].Path
        );
    }

    [Fact]
    public void ForgetRemovesOnlyTheNormalizedPath() {
        var root = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");
        var retained = CreateRecent(Path.Combine(root, "retained"));
        var forgotten = CreateRecent(Path.Combine(root, "forgotten", "."));

        var history = RecentFactoryHistory.Forget(
            [retained, forgotten],
            Path.Combine(root, "forgotten")
        );

        Assert.Equal(retained, Assert.Single(history));
    }

    [Fact]
    public void NormalizeSortsAndDeduplicatesPersistedEntries() {
        var root = Path.Combine(Path.GetTempPath(), $"FactoryPlanner-{Guid.NewGuid():N}");
        var path = Path.Combine(root, "factory");

        var older = CreateRecent(Path.Combine(path, ".")) with {
            Name = " Older ",
            OpenedAtUtc = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)
        };

        var newer = CreateRecent(path) with {
            Name = " Newer ",
            OpenedAtUtc = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)
        };

        var history = RecentFactoryHistory.Normalize([older, newer]);

        var recent = Assert.Single(history);
        Assert.Equal("Newer", recent.Name);
        Assert.Equal(RecentFactoryHistory.NormalizePath(path), recent.Path);
    }

    private static RecentFactory CreateRecent(string path) {
        return new RecentFactory {
            Path = path,
            Name = Path.GetFileName(path),
            OpenedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
