using Avalonia.Media;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.IconPacks;

namespace FactoryPlanner.UI.Views;

/// <summary>The one color a port and every wire leaving it share.</summary>
internal static class ConnectionColors {
    internal static Color For(IPort port, ConnectionColorMode mode) {
        var icon = EditorIconLibrary.ForEntity(IconEntityKind.Item, (port as NodePort)?.ItemId, port.IconId);
        if (mode == ConnectionColorMode.Icon && EditorIconLibrary.Current.ResolveTint(icon) is { } tint) {
            return tint;
        }

        return ItemColors.ForKey((port as NodePort)?.ItemId ?? port.Name);
    }
}
