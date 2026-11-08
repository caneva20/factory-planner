using Avalonia;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal static class NodeLayout {
    internal const double HeaderHeight = 18d;
    internal const double FooterHeight = 22d;
    internal const double PortStripHeight = 36d;

    private const double HorizontalWidth = 150d;
    private const double MinimumBodyHeight = 60d;
    private const double VerticalMinimumWidth = 125d;
    private const double VerticalHeight = 175d;
    private const double PortPadding = 10d;
    private const double SlotPitch = NodePortView.SlotSize + NodePortView.SlotSpacing;
    private const double SlotCenter = NodePortView.SlotSize / 2;

    public static Size GetSize(Node node) {
        var span = GetPortSpan(Math.Max(node.InputPorts.Count, node.OutputPorts.Count));

        return node.Orientation == NodeOrientation.Horizontal
            ? new Size(HorizontalWidth, SnapToGrid(GetBodyHeight(span) + HeaderHeight + FooterHeight))
            : new Size(SnapToGrid(Math.Max(VerticalMinimumWidth, span + PortPadding * 2)), VerticalHeight);
    }

    private static double SnapToGrid(double length) => Math.Ceiling(length / GridSpacing) * GridSpacing;

    public static Point GetPortAnchorOffset(Node node, IPort port) {
        var (index, count, isInput) = port switch {
            IInputPort inputPort => (node.InputPorts.IndexOf(inputPort), node.InputPorts.Count, true),
            IOutputPort outputPort => (node.OutputPorts.IndexOf(outputPort), node.OutputPorts.Count, false),
            _ => (-1, 0, false)
        };

        if (index < 0) {
            throw new ArgumentException("The port does not belong to the node", nameof(port));
        }

        var size = GetSize(node);
        var span = GetPortSpan(count);
        var alongEdge = index * SlotPitch + SlotCenter;

        if (node.Orientation == NodeOrientation.Horizontal) {
            var bodyHeight = size.Height - HeaderHeight - FooterHeight;

            return new Point(isInput ? 0 : size.Width, HeaderHeight + (bodyHeight - span) / 2 + alongEdge);
        }

        return new Point((size.Width - span) / 2 + alongEdge, isInput ? 0 : size.Height);
    }

    private static double GetBodyHeight(double span) => Math.Max(MinimumBodyHeight, span + PortPadding);

    private static double GetPortSpan(int count) => count == 0 ? 0 : count * SlotPitch - NodePortView.SlotSpacing;
}
