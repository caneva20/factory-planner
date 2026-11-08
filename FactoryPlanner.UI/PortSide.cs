using Avalonia;
using FactoryPlanner.Models;

namespace FactoryPlanner.UI;

internal enum PortSide {
    Left,
    Right,
    Top,
    Bottom
}

internal static class PortSideExtensions {
    public static Vector Outward(this PortSide side) => side switch {
        PortSide.Left => new Vector(-1, 0),
        PortSide.Right => new Vector(1, 0),
        PortSide.Top => new Vector(0, -1),
        _ => new Vector(0, 1)
    };

    public static PortSide Opposite(this PortSide side) => side switch {
        PortSide.Left => PortSide.Right,
        PortSide.Right => PortSide.Left,
        PortSide.Top => PortSide.Bottom,
        _ => PortSide.Top
    };

    public static PortSide InputSide(NodeOrientation orientation) => OutputSide(orientation).Opposite();

    public static PortSide OutputSide(NodeOrientation orientation) => orientation switch {
        NodeOrientation.Horizontal => PortSide.Right,
        NodeOrientation.Vertical => PortSide.Bottom,
        NodeOrientation.Left => PortSide.Left,
        NodeOrientation.Up => PortSide.Top,
        _ => throw new System.ArgumentOutOfRangeException(nameof(orientation))
    };
}
