using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using System.Linq;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal sealed class ConnectionPathView : Path {
    private const double ArrowHalfLength = 3d;
    private const double ArrowHalfWidth = 4d;
    private const double MinimumArrowedLength = 48d;

    private static readonly Color[] ItemPalette = [
        Color.FromRgb(0xE0, 0x83, 0x3A),
        Color.FromRgb(0x2B, 0xA4, 0x9A),
        Color.FromRgb(0x8B, 0x6F, 0xD6),
        Color.FromRgb(0xD4, 0x58, 0x7A),
        Color.FromRgb(0x7D, 0xAE, 0x2E),
        Color.FromRgb(0x3E, 0x8E, 0xDB),
        Color.FromRgb(0xD4, 0xA1, 0x2A),
        Color.FromRgb(0x2A, 0xA7, 0xC9)
    ];

    private string? _itemKey;

    public ConnectionPathView() {
        ZIndex = -1;
        StrokeThickness = 2.5;
        StrokeLineCap = PenLineCap.Round;
        StrokeJoin = PenLineJoin.Round;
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

        Data = AddDirectionArrow(route);
    }

    private void UpdateStroke() {
        if (_itemKey != null) {
            Stroke = new SolidColorBrush(GetItemColor(_itemKey));

            return;
        }

        if (this.TryFindResource("EditorConnectionBrush", ActualThemeVariant, out var resource) && resource is IBrush brush) {
            Stroke = brush;
        }
    }

    private static Color GetItemColor(string key) {
        var hash = 0;

        foreach (var character in key) {
            hash = (hash * 31 + character) & 0x7FFFFFFF;
        }

        return ItemPalette[hash % ItemPalette.Length];
    }

    private static Geometry AddDirectionArrow(Geometry route) {
        var length = route.ContourLength;

        if (length < MinimumArrowedLength
            || !route.TryGetPointAndTangentAtDistance(length / 2, out var middle, out var tangent)) {
            return route;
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

        return new GeometryGroup { Children = [route, arrow] };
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
