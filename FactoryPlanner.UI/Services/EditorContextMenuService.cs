using Avalonia.Controls;
using Avalonia.Input;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Services;

public sealed class EditorContextMenuService {
    private readonly List<EditorContextMenuEntry> _entries = [];

    public IReadOnlyList<EditorContextMenuEntry> Entries => _entries;

    public void Register(params EditorContextMenuEntry[] entries) {
        _entries.AddRange(entries);
    }
}

public abstract class EditorContextMenuEntry {
    public Func<bool> IsVisible { get; init; } = () => true;
}

public sealed class EditorContextMenuAction : EditorContextMenuEntry {
    public required string Header { get; init; }
    public required Action Execute { get; init; }
    public Func<bool> IsEnabled { get; init; } = () => true;
    public Func<bool>? IsChecked { get; init; }
    public Func<Control>? CreateIcon { get; init; }
    public Func<KeyGesture?>? InputGesture { get; init; }
    public MenuItemToggleType ToggleType { get; init; }
    public string? GroupName { get; init; }
}

public sealed class EditorContextMenuSubmenu : EditorContextMenuEntry {
    public required string Header { get; init; }
    public required IReadOnlyList<EditorContextMenuEntry> Entries { get; init; }
    public Func<bool> IsEnabled { get; init; } = () => true;
}

public sealed class EditorContextMenuSeparator : EditorContextMenuEntry { }
