using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using FactoryPlanner.Sessions;
using System;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

internal sealed class PlanPreviewControl : Control {
    private const double FullNodeWidth = 56;
    private const double FullNodeHeight = 28;
    private const double CompactNodeWidth = 14;
    private const double CompactNodeHeight = 8;
    private const double PortRadius = 3.5;
    private const double GridSpacing = 14;
    private const double Zoom = 1.1;

    public static readonly StyledProperty<PlanPreview?> PreviewProperty =
        AvaloniaProperty.Register<PlanPreviewControl, PlanPreview?>(nameof(Preview));

    public static readonly StyledProperty<IBrush> NodeBrushProperty =
        AvaloniaProperty.Register<PlanPreviewControl, IBrush>(nameof(NodeBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush> NodeBorderBrushProperty =
        AvaloniaProperty.Register<PlanPreviewControl, IBrush>(nameof(NodeBorderBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush> WireBrushProperty =
        AvaloniaProperty.Register<PlanPreviewControl, IBrush>(nameof(WireBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush> GridBrushProperty =
        AvaloniaProperty.Register<PlanPreviewControl, IBrush>(nameof(GridBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush> LabelBrushProperty =
        AvaloniaProperty.Register<PlanPreviewControl, IBrush>(nameof(LabelBrush), Brushes.Transparent);

    public static readonly StyledProperty<bool> IsCompactProperty =
        AvaloniaProperty.Register<PlanPreviewControl, bool>(nameof(IsCompact));

    static PlanPreviewControl() {
        AffectsRender<PlanPreviewControl>(
            PreviewProperty,
            IsCompactProperty,
            NodeBrushProperty,
            NodeBorderBrushProperty,
            WireBrushProperty,
            GridBrushProperty,
            LabelBrushProperty
        );
    }

    public PlanPreviewControl() {
        ClipToBounds = true;
        IsHitTestVisible = false;
    }

    public PlanPreview? Preview {
        get => GetValue(PreviewProperty);
        set => SetValue(PreviewProperty, value);
    }

    public bool IsCompact {
        get => GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    public IBrush NodeBrush {
        get => GetValue(NodeBrushProperty);
        set => SetValue(NodeBrushProperty, value);
    }

    public IBrush NodeBorderBrush {
        get => GetValue(NodeBorderBrushProperty);
        set => SetValue(NodeBorderBrushProperty, value);
    }

    public IBrush GridBrush {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public IBrush LabelBrush {
        get => GetValue(LabelBrushProperty);
        set => SetValue(LabelBrushProperty, value);
    }

    public IBrush WireBrush {
        get => GetValue(WireBrushProperty);
        set => SetValue(WireBrushProperty, value);
    }

    public override void Render(DrawingContext context) {
        base.Render(context);

        if (!IsCompact) {
            for (var x = GridSpacing / 2; x < Bounds.Width; x += GridSpacing) {
                for (var y = GridSpacing / 2; y < Bounds.Height; y += GridSpacing) {
                    context.DrawRectangle(GridBrush, null, new Rect(x, y, 1.2, 1.2));
                }
            }
        }

        if (Preview is not { Nodes.Count: > 0 } preview) {
            return;
        }

        var nodeWidth = IsCompact ? CompactNodeWidth : FullNodeWidth;
        var nodeHeight = IsCompact ? CompactNodeHeight : FullNodeHeight;
        var minX = preview.Nodes.Min(node => node.X);
        var minY = preview.Nodes.Min(node => node.Y);
        var spanX = Math.Max(1, preview.Nodes.Max(node => node.X) - minX);
        var spanY = Math.Max(1, preview.Nodes.Max(node => node.Y) - minY);
        var availableWidth = Math.Max(1, Bounds.Width - nodeWidth);
        var availableHeight = Math.Max(1, Bounds.Height - nodeHeight);
        var scale = Math.Min(availableWidth / spanX, availableHeight / spanY) * (IsCompact ? 1 : Zoom);
        var offsetX = (Bounds.Width - nodeWidth - spanX * scale) / 2;
        var offsetY = (Bounds.Height - nodeHeight - spanY * scale) / 2;

        Rect NodeRect(PreviewNode node) => new(
            offsetX + (node.X - minX) * scale,
            offsetY + (node.Y - minY) * scale,
            nodeWidth,
            nodeHeight
        );

        var wirePen = new Pen(WireBrush, IsCompact ? 1 : 1.6);

        foreach (var connection in preview.Connections) {
            var from = NodeRect(preview.Nodes[connection.OutputNodeIndex]);
            var to = NodeRect(preview.Nodes[connection.InputNodeIndex]);
            var start = new Point(from.Right, from.Center.Y);
            var end = new Point(to.Left, to.Center.Y);
            var bend = Math.Max(12, Math.Abs(end.X - start.X) / 2);
            var geometry = new StreamGeometry();

            using (var geometryContext = geometry.Open()) {
                geometryContext.BeginFigure(start, false);
                geometryContext.CubicBezierTo(
                    new Point(start.X + bend, start.Y),
                    new Point(end.X - bend, end.Y),
                    end
                );
                geometryContext.EndFigure(false);
            }

            context.DrawGeometry(null, wirePen, geometry);
        }

        var nodePen = new Pen(NodeBorderBrush, IsCompact ? 1 : 1.5);

        foreach (var node in preview.Nodes) {
            var rect = NodeRect(node);
            var radius = IsCompact ? 2 : 5;
            context.DrawRectangle(NodeBrush, nodePen, rect, radius, radius);

            if (IsCompact) {
                continue;
            }

            context.DrawRectangle(LabelBrush, null, new Rect(rect.X + 10, rect.Y + 8, rect.Width * 0.5, 4), 2, 2);
            context.DrawRectangle(WireBrush, null, new Rect(rect.X + 10, rect.Y + 16, rect.Width * 0.35, 4), 2, 2);
            context.DrawEllipse(NodeBorderBrush, null, new Point(rect.Left, rect.Center.Y), PortRadius, PortRadius);
            context.DrawEllipse(NodeBorderBrush, null, new Point(rect.Right, rect.Center.Y), PortRadius, PortRadius);
        }
    }
}
