using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

/// <summary>Application actions are handled at the window and fire while a text box has focus, so their
/// gestures need a command modifier. Editor actions ignore events from text boxes.</summary>
public enum KeyActionScope {
    Application,
    Editor
}

public sealed record KeyActionInfo(KeyAction Action, string Name, KeyActionScope Scope);

public static class KeyActionCatalog {
    /// <summary>Every action in display order.</summary>
    public static IReadOnlyList<KeyActionInfo> All { get; } = [
        new(KeyAction.OpenSettings, "Open or close settings", KeyActionScope.Application),
        new(KeyAction.CreateNew, "New factory or plan", KeyActionScope.Application),
        new(KeyAction.OpenFactory, "Open factory", KeyActionScope.Application),
        new(KeyAction.Save, "Save plan", KeyActionScope.Application),
        new(KeyAction.SaveAll, "Save all plans", KeyActionScope.Application),
        new(KeyAction.Undo, "Undo", KeyActionScope.Editor),
        new(KeyAction.Redo, "Redo", KeyActionScope.Editor),
        new(KeyAction.RotateNodes, "Rotate selected nodes", KeyActionScope.Editor),
        new(KeyAction.FlipNodes, "Flip selected nodes", KeyActionScope.Editor),
        new(KeyAction.MirrorNodes, "Mirror selected nodes", KeyActionScope.Editor),
        new(KeyAction.DeleteNodes, "Delete selected nodes", KeyActionScope.Editor),
        new(KeyAction.GroupNodes, "Group selected nodes", KeyActionScope.Editor),
        new(KeyAction.FitToContent, "Fit view to content", KeyActionScope.Editor)
    ];

    public static KeyActionInfo Get(KeyAction action) => All.Single(info => info.Action == action);
}
