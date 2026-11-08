using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal sealed class ConnectionPathView : Control {
    private const double ArrowHalfLength = 3d;
    private const double ArrowHalfWidth = 4d;
    private const double MinimumArrowedLength = 48d;

    private string? _itemKey;
    private Geometry? _route;
    private Geometry? _arrow;
    private IBrush _stroke = Brushes.Gray;

    public ConnectionPathView() {
        ZIndex = -1;
        IsHitTestVisible = false;
        Opacity = .9;
        ActualThemeVariantChanged += (_, _) => UpdateStroke();
    }

    public string? ItemKey
    {
        get => _itemKey;
        set
        {
            _itemKey = value;
            UpdateStroke();
        }
    }

    public void Draw(Point start, PortSide startSide, Point end, PortSide endSide, ConnectionStyle style) {
        UpdateStroke();

        var startDirection = startSide.Outward();
        var endDirection = endSide.Outward();
        var route = style switch {
            ConnectionStyle.Orthogonal => CreateOrthogonalGeometry(start, startDirection, end, endDirection),
            ConnectionStyle.Curved => CreateCurvedGeometry(start, startDirection, end, endDirection),
            _ => throw new ArgumentOutOfRangeException(nameof(style), style, null)
        };

        _route = route;
        _arrow = CreateDirectionArrow(route);
        InvalidateMeasure();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context) {
        if (_route == null) {
            return;
        }
        context.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromRgb(11, 16, 20)), 7), _route);
        using (context.PushOpacity(.45)) {
            context.DrawGeometry(null, new Pen(_stroke, 1.5), _route);
        }
        context.DrawGeometry(null, new Pen(_stroke, 3, new DashStyle([1d, 7d / 3], 0), PenLineCap.Round), _route);
        if (_arrow != null) {
            context.DrawGeometry(null, new Pen(_stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), _arrow);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => _route is { } route
        ? new Size(Math.Max(0, route.Bounds.Right + 4), Math.Max(0, route.Bounds.Bottom + 4))
        : default;

    private void UpdateStroke() {
        if (_itemKey != null) {
            _stroke = new SolidColorBrush(ItemColors.ForKey(_itemKey));
        } else if (this.TryFindResource("EditorConnectionBrush", ActualThemeVariant, out var resource) && resource is IBrush brush) {
            _stroke = brush;
        }
        InvalidateVisual();
    }

    private static Geometry? CreateDirectionArrow(Geometry route) {
        var length = route.ContourLength;

        if (length < MinimumArrowedLength
            || !route.TryGetPointAndTangentAtDistance(length / 2, out var middle, out var tangent)) {
            return null;
        }

        var normal = new Vector(-tangent.Y, tangent.X);
        var tip = middle + tangent * ArrowHalfLength;
        var tail = middle - tangent * ArrowHalfLength;

        var arrow = new PathGeometry {
            Figures = [
                new PathFigure {
                    StartPoint = tail + normal * ArrowHalfWidth,
                    IsClosed = false,
                    Segments = [
                        new LineSegment { Point = tip },
                        new LineSegment { Point = tail - normal * ArrowHalfWidth }
                    ]
                }
            ]
        };

        return arrow;
    }

    private static Geometry CreateCurvedGeometry(Point start, Vector startDirection, Point end, Vector endDirection) {
        var distance = startDirection.X != 0 ? Math.Abs(start.X - end.X) : Math.Abs(start.Y - end.Y);
        var extension = Math.Clamp(distance * ConnectionExtensionRatio, GridSpacing / 2, MaximumConnectionExtension);

        return new PathGeometry {
            Figures = [
                new PathFigure {
                    StartPoint = start,
                    IsClosed = false,
                    Segments = [
                        new BezierSegment {
                            Point1 = start + startDirection * extension,
                            Point2 = end + endDirection * extension,
                            Point3 = end
                        }
                    ]
                }
            ]
        };
    }

    private static Geometry CreateOrthogonalGeometry(Point start, Vector startDirection, Point end, Vector endDirection) {
        var isStartVertical = startDirection.Y != 0;
        var isEndVertical = endDirection.Y != 0;

        if (isStartVertical && isEndVertical) {
            // Route as a horizontal flow in the transposed plane. Down-to-top wires become right-to-left.
            var transposed = CreateOpposedFlowPoints(Transpose(start), Transpose(end), startDirection.Y > 0);

            return CreateRoundedPolyline(transposed.Select(Transpose));
        }

        if (!isStartVertical && !isEndVertical) {
            return CreateRoundedPolyline(CreateOpposedFlowPoints(start, end, startDirection.X > 0));
        }

        var startLead = start + startDirection * GridSpacing;
        var endLead = end + endDirection * GridSpacing;
        var corner = isStartVertical ? new Point(endLead.X, startLead.Y) : new Point(startLead.X, endLead.Y);

        return CreateRoundedPolyline([start, startLead, corner, endLead, end]);
    }

    private static List<Point> CreateOpposedFlowPoints(Point start, Point end, bool flowsForward) {
        var sign = flowsForward ? 1d : -1d;
        var horizontalDistance = (end.X - start.X) * sign;
        var leadLength = horizontalDistance >= 0
            ? Math.Min(GridSpacing, horizontalDistance / 2)
            : GridSpacing;
        var startLead = new Point(start.X + leadLength * sign, start.Y);
        var endLead = new Point(end.X - leadLength * sign, end.Y);
        var points = new List<Point> { start, startLead };

        if (horizontalDistance >= 0) {
            var middleX = (startLead.X + endLead.X) / 2;
            points.Add(new Point(middleX, start.Y));
            points.Add(new Point(middleX, end.Y));
        } else {
            var middleY = (start.Y + end.Y) / 2;

            if (Math.Abs(start.Y - end.Y) < GridSpacing * 2) {
                middleY = Math.Min(start.Y, end.Y) - GridSpacing * 2;
            }

            points.Add(new Point(startLead.X, middleY));
            points.Add(new Point(endLead.X, middleY));
        }

        points.Add(endLead);
        points.Add(end);

        return points;
    }

    private static Point Transpose(Point point) => new(point.Y, point.X);

    private static Geometry CreateRoundedPolyline(IEnumerable<Point> points) {
        var simplified = new List<Point>();

        foreach (var point in points) {
            if (simplified.Count > 0 && simplified[^1] == point) {
                continue;
            }

            if (simplified.Count > 1 && AreCollinear(simplified[^2], simplified[^1], point)) {
                simplified[^1] = point;
            } else {
                simplified.Add(point);
            }
        }

        var figure = new PathFigure { StartPoint = simplified[0], IsClosed = false, Segments = [] };

        for (var index = 1; index < simplified.Count - 1; index++) {
            var previous = simplified[index - 1];
            var corner = simplified[index];
            var next = simplified[index + 1];
            var radius = Math.Min(
                GridSpacing * .35,
                Math.Min(Distance(previous, corner), Distance(corner, next)) / 2
            );

            figure.Segments.Add(new LineSegment { Point = MoveTowards(corner, previous, radius) });
            figure.Segments.Add(new QuadraticBezierSegment {
                Point1 = corner,
                Point2 = MoveTowards(corner, next, radius)
            });
        }

        figure.Segments.Add(new LineSegment { Point = simplified[^1] });

        return new PathGeometry { Figures = [figure] };
    }

    private static bool AreCollinear(Point first, Point second, Point third) {
        return Math.Abs(
            (second.X - first.X) * (third.Y - second.Y)
            - (second.Y - first.Y) * (third.X - second.X)
        ) < .001;
    }

    private static double Distance(Point first, Point second) {
        return Math.Sqrt(Math.Pow(second.X - first.X, 2) + Math.Pow(second.Y - first.Y, 2));
    }

    private static Point MoveTowards(Point from, Point to, double distance) {
        var length = Distance(from, to);

        return new Point(
            from.X + (to.X - from.X) * distance / length,
            from.Y + (to.Y - from.Y) * distance / length
        );
    }
}
