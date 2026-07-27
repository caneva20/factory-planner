using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

//TODO: Have this follow OCP, no hardcoding the options here, the service should provide integration points only
public partial class EditorContextMenu : ContextMenu {
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    public event Action? CreateGroupRequested;
    public event Action? AddToGroupRequested;
    public event Action? RemoveFromGroupRequested;
    public event Action<NodeGroupColor>? GroupColorRequested;

    private readonly IReadOnlyDictionary<NodeGroupColor, MenuItem> _groupColorMenuItems;

    public EditorContextMenu() {
        InitializeComponent();

        _groupColorMenuItems = Enum.GetValues<NodeGroupColor>()
            .ToDictionary(color => color, CreateGroupColorMenuItem);
        GroupColorMenuItem.ItemsSource = _groupColorMenuItems.Values;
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

    public void SetTargetGroupColor(NodeGroupColor? color) {
        var hasTargetGroup = color != null;
        GroupPropertiesSeparator.IsVisible = hasTargetGroup;
        GroupColorMenuItem.IsVisible = hasTargetGroup;

        foreach (var (itemColor, menuItem) in _groupColorMenuItems) {
            menuItem.IsChecked = color == itemColor;
        }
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

    private MenuItem CreateGroupColorMenuItem(NodeGroupColor color) {
        var preview = new Border {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(3)
        };
        preview.Classes.Add("node-group-color");
        preview.Classes.Add($"color-{color.ToString().ToLowerInvariant()}");

        var menuItem = new MenuItem {
            Header = color.ToString(),
            Icon = preview,
            ToggleType = MenuItemToggleType.Radio,
            GroupName = "NodeGroupColor"
        };

        menuItem.Click += (_, _) => GroupColorRequested?.Invoke(color);

        return menuItem;
    }
}
