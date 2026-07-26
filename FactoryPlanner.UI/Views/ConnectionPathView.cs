using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using System;
using System.Collections.Generic;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal sealed class ConnectionPathView : Path {
    public ConnectionPathView() {
        ZIndex = -1;
        StrokeThickness = 1.5;
        StrokeLineCap = PenLineCap.Round;
        StrokeJoin = PenLineJoin.Round;
        Opacity = .9;
        ActualThemeVariantChanged += (_, _) => UpdateStroke();
    }

    public void Draw(Point start, Point end, ConnectionStyle style) {
        UpdateStroke();
        Data = style switch {
            ConnectionStyle.Orthogonal => CreateOrthogonalGeometry(start, end),
            ConnectionStyle.Curved => CreateCurvedGeometry(start, end),
            _ => throw new ArgumentOutOfRangeException(nameof(style), style, null)
        };
    }

    private void UpdateStroke() {
        if (this.TryFindResource("EditorConnectionBrush", ActualThemeVariant, out var resource) && resource is IBrush brush) {
            Stroke = brush;
        }
    }

    private static Geometry CreateCurvedGeometry(Point start, Point end) {
        var distance = Math.Abs(start.X - end.X);
        var extension = Math.Clamp(distance * ConnectionExtensionRatio, GridSpacing / 2, MaximumConnectionExtension);

        return new PathGeometry {
            Figures = [
                new PathFigure {
                    StartPoint = start,
                    IsClosed = false,
                    Segments = [
                        new BezierSegment {
                            Point1 = new Point(start.X + extension, start.Y),
                            Point2 = new Point(end.X - extension, end.Y),
                            Point3 = end
                        }
                    ]
                }
            ]
        };
    }

    private static Geometry CreateOrthogonalGeometry(Point start, Point end) {
        var horizontalDistance = end.X - start.X;
        var leadLength = horizontalDistance >= 0
            ? Math.Min(GridSpacing, horizontalDistance / 2)
            : GridSpacing;
        var startLead = new Point(start.X + leadLength, start.Y);
        var endLead = new Point(end.X - leadLength, end.Y);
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

        return CreateRoundedPolyline(points);
    }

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
