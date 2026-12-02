using FactoryPlanner.Installation;

namespace FactoryPlanner.Tests.Installation;

public sealed class SteamLocatorTests : IDisposable {
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"steam-locator-{Guid.NewGuid():N}");

    private string Library(string name) {
        var library = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.Combine(library, "steamapps", "common"));
        return library;
    }

    private static void Manifest(string library, int appId, string installDir, bool createGame = true) {
        File.WriteAllText(
            Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf"),
            $$"""
            "AppState"
            {
                "appid"		"{{appId}}"
                "name"		"Some Game"
                "installdir"		"{{installDir}}"
            }
            """);
        if (createGame) Directory.CreateDirectory(Path.Combine(library, "steamapps", "common", installDir));
    }

    private static void Libraries(string root, params string[] paths) {
        var entries = string.Join("\n", paths.Select((path, index) =>
            $$"""    "{{index}}" { "path" "{{path.Replace("\\", "\\\\")}}" "label" "" }"""));
        File.WriteAllText(Path.Combine(root, "steamapps", "libraryfolders.vdf"), $"\"libraryfolders\"\n{{\n{entries}\n}}\n");
    }

    [Fact]
    public void FindsAGameInTheSteamRoot() {
        var root = Library("steam");
        Manifest(root, 983870, "FOUNDRY");

        Assert.Equal(Path.Combine(root, "steamapps", "common", "FOUNDRY"), new SteamLocator([root]).FindGameFolder(983870));
    }

    [Fact]
    public void FindsAGameInAnotherLibraryListedInLibraryFolders() {
        var root = Library("steam");
        var second = Library("second library");
        Libraries(root, root, second);
        Manifest(second, 42, "My Game");

        Assert.Equal(Path.Combine(second, "steamapps", "common", "My Game"), new SteamLocator([root]).FindGameFolder(42));
    }

    [Fact]
    public void ReturnsNullWhenNoLibraryHasTheGame() {
        var root = Library("steam");
        Manifest(root, 1, "Other");

        Assert.Null(new SteamLocator([root]).FindGameFolder(2));
    }

    [Fact]
    public void ReturnsNullWhenTheInstallFolderIsMissing() {
        var root = Library("steam");
        Manifest(root, 1, "Gone", createGame: false);

        Assert.Null(new SteamLocator([root]).FindGameFolder(1));
    }

    [Fact]
    public void SkipsRootsThatDoNotExist() {
        var root = Library("steam");
        Manifest(root, 1, "G");

        var found = new SteamLocator([Path.Combine(_root, "absent"), root]).FindGameFolder(1);

        Assert.Equal(Path.Combine(root, "steamapps", "common", "G"), found);
    }

    [Fact]
    public void ALibraryListedTwiceIsReadOnce() {
        var root = Library("steam");
        Libraries(root, root, root);
        Manifest(root, 1, "G");

        Assert.NotNull(new SteamLocator([root, root]).FindGameFolder(1));
    }

    public void Dispose() {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }
}
