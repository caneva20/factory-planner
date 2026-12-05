using Avalonia;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal static class NodeLayout {
    internal const double HorizontalPortWidth = GridSpacing * 5;
    internal const double HorizontalPortHeight = GridSpacing * 2;
    internal const double VerticalPortWidth = GridSpacing * 3;
    internal const double VerticalPortHeight = GridSpacing * 4;
    private const double BoundaryPortDepth = 26;
    private const double BoundaryPortBreadth = 32;
    private const double BoundaryPortOverlap = 1;
    private const double BoundaryPortExtension = BoundaryPortDepth - BoundaryPortOverlap;
    private const double Overlap = GridSpacing;

    public static Rect GetBodyBounds(Node node) {
        if (node is SupplyNode or TargetNode) {
            var side = node is SupplyNode ? PortSideExtensions.OutputSide(node.Orientation)
                : PortSideExtensions.InputSide(node.Orientation);
            return new Rect(side == PortSide.Left ? BoundaryPortExtension : 0,
                side == PortSide.Top ? BoundaryPortExtension : 0, GridSpacing * 7, GridSpacing * 4);
        }
        var vertical = node.Orientation is NodeOrientation.Vertical or NodeOrientation.Up;
        var count = Math.Max(node.InputPorts.Count, node.OutputPorts.Count);
        return new Rect(
            vertical ? 0 : HorizontalPortWidth - Overlap,
            vertical ? VerticalPortHeight - Overlap : 0,
            vertical ? Math.Max(GridSpacing * 9, count * GridSpacing * 4 + GridSpacing) : GridSpacing * 9,
            vertical ? GridSpacing * 8 : Math.Max(GridSpacing * (count == 2 ? 9 : 8), count * GridSpacing * 3 + GridSpacing));
    }

    public static Size GetSize(Node node) {
        var body = GetBodyBounds(node);
        if (node is SupplyNode or TargetNode) {
            var vertical = node.Orientation is NodeOrientation.Vertical or NodeOrientation.Up;
            return new Size(body.Width + (vertical ? 0 : BoundaryPortExtension),
                body.Height + (vertical ? BoundaryPortExtension : 0));
        }
        return new Size(body.Width + body.X * 2, body.Height + body.Y * 2);
    }

    public static Rect GetPortBounds(Node node, IPort port) {
        var (index, count, input) = port switch {
            IInputPort p => (node.InputPorts.IndexOf(p), node.InputPorts.Count, true),
            IOutputPort p => (node.OutputPorts.IndexOf(p), node.OutputPorts.Count, false),
            _ => (-1, 0, false)
        };
        if (index < 0) {
            throw new ArgumentException("The port does not belong to the node", nameof(port));
        }

        var side = input ? PortSideExtensions.InputSide(node.Orientation) : PortSideExtensions.OutputSide(node.Orientation);
        var vertical = side is PortSide.Top or PortSide.Bottom;
        var body = GetBodyBounds(node);
        if (node is SupplyNode or TargetNode) {
            var left = Math.Round(body.Center.X - BoundaryPortBreadth / 2);
            var top = body.Center.Y - BoundaryPortBreadth / 2;
            return side switch {
                PortSide.Left => new Rect(0, top, BoundaryPortDepth, BoundaryPortBreadth),
                PortSide.Right => new Rect(body.Right - BoundaryPortOverlap, top, BoundaryPortDepth, BoundaryPortBreadth),
                PortSide.Top => new Rect(left, 0, BoundaryPortBreadth, BoundaryPortDepth),
                _ => new Rect(left, body.Bottom - BoundaryPortOverlap, BoundaryPortBreadth, BoundaryPortDepth)
            };
        }
        var size = GetSize(node);
        var pitch = GridSpacing * (vertical ? 4 : 3);
        var breadth = vertical ? VerticalPortWidth : HorizontalPortHeight;
        var centeredStart = ((vertical ? body.Width : body.Height) - (count - 1) * pitch - breadth) / 2;
        var stackIndex = node.Mirrored ? count - 1 - index : index;
        var along = Math.Round(centeredStart / GridSpacing) * GridSpacing + stackIndex * pitch;
        return side switch {
            PortSide.Left => new Rect(0, body.Y + along, HorizontalPortWidth, HorizontalPortHeight),
            PortSide.Right => new Rect(size.Width - HorizontalPortWidth, body.Y + along, HorizontalPortWidth, HorizontalPortHeight),
            PortSide.Top => new Rect(body.X + along, 0, VerticalPortWidth, VerticalPortHeight),
            _ => new Rect(body.X + along, size.Height - VerticalPortHeight, VerticalPortWidth, VerticalPortHeight)
        };
    }

    public static Point GetPortAnchorOffset(Node node, IPort port) {
        var bounds = GetPortBounds(node, port);
        var side = port is IInputPort ? PortSideExtensions.InputSide(node.Orientation) : PortSideExtensions.OutputSide(node.Orientation);
        return side switch {
            PortSide.Left => new Point(bounds.Left, bounds.Center.Y),
            PortSide.Right => new Point(bounds.Right, bounds.Center.Y),
            PortSide.Top => new Point(bounds.Center.X, bounds.Top),
            _ => new Point(bounds.Center.X, bounds.Bottom)
        };
    }
}
