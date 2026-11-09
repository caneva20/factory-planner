using Avalonia.Media;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.UI.Views;

/// <summary>The one color a port and every wire leaving it share.</summary>
internal static class ConnectionColors {
    internal static Color For(IPort port, ConnectionColorMode mode) {
        if (mode == ConnectionColorMode.Icon && EditorIconLibrary.Current.ResolveTint(port.IconId) is { } tint) {
            return tint;
        }

        return ItemColors.ForKey((port as NodePort)?.ItemId ?? port.Name);
    }
}
