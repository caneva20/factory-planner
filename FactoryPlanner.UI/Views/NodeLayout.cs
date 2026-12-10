using Avalonia;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using System;
using System.Collections.Generic;
using System.Linq;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal static class NodeLayout {
    internal const double HorizontalPortWidth = GridSpacing * 5;
    internal const double HorizontalPortHeight = GridSpacing * 2;
    internal const double VerticalPortWidth = GridSpacing * 3;
    internal const double VerticalPortHeight = GridSpacing * 4;
    internal const double PowerPortWidth = GridSpacing * 4;
    internal const double PowerPortHeight = GridSpacing;
    private const double HeaderHeight = GridSpacing;
    private const double Overlap = GridSpacing;

    /// <summary>Whether the port is a half-height power port pinned below the header of a horizontal recipe node.</summary>
    internal static bool IsPinned(Node node, IPort port) =>
        node is RecipeNode && node.Orientation is NodeOrientation.Horizontal or NodeOrientation.Left
        && port is NodePort { PowerUnit: not null };

    private static int PinnedCount(Node node, IReadOnlyList<IPort> ports) => ports.Count(port => IsPinned(node, port));

    private static double PinnedExtent(int pinned) => pinned == 0 ? 0 : HeaderHeight + pinned * PowerPortHeight;

    /// <summary>The body height one side's ports need, with the pinned ports above the regular ones.</summary>
    private static double SideExtent(Node node, IReadOnlyList<IPort> ports) {
        var pinned = PinnedCount(node, ports);
        if (pinned == 0) return 0;
        var regular = ports.Count - pinned;
        return PinnedExtent(pinned) + (regular > 0 ? regular * GridSpacing * 3 : GridSpacing);
    }

    public static Rect GetBodyBounds(Node node) {
        if (node is SupplyNode or TargetNode) {
            var side = node is SupplyNode ? PortSideExtensions.OutputSide(node.Orientation)
                : PortSideExtensions.InputSide(node.Orientation);
            return new Rect(side == PortSide.Left ? HorizontalPortWidth - Overlap : 0,
                side == PortSide.Top ? VerticalPortHeight - Overlap : 0, GridSpacing * 7, GridSpacing * 4);
        }
        var vertical = node.Orientation is NodeOrientation.Vertical or NodeOrientation.Up;
        var count = Math.Max(node.InputPorts.Count - PinnedCount(node, node.InputPorts),
            node.OutputPorts.Count - PinnedCount(node, node.OutputPorts));
        return new Rect(
            vertical ? 0 : HorizontalPortWidth - Overlap,
            vertical ? VerticalPortHeight - Overlap : 0,
            vertical ? Math.Max(GridSpacing * 9, count * GridSpacing * 4 + GridSpacing) : GridSpacing * 9,
            vertical ? GridSpacing * 8 : new[] {
                GridSpacing * (count == 2 ? 9 : 8), count * GridSpacing * 3 + GridSpacing,
                SideExtent(node, node.InputPorts), SideExtent(node, node.OutputPorts)
            }.Max());
    }

    public static Size GetSize(Node node) {
        var body = GetBodyBounds(node);
        if (node is SupplyNode or TargetNode) {
            var vertical = node.Orientation is NodeOrientation.Vertical or NodeOrientation.Up;
            return new Size(body.Width + (vertical ? 0 : HorizontalPortWidth - Overlap),
                body.Height + (vertical ? VerticalPortHeight - Overlap : 0));
        }
        return new Size(body.Width + body.X * 2, body.Height + body.Y * 2);
    }

    public static Rect GetPortBounds(Node node, IPort port) {
        var (ports, input) = port switch {
            IInputPort => ((IReadOnlyList<IPort>)node.InputPorts, true),
            IOutputPort => (node.OutputPorts, false),
            _ => ([], false)
        };
        var position = ports.ToList().IndexOf(port);
        if (position < 0) {
            throw new ArgumentException("The port does not belong to the node", nameof(port));
        }

        var side = input ? PortSideExtensions.InputSide(node.Orientation) : PortSideExtensions.OutputSide(node.Orientation);
        var vertical = side is PortSide.Top or PortSide.Bottom;
        var body = GetBodyBounds(node);
        var size = GetSize(node);
        var pinned = IsPinned(node, port);
        var pinnedCount = PinnedCount(node, ports);
        var index = ports.Take(position).Count(other => IsPinned(node, other) == pinned);
        if (pinned) {
            var y = body.Y + HeaderHeight + index * PowerPortHeight;
            return side == PortSide.Left
                ? new Rect(HorizontalPortWidth - PowerPortWidth, y, PowerPortWidth, PowerPortHeight)
                : new Rect(size.Width - HorizontalPortWidth, y, PowerPortWidth, PowerPortHeight);
        }

        var count = ports.Count - pinnedCount;
        var pitch = GridSpacing * (vertical ? 4 : 3);
        var breadth = vertical ? VerticalPortWidth : HorizontalPortHeight;
        var centeredStart = ((vertical ? body.Width : body.Height) - (count - 1) * pitch - breadth) / 2;
        var stackIndex = node.Mirrored ? count - 1 - index : index;
        var start = Math.Round(centeredStart / GridSpacing) * GridSpacing;
        var along = (pinnedCount > 0 ? Math.Max(PinnedExtent(pinnedCount), start) : start) + stackIndex * pitch;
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
