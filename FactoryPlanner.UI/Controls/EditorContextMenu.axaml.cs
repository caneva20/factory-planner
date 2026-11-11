using Avalonia.Controls;
using FactoryPlanner.UI.Services;
using System;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class EditorContextMenu : ContextMenu {
    protected override Type StyleKeyOverride => typeof(ContextMenu);

    private EditorContextMenuService? _service;

    public EditorContextMenu() {
        InitializeComponent();
        Opened += (_, _) => RefreshItems();
    }

    public void Use(EditorContextMenuService service) {
        _service = service;
    }

    private void RefreshItems() {
        ItemsSource = _service?.Entries
            .Where(entry => entry.IsVisible())
            .Select(CreateControl)
            .ToArray();
    }

    private static Control CreateControl(EditorContextMenuEntry entry) {
        return entry switch {
            EditorContextMenuAction action => CreateAction(action),
            EditorContextMenuSubmenu submenu => CreateSubmenu(submenu),
            EditorContextMenuSeparator => new Separator(),
            _ => throw new ArgumentOutOfRangeException(nameof(entry))
        };
    }

    private static MenuItem CreateAction(EditorContextMenuAction action) {
        var menuItem = new MenuItem {
            Header = action.Header,
            IsEnabled = action.IsEnabled(),
            IsChecked = action.IsChecked?.Invoke() ?? false,
            Icon = action.CreateIcon?.Invoke(),
            InputGesture = action.InputGesture?.Invoke(),
            ToggleType = action.ToggleType,
            GroupName = action.GroupName
        };
        menuItem.Click += (_, _) => action.Execute();

        return menuItem;
    }

    private static MenuItem CreateSubmenu(EditorContextMenuSubmenu submenu) {
        return new MenuItem {
            Header = submenu.Header,
            IsEnabled = submenu.IsEnabled(),
            ItemsSource = submenu.Entries
                .Where(entry => entry.IsVisible())
                .Select(CreateControl)
                .ToArray()
        };
    }
}
