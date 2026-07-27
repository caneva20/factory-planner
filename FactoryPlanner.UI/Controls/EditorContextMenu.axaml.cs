using Avalonia.Controls;
using Avalonia.Interactivity;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class EditorContextMenu : ContextMenu {
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    public event Action? CreateGroupRequested;
    public event Action? AddToGroupRequested;
    public event Action? RemoveFromGroupRequested;

    public EditorContextMenu() {
        InitializeComponent();
    }

    public void SetCanCreateGroup(bool canCreateGroup) {
        CreateGroupMenuItem.IsEnabled = canCreateGroup;
    }

    public void SetCanRemoveFromGroup(bool canRemoveFromGroup) {
        RemoveFromGroupMenuItem.IsEnabled = canRemoveFromGroup;
    }

    public void SetCanAddToGroup(bool canAddToGroup) {
        AddToGroupMenuItem.IsVisible = canAddToGroup;
        AddToGroupMenuItem.IsEnabled = canAddToGroup;
    }

    private void OnCreateGroupClick(object? sender, RoutedEventArgs e) {
        CreateGroupRequested?.Invoke();
    }

    private void OnAddToGroupClick(object? sender, RoutedEventArgs e) {
        AddToGroupRequested?.Invoke();
    }

    private void OnRemoveFromGroupClick(object? sender, RoutedEventArgs e) {
        RemoveFromGroupRequested?.Invoke();
    }
}
