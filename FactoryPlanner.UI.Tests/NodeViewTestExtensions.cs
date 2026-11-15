using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace FactoryPlanner.UI.Tests;

internal static class NodeViewTestExtensions {
    /// <summary>Finds a control by name in the visual tree, including controls built on demand outside the view's name scope.</summary>
    public static T? Find<T>(this Visual root, string name) where T : Control {
        return root.GetVisualDescendants().OfType<T>().FirstOrDefault(control => control.Name == name);
    }
}
