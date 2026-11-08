using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using FactoryPlanner.UI.Services;
using System;
using System.IO;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Controls;

//TODO: Make this whole menu composable the same way as the right click menu
public partial class ApplicationMenu : UserControl {
    private string? _settingsDirectory;

    public event Action<bool>? ShowGridChanged;
    public event Action<bool>? SnapToGridChanged;
    public event Action<bool>? ShowPositionChanged;
    public event Action<bool>? ShowCellsChanged;
    public event Action<AppearanceMode>? AppearanceModeChanged;
    public event Action<ConnectionStyle>? ConnectionStyleChanged;
    public event Action? OpenFactoryRequested;
    public event Action? CloseFactoryRequested;
    public event Action? SaveRequested;
    public event Action? SaveAllRequested;
    public event Action? SaveFactoryAsRequested;
    public event Action? RetargetFactoryRequested;
    public event Action? UpdateDefinitionRequested;
    public event Action? RepositoriesRequested;
    public event Action? ImportPlanRequested;
    public event Action? ImportFromFactoryRequested;
    public event Action<bool>? AutosaveEnabledChanged;
    public event Action? AutosaveIntervalRequested;
    public event Action? GridSettingsRequested;

    private void OnGridSettingsClick(object? sender, RoutedEventArgs e) => GridSettingsRequested?.Invoke();

    public ApplicationMenu() {
        InitializeComponent();
    }

    private void OnExitClick(object? sender, RoutedEventArgs e) {
        GetOwner()?.Close();
    }

    private void OnOpenFactoryClick(object? sender, RoutedEventArgs e) {
        OpenFactoryRequested?.Invoke();
    }

    private void OnCloseFactoryClick(object? sender, RoutedEventArgs e) {
        CloseFactoryRequested?.Invoke();
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) {
        SaveRequested?.Invoke();
    }

    private void OnSaveAllClick(object? sender, RoutedEventArgs e) {
        SaveAllRequested?.Invoke();
    }

    private void OnSaveFactoryAsClick(object? sender, RoutedEventArgs e) {
        SaveFactoryAsRequested?.Invoke();
    }

    private void OnUpdateDefinitionClick(object? sender, RoutedEventArgs e) {
        UpdateDefinitionRequested?.Invoke();
    }

    private void OnRepositoriesClick(object? sender, RoutedEventArgs e) {
        RepositoriesRequested?.Invoke();
    }

    private void OnRetargetFactoryClick(object? sender, RoutedEventArgs e) {
        RetargetFactoryRequested?.Invoke();
    }

    private void OnImportPlanClick(object? sender, RoutedEventArgs e) {
        ImportPlanRequested?.Invoke();
    }

    private void OnImportFromFactoryClick(object? sender, RoutedEventArgs e) {
        ImportFromFactoryRequested?.Invoke();
    }

    private void OnAutosaveEnabledClick(object? sender, RoutedEventArgs e) {
        AutosaveEnabledChanged?.Invoke(AutosaveEnabledMenuItem.IsChecked);
    }

    private void OnAutosaveIntervalClick(object? sender, RoutedEventArgs e) {
        AutosaveIntervalRequested?.Invoke();
    }

    private void OnShowGridClick(object? sender, RoutedEventArgs e) {
        ShowGridChanged?.Invoke(ShowGridMenuItem.IsChecked);
    }

    private void OnSnapToGridClick(object? sender, RoutedEventArgs e) {
        SnapToGridChanged?.Invoke(SnapToGridMenuItem.IsChecked);
    }

    private void OnShowPositionClick(object? sender, RoutedEventArgs e) {
        ShowPositionChanged?.Invoke(ShowPositionMenuItem.IsChecked);
    }

    private void OnShowCellsClick(object? sender, RoutedEventArgs e) {
        ShowCellsChanged?.Invoke(ShowCellsMenuItem.IsChecked);
    }

    public void SetShowGrid(bool isVisible) {
        ShowGridMenuItem.IsChecked = isVisible;
    }

    public void SetAppearanceMode(AppearanceMode mode) {
        AutoAppearanceMenuItem.IsChecked = mode == AppearanceMode.Auto;
        LightAppearanceMenuItem.IsChecked = mode == AppearanceMode.Light;
        DarkAppearanceMenuItem.IsChecked = mode == AppearanceMode.Dark;
    }

