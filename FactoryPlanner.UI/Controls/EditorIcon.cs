using Avalonia.Controls;
using Avalonia.Media;

namespace FactoryPlanner.UI.Controls;

/// <summary>Shows the icon a definition names on a <see cref="PathIcon"/>: its embedded image in full colour, or a theme-tinted built-in glyph.</summary>
internal static class EditorIcon {
    public static void Apply(PathIcon target, string? iconId) {
        switch (EditorIconLibrary.Current.Resolve(iconId)) {
            case EditorIconContent.Picture picture:
                target.Data = null;
                target.Background = new ImageBrush(picture.Image) { Stretch = Stretch.Uniform };
                break;
            case EditorIconContent.Glyph glyph:
                target.Data = glyph.Geometry;
                target.Background = null;
                break;
        }
    }
}
