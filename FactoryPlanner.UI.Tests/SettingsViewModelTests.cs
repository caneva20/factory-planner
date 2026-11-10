using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests;

public sealed class SettingsViewModelTests : IDisposable {
    private readonly string _temporaryPath = Path.Combine(Path.GetTempPath(), $"factory-planner-settings-vm-tests-{Guid.NewGuid():N}");

    private SettingsService CreateSettings() => new(Path.Combine(_temporaryPath, "settings"));

    private SettingsViewModel CreateViewModel(SettingsService settings) =>
        new(new WorkspaceApplication(TestDefinitions.Source), settings);

    [Fact]
    public void ChangesApplyAndPersistImmediately() {
        var settings = CreateSettings();
        using var viewModel = CreateViewModel(settings);

        Assert.True(viewModel.ShowItemNames);
        viewModel.ShowItemNames = false;
        viewModel.Appearance = AppearanceMode.Dark;
        viewModel.AutosaveEnabled = false;
        viewModel.AutosaveIntervalMinutes = 7;
        viewModel.GridStrengthPercent = 25;
        viewModel.ShowMajorGridLines = false;
        viewModel.ConnectionStyle = ConnectionStyle.Curved;
        Assert.Equal(ConnectionColorMode.Palette, viewModel.ConnectionColorMode);
        viewModel.ConnectionColorMode = ConnectionColorMode.Icon;
        viewModel.ShowPosition = false;
        viewModel.ShowCells = false;

        var reloaded = CreateSettings();
        Assert.False(reloaded.ShowItemNames);
        Assert.Equal(AppearanceMode.Dark, reloaded.Appearance);
        Assert.False(reloaded.AutosaveEnabled);
        Assert.Equal(7, reloaded.AutosaveIntervalMinutes);
        Assert.Equal(.25, reloaded.GridStrength);
        Assert.False(reloaded.ShowMajorGridLines);
        Assert.Equal(ConnectionStyle.Curved, reloaded.ConnectionStyle);
        Assert.Equal(ConnectionColorMode.Icon, reloaded.ConnectionColorMode);
        Assert.False(reloaded.ShowPosition || reloaded.ShowCells);
    }

    [Fact]
    public void ExternalChangesRefreshEveryProperty() {
        var settings = CreateSettings();
        using var viewModel = CreateViewModel(settings);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settings.Appearance = AppearanceMode.Light;

        Assert.Equal(AppearanceMode.Light, viewModel.Appearance);
        Assert.Contains(string.Empty, changed);
        settings.ShowItemNames = false;
        Assert.False(viewModel.ShowItemNames);
    }

    [Fact]
    public void ExistingSettingsWithoutItemNamesPreferenceDefaultToVisible() {
        var settings = CreateSettings();
        Directory.CreateDirectory(settings.SettingsDirectory);
        File.WriteAllText(Path.Combine(settings.SettingsDirectory, "settings.json"), "{}");
        Assert.True(CreateSettings().ShowItemNames);
    }

    [Fact]
    public void ClearedIntervalIsIgnoredAndDisposedViewModelStopsListening() {
        var settings = CreateSettings();
        var viewModel = CreateViewModel(settings);

        viewModel.AutosaveIntervalMinutes = null;
        Assert.Equal(AutosaveOptions.DefaultIntervalMinutes, settings.AutosaveIntervalMinutes);

        var changed = 0;
        viewModel.PropertyChanged += (_, _) => changed++;
        viewModel.Dispose();
        settings.ShowCells = false;

        Assert.Equal(0, changed);
    }

    [Fact]
    public void SelectedPageDrivesPageVisibility() {
        using var viewModel = CreateViewModel(CreateSettings());

        Assert.True(viewModel.IsGeneralPage);
        viewModel.SelectedPage = 2;

        Assert.True(viewModel.IsDefinitionsPage);
        Assert.False(viewModel.IsGeneralPage);
    }

    [Fact]
    public void WireLayoutAvailabilityTracksStyleWithoutChangingItsValue() {
        var settings = CreateSettings();
        using var viewModel = CreateViewModel(settings);
        viewModel.ConnectionBundling = ConnectionBundling.Merge;

        foreach (var style in Enum.GetValues<ConnectionStyle>()) {
            viewModel.ConnectionStyle = style;
            Assert.Equal(style == ConnectionStyle.AutoRoutedOrthogonal, viewModel.IsConnectionBundlingAvailable);
            Assert.Equal(ConnectionBundling.Merge, viewModel.ConnectionBundling);
        }

        settings.ConnectionStyle = ConnectionStyle.AutoRoutedOrthogonal;
        Assert.True(viewModel.IsConnectionBundlingAvailable);
        Assert.Equal(ConnectionBundling.Merge, CreateSettings().ConnectionBundling);
    }

    [Fact]
    public void GridStrengthEntryPreservesIntermediateIntegersAndIgnoresEmptyInput() {
        var settings = CreateSettings();
        using var viewModel = CreateViewModel(settings);

        viewModel.GridStrengthPercentInput = 37;
        viewModel.GridStrengthPercentInput = null;

        Assert.Equal(37, viewModel.GridStrengthPercent);
        Assert.Equal(37m, viewModel.GridStrengthPercentInput);
        Assert.Equal(.37, CreateSettings().GridStrength);
    }

    public void Dispose() {
        if (Directory.Exists(_temporaryPath)) {
            Directory.Delete(_temporaryPath, true);
        }
    }
}