    public void SetSettingsDirectory(string path) {
        _settingsDirectory = path;
        ToolTip.SetTip(OpenSettingsFolderMenuItem, path);
    }

    public void SetConnectionStyle(ConnectionStyle style) {
        OrthogonalConnectionMenuItem.IsChecked = style == ConnectionStyle.Orthogonal;
        CurvedConnectionMenuItem.IsChecked = style == ConnectionStyle.Curved;
        AutoRoutedConnectionMenuItem.IsChecked = style == ConnectionStyle.AutoRoutedOrthogonal;
    }

    public void SetAutosaveEnabled(bool enabled) {
        AutosaveEnabledMenuItem.IsChecked = enabled;
    }

    public void SetSaveState(bool canSave, bool canSaveAll) {
        SaveMenuItem.IsEnabled = canSave;
        SaveAllMenuItem.IsEnabled = canSaveAll;
    }

    public void SetWorkspaceOpen(bool isOpen) {
        CloseFactoryMenuItem.IsEnabled = isOpen;
        SaveFactoryAsMenuItem.IsEnabled = isOpen;
        RetargetFactoryMenuItem.IsEnabled = isOpen;
        UpdateDefinitionMenuItem.IsEnabled = isOpen;
        ImportPlanMenuItem.IsEnabled = isOpen;
        ImportFromFactoryMenuItem.IsEnabled = isOpen;
    }

    private void OnOrthogonalConnectionClick(object? sender, RoutedEventArgs e) {
        ConnectionStyleChanged?.Invoke(ConnectionStyle.Orthogonal);
    }

    private void OnCurvedConnectionClick(object? sender, RoutedEventArgs e) {
        ConnectionStyleChanged?.Invoke(ConnectionStyle.Curved);
    }

    private void OnAutoRoutedConnectionClick(object? sender, RoutedEventArgs e) {
        ConnectionStyleChanged?.Invoke(ConnectionStyle.AutoRoutedOrthogonal);
    }

    private void OnAutoAppearanceClick(object? sender, RoutedEventArgs e) {
        AppearanceModeChanged?.Invoke(AppearanceMode.Auto);
    }

    private void OnLightAppearanceClick(object? sender, RoutedEventArgs e) {
        AppearanceModeChanged?.Invoke(AppearanceMode.Light);
    }

    private void OnDarkAppearanceClick(object? sender, RoutedEventArgs e) {
        AppearanceModeChanged?.Invoke(AppearanceMode.Dark);
    }

    private async void OnOpenSettingsFolderClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null || _settingsDirectory == null) {
            return;
        }

        try {
            var directory = Directory.CreateDirectory(_settingsDirectory);

            if (!await owner.Launcher.LaunchDirectoryInfoAsync(directory)) {
                await ShowSettingsFolderError(owner);
            }
        } catch (Exception) {
            await ShowSettingsFolderError(owner);
        }
    }

    private async Task ShowSettingsFolderError(Window owner) {
        await DialogService.ShowInformation(
            owner,
            "Unable to Open Settings Folder",
            $"The settings folder could not be opened:\n{_settingsDirectory}"
        );
    }

    private async void OnHelpClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null) {
            return;
        }

        await DialogService.ShowInformation(
            owner,
            "Factory Planner Help",
            """
            Drag nodes to move them around the grid.

            Drag empty grid space to select nodes. Ctrl+click toggles a node, and Ctrl+drag adds nodes to the selection.

            Right-drag or middle-drag to pan the grid. Use the mouse wheel to zoom.

            Drag from a port to a compatible port to create or remove a connection. Release on empty grid space to create a connected node.

            Hover a connection to highlight it and show its control points. Click the highlighted path to add a point, then drag points to change the route. Right-click a point to remove it immediately, or focus it and press Delete.

            Auto-routed orthogonal connections follow grid lanes, avoid nodes, and prefer unoccupied stretches. Overlap remains possible when needed. Ports and manual control points keep their exact positions.
            """
        );
    }

    private async void OnAboutClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null) {
            return;
        }

        var version = typeof(ApplicationMenu).Assembly.GetName().Version?.ToString(3) ?? "Unknown";
        await DialogService.ShowInformation(owner, "About Factory Planner", $"Factory Planner\nVersion {version}");
    }

    private Window? GetOwner() => TopLevel.GetTopLevel(this) as Window;
}
