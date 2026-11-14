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
            "Working on the canvas",
            detail: new ConfirmationDetail {
                LabelWidth = 120,
                Facts = [
                    new ConfirmationFact("Move nodes", "Drag a node."),
                    new ConfirmationFact("Select", "Drag empty space. Ctrl+click toggles a node. Ctrl+drag adds to the selection."),
                    new ConfirmationFact("Pan and zoom", "Right-drag or middle-drag to pan. Mouse wheel to zoom."),
                    new ConfirmationFact("Connect", "Drag from a port to a compatible port. Release on empty space to add a connected node."),
                    new ConfirmationFact("Change a route", "Hover a connection, click its path to add a point, then drag points. Right-click a point or press Delete to remove it.")
                ]
            }
        );
    }

    private async void OnAboutClick(object? sender, RoutedEventArgs e) {
        var owner = GetOwner();

        if (owner == null) {
            return;
        }

        var version = typeof(ApplicationMenu).Assembly.GetName().Version?.ToString(3) ?? "Unknown";
        await DialogService.ShowInformation(
            owner,
            "About Factory Planner",
            "Factory Planner",
            InformationKind.Brand,
            new ConfirmationDetail { Facts = [new ConfirmationFact("Version", version)] }
        );
    }

    private Window? GetOwner() => TopLevel.GetTopLevel(this) as Window;
}
