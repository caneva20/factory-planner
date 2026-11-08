using Avalonia.Media;

namespace FactoryPlanner.UI.Views;

internal static class ItemColors {
    private static readonly Color[] Palette = [
        Color.FromRgb(0xE0, 0x83, 0x3A),
        Color.FromRgb(0x2B, 0xA4, 0x9A),
        Color.FromRgb(0x8B, 0x6F, 0xD6),
        Color.FromRgb(0xD4, 0x58, 0x7A),
        Color.FromRgb(0x7D, 0xAE, 0x2E),
        Color.FromRgb(0x3E, 0x8E, 0xDB),
        Color.FromRgb(0xD4, 0xA1, 0x2A),
        Color.FromRgb(0x2A, 0xA7, 0xC9)
    ];

    internal static Color ForKey(string key) {
        var hash = 0;
        foreach (var character in key) {
            hash = (hash * 31 + character) & 0x7FFFFFFF;
        }
        return Palette[hash % Palette.Length];
    }
}
