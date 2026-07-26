using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FactoryPlanner.UI.Controls;

internal sealed class GridCanvas : Canvas {
    private static readonly IBrush PlainBackground = new SolidColorBrush(Color.Parse("#2b2b2b"));

    private readonly IBrush _gridBackground;

    public bool IsGridVisible
    {
        get;
        set
        {
            if (field == value) {
                return;
            }

            field = value;
            Background = value ? _gridBackground : PlainBackground;
        }
    } = true;

    public GridCanvas() {
        var tileBounds = new Rect(0, 0, EditorConstants.GridSpacing, EditorConstants.GridSpacing);

        _gridBackground = new DrawingBrush {
            Drawing = new GeometryDrawing {
                Brush = PlainBackground,
                Pen = new Pen(new SolidColorBrush(Color.Parse("#3a3a3a")), 1),
                Geometry = new RectangleGeometry(tileBounds)
            },
            DestinationRect = new RelativeRect(tileBounds, RelativeUnit.Absolute),
            SourceRect = new RelativeRect(tileBounds, RelativeUnit.Absolute),
            Stretch = Stretch.None,
            TileMode = TileMode.Tile
        };

        Background = _gridBackground;
    }
}
