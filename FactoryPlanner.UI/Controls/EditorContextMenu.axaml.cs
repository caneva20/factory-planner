using Avalonia.Controls;
using Avalonia.Interactivity;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class EditorContextMenu : ContextMenu {
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    public event Action? CreateGroupRequested;

    public EditorContextMenu() {
        InitializeComponent();
    }

    public void SetCanCreateGroup(bool canCreateGroup) {
        CreateGroupMenuItem.IsEnabled = canCreateGroup;
    }

    private void OnCreateGroupClick(object? sender, RoutedEventArgs e) {
        CreateGroupRequested?.Invoke();
    }
}
