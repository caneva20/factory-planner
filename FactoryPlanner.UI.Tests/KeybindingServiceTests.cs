using Avalonia.Input;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class KeybindingServiceTests : IDisposable {
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"keybinding-tests-{Guid.NewGuid():N}");

    private SettingsService LoadSettings() => new(_directory);

    private static KeybindingService Create(Dictionary<string, string>? persisted = null) {
        return new KeybindingService(persisted ?? [], _ => { });
    }

    [Fact]
    public void DefaultsResolveToTheShortcutsTheApplicationAlwaysHad() {
        var keybindings = Create();

        Assert.Equal(KeyAction.OpenSettings, keybindings.Resolve(Key.OemComma, KeyModifiers.Control));
        Assert.Equal(KeyAction.CreateNew, keybindings.Resolve(Key.N, KeyModifiers.Control));
        Assert.Equal(KeyAction.OpenFactory, keybindings.Resolve(Key.O, KeyModifiers.Control));
        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.S, KeyModifiers.Control));
        Assert.Equal(KeyAction.SaveAll, keybindings.Resolve(Key.S, KeyModifiers.Control | KeyModifiers.Shift));
        Assert.Equal(KeyAction.RotateNodes, keybindings.Resolve(Key.R, KeyModifiers.None));
        Assert.Equal(KeyAction.DeleteNodes, keybindings.Resolve(Key.Delete, KeyModifiers.None));
        Assert.Equal(KeyAction.GroupNodes, keybindings.Resolve(Key.G, KeyModifiers.Control));
        Assert.Equal(KeyAction.FitToContent, keybindings.Resolve(Key.D0, KeyModifiers.Control));
        Assert.Equal(KeyAction.FitToContent, keybindings.Resolve(Key.NumPad0, KeyModifiers.Control));
        Assert.Null(keybindings.Resolve(Key.R, KeyModifiers.Control));
    }

    [Fact]
    public void EveryActionHasADistinctDefault() {
        var gestures = Enum.GetValues<KeyAction>().Select(KeybindingService.GetDefaultGesture).ToList();

        Assert.DoesNotContain(null, gestures);
        Assert.Equal(gestures.Count, gestures.Select(gesture => (gesture!.Key, gesture.KeyModifiers)).Distinct().Count());
    }

    [Fact]
    public void AssigningAGestureReplacesTheActionsPreviousOne() {
        var keybindings = Create();

        Assert.Null(keybindings.Assign(KeyAction.Save, new KeyGesture(Key.K, KeyModifiers.Control)));

        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.K, KeyModifiers.Control));
        Assert.Null(keybindings.Resolve(Key.S, KeyModifiers.Control));
        Assert.Equal(Key.K, keybindings.GetGesture(KeyAction.Save)!.Key);
    }

    [Fact]
    public void AssigningATakenGestureUnbindsItsPreviousOwner() {
        var keybindings = Create();

        var displaced = keybindings.Assign(KeyAction.GroupNodes, new KeyGesture(Key.R));

        Assert.Equal(KeyAction.RotateNodes, displaced);
        Assert.Equal(KeyAction.GroupNodes, keybindings.Resolve(Key.R, KeyModifiers.None));
        Assert.Null(keybindings.GetGesture(KeyAction.RotateNodes));
    }

    [Fact]
    public void AssigningAnActionsOwnGestureDisplacesNothing() {
        var keybindings = Create();

        Assert.Null(keybindings.Assign(KeyAction.Save, new KeyGesture(Key.S, KeyModifiers.Control)));
        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.S, KeyModifiers.Control));
    }

    [Fact]
    public void UnbindingLeavesTheActionWithoutAGesture() {
        var keybindings = Create();

        keybindings.Unbind(KeyAction.Save);

        Assert.Null(keybindings.GetGesture(KeyAction.Save));
        Assert.Null(keybindings.Resolve(Key.S, KeyModifiers.Control));
    }

    [Fact]
    public void ResettingRestoresTheDefaultAndTakesItBackFromTheCurrentOwner() {
        var keybindings = Create();
        keybindings.Assign(KeyAction.GroupNodes, new KeyGesture(Key.R));

        var displaced = keybindings.Reset(KeyAction.RotateNodes);

        Assert.Equal(KeyAction.GroupNodes, displaced);
        Assert.Equal(KeyAction.RotateNodes, keybindings.Resolve(Key.R, KeyModifiers.None));
        Assert.Null(keybindings.GetGesture(KeyAction.GroupNodes));
    }

    [Fact]
    public void ChangesRaiseChangedAndPersistOnlyOverrides() {
        IReadOnlyDictionary<string, string>? persisted = null;
        var changes = 0;
        var keybindings = new KeybindingService(new Dictionary<string, string>(), overrides => persisted = overrides);
        keybindings.Changed += () => changes++;

        keybindings.Assign(KeyAction.SaveAll, new KeyGesture(Key.K, KeyModifiers.Control | KeyModifiers.Alt));
        keybindings.Unbind(KeyAction.DeleteNodes);

        Assert.Equal(2, changes);
        Assert.Equal(2, persisted!.Count);
        Assert.Equal("Control+Alt+K", persisted[nameof(KeyAction.SaveAll)]);
        Assert.Equal("", persisted[nameof(KeyAction.DeleteNodes)]);
    }

    [Fact]
    public void OverridesAndUnboundActionsSurviveARestart() {
        var settings = LoadSettings();
        settings.Keybindings.Assign(KeyAction.GroupNodes, new KeyGesture(Key.R));
        settings.Keybindings.Assign(KeyAction.FitToContent, new KeyGesture(Key.F, KeyModifiers.Control | KeyModifiers.Shift));

        var reloaded = LoadSettings().Keybindings;

        Assert.Equal(KeyAction.GroupNodes, reloaded.Resolve(Key.R, KeyModifiers.None));
        Assert.Null(reloaded.GetGesture(KeyAction.RotateNodes));
        Assert.Equal(KeyAction.FitToContent, reloaded.Resolve(Key.F, KeyModifiers.Control | KeyModifiers.Shift));
        Assert.Null(reloaded.Resolve(Key.D0, KeyModifiers.Control));
        Assert.Equal(KeyAction.OpenFactory, reloaded.Resolve(Key.O, KeyModifiers.Control));
    }

    [Theory]
    [InlineData(Key.K, KeyModifiers.None, KeyAction.Save)]
    [InlineData(Key.K, KeyModifiers.Shift, KeyAction.Save)]
    [InlineData(Key.Escape, KeyModifiers.Control, KeyAction.Save)]
    [InlineData(Key.LeftCtrl, KeyModifiers.Control, KeyAction.RotateNodes)]
    [InlineData(Key.Escape, KeyModifiers.None, KeyAction.RotateNodes)]
    public void RejectsGesturesThatCannotBeBound(Key key, KeyModifiers modifiers, KeyAction action) {
        var gesture = new KeyGesture(key, modifiers);

        Assert.NotNull(KeybindingService.Validate(action, gesture));
        Assert.Throws<ArgumentException>(() => Create().Assign(action, gesture));
    }

    [Theory]
    [InlineData(Key.OemPeriod, KeyModifiers.Control, "Ctrl + .")]
    [InlineData(Key.OemComma, KeyModifiers.Control, "Ctrl + ,")]
    [InlineData(Key.S, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl + Shift + S")]
    [InlineData(Key.D0, KeyModifiers.Control, "Ctrl + 0")]
    [InlineData(Key.NumPad5, KeyModifiers.Alt, "Alt + Num 5")]
    [InlineData(Key.Delete, KeyModifiers.None, "Del")]
    [InlineData(Key.F5, KeyModifiers.None, "F5")]
    public void DescribesGesturesWithoutRawKeyNames(Key key, KeyModifiers modifiers, string expected) {
        Assert.Equal(expected, KeybindingService.Describe(new KeyGesture(key, modifiers)));
    }

    [Fact]
    public void DescribePartsSeparatesModifiersFromTheKey() {
        Assert.Equal(["Ctrl", "Shift", "S"], KeybindingService.DescribeParts(new KeyGesture(Key.S, KeyModifiers.Control | KeyModifiers.Shift)));
    }

    [Fact]
    public void ResetAllRestoresEveryDefaultAndKeepsNoOverrides() {
        IReadOnlyDictionary<string, string>? persisted = null;
        var keybindings = new KeybindingService(new Dictionary<string, string>(), overrides => persisted = overrides);
        keybindings.Assign(KeyAction.GroupNodes, new KeyGesture(Key.R));
        keybindings.Unbind(KeyAction.Save);

        keybindings.ResetAll();

        Assert.Empty(persisted!);
        Assert.Equal(KeyAction.RotateNodes, keybindings.Resolve(Key.R, KeyModifiers.None));
        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.S, KeyModifiers.Control));
    }

    [Fact]
    public void DescribesAMissingGestureAsUnbound() {
        Assert.Equal("Unbound", KeybindingService.Describe(null));
    }

    [Fact]
    public void EditorActionsAcceptBareKeys() {
        Assert.Null(KeybindingService.Validate(KeyAction.RotateNodes, new KeyGesture(Key.K)));
    }

    [Fact]
    public void ChangingKeybindingsKeepsOtherPersistedPreferences() {
        var settings = LoadSettings();
        settings.ShowGrid = false;

        settings.Keybindings.Unbind(KeyAction.Save);

        Assert.False(LoadSettings().ShowGrid);
    }

    [Fact]
    public void InvalidPersistedEntriesFallBackToDefaults() {
        var keybindings = Create(new Dictionary<string, string> {
            ["NoSuchAction"] = "Control+X",
            [nameof(KeyAction.Save)] = "Control+NoSuchKey",
            [nameof(KeyAction.OpenFactory)] = "Hyper+O",
            [nameof(KeyAction.CreateNew)] = "Control+Alt, Shift+N",
            [nameof(KeyAction.GroupNodes)] = "999"
        });

        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.S, KeyModifiers.Control));
        Assert.Equal(KeyAction.OpenFactory, keybindings.Resolve(Key.O, KeyModifiers.Control));
        Assert.Equal(KeyAction.CreateNew, keybindings.Resolve(Key.N, KeyModifiers.Control));
        Assert.Equal(KeyAction.GroupNodes, keybindings.Resolve(Key.G, KeyModifiers.Control));
    }

    [Fact]
    public void UserBindingsTakePrecedenceOverADefaultThatSharesTheirGesture() {
        var keybindings = Create(new Dictionary<string, string> {
            [nameof(KeyAction.FitToContent)] = "Control+S"
        });

        Assert.Equal(KeyAction.FitToContent, keybindings.Resolve(Key.S, KeyModifiers.Control));
        Assert.Null(keybindings.GetGesture(KeyAction.Save));
    }

    [Fact]
    public void DuplicateOverridesKeepOnlyTheFirstAction() {
        var keybindings = Create(new Dictionary<string, string> {
            [nameof(KeyAction.Save)] = "Control+K",
            [nameof(KeyAction.SaveAll)] = "Control+K"
        });

        Assert.Equal(KeyAction.Save, keybindings.Resolve(Key.K, KeyModifiers.Control));
        Assert.Null(keybindings.GetGesture(KeyAction.SaveAll));
    }

    public void Dispose() {
        if (Directory.Exists(_directory)) {
            Directory.Delete(_directory, true);
        }
    }
}
