using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.UI.Services;
using System;

namespace FactoryPlanner.UI.Controls;

//TODO: Make this whole menu composable the same way as the right click menu
public partial class ApplicationMenu : UserControl {
    public event Action? OpenFactoryRequested;
    public event Action? CloseFactoryRequested;
    public event Action? SaveRequested;
    public event Action? SaveAllRequested;
    public event Action? SaveFactoryAsRequested;
    public event Action? RetargetFactoryRequested;
    public event Action? UpdateDefinitionRequested;
    public event Action? ImportPlanRequested;
    public event Action? ImportFromFactoryRequested;
    public event Action? SettingsRequested;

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

    private void OnRetargetFactoryClick(object? sender, RoutedEventArgs e) {
        RetargetFactoryRequested?.Invoke();
    }

    private void OnImportPlanClick(object? sender, RoutedEventArgs e) {
        ImportPlanRequested?.Invoke();
    }

    private void OnImportFromFactoryClick(object? sender, RoutedEventArgs e) {
        ImportFromFactoryRequested?.Invoke();
    }

    public void ShowKeybindings(KeybindingService keybindings) {
        void Refresh() {
            OpenFactoryMenuItem.InputGesture = keybindings.GetGesture(KeyAction.OpenFactory);
            SaveMenuItem.InputGesture = keybindings.GetGesture(KeyAction.Save);
            SaveAllMenuItem.InputGesture = keybindings.GetGesture(KeyAction.SaveAll);
            SettingsMenuItem.InputGesture = keybindings.GetGesture(KeyAction.OpenSettings);
        }

        keybindings.Changed += Refresh;
        Refresh();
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

    private void OnSettingsClick(object? sender, RoutedEventArgs e) {
        SettingsRequested?.Invoke();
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
