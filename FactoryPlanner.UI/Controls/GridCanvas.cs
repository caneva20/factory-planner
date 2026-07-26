using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FactoryPlanner.UI.Controls;

internal sealed class GridCanvas : Canvas {
    public GridCanvas() {
        var tileBounds = new Rect(0, 0, EditorConstants.GridSpacing, EditorConstants.GridSpacing);

        Background = new DrawingBrush {
            Drawing = new GeometryDrawing {
                Brush = new SolidColorBrush(Color.Parse("#2b2b2b")),
                Pen = new Pen(new SolidColorBrush(Color.Parse("#3a3a3a")), 1),
                Geometry = new RectangleGeometry(tileBounds)
            },
            DestinationRect = new RelativeRect(tileBounds, RelativeUnit.Absolute),
            SourceRect = new RelativeRect(tileBounds, RelativeUnit.Absolute),
            Stretch = Stretch.None,
            TileMode = TileMode.Tile
        };
    }
}
