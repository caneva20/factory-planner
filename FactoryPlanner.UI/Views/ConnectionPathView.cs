using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FactoryPlanner.UI.Routing;
using static FactoryPlanner.UI.EditorConstants;

namespace FactoryPlanner.UI.Views;

internal sealed class ConnectionPathView : Control {
    private const double ArrowHalfLength = 3d;
    private const double ArrowHalfWidth = 4d;
    private const double MinimumArrowedLength = 48d;

    private Color? _accent;
    private Geometry? _route;
    private Geometry? _arrow;
    private ISolidColorBrush _stroke = Brushes.Gray;
    private readonly List<Geometry> _legs = [];
    // Route points per leg, aligned with _legs: null marks curved legs, which still hit-test by walking
    // their geometry. Orthogonal legs hit-test these polylines directly.
    private readonly List<IReadOnlyList<Point>?> _legPoints = [];
    // Anchors of the last populated route; matching anchors and leg points let Draw skip identical redraws.
    private IReadOnlyList<Point> _anchors = [];
    // Per-leg memos aligned with the last populated legs: unchanged routing inputs skip the router call.
    private RouteLegCache?[] _legCaches = [];
    // Render pens, rebuilt only when the stroke or severity actually changes. Theme-invariant pens are static.
    private static readonly Pen UnderlayPen = new(new SolidColorBrush(Color.FromRgb(11, 16, 20)), 7);
    private static readonly Pen UnderlayInnerPen = new(new SolidColorBrush(Color.FromRgb(11, 16, 20)), 4);
    private static readonly DashStyle ConnectionDash = new([1d, 7d / 3], 0);
    // Baked into the pulse brush instead of pushed as an opacity layer, which costs an offscreen pass per wire.
    private const double PulseOpacity = .45;
    private Pen? _severityPen;
    private Pen _highlightPen = new(Brushes.Gray, 5);
    private Pen _pulsePen = new(Brushes.Gray, 1.5);
    private Pen _dashPen = new(Brushes.Gray, 3, ConnectionDash, PenLineCap.Round);
    private Pen _arrowPen = new(Brushes.Gray, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private Pen _previewRingPen = new(Brushes.Gray, 2);
    private bool _strokeDirty = true;
    public IReadOnlyList<Point> RoutingPoints { get; private set; } = [];
    public Point? InsertionPreview { get; private set; }
    public Point? IssueAnchor { get; private set; }
    internal FactoryPlanner.Calculation.PlanDiagnosticSeverity? IssueSeverity { get; private set; }

    internal void SetIssueSeverity(FactoryPlanner.Calculation.PlanDiagnosticSeverity? severity) {
        if (IssueSeverity == severity) return;
        IssueSeverity = severity;
        _severityPen = severity is { } value
            ? new Pen(new SolidColorBrush(Controls.CalculationIssueBadge.SeverityColor(value)), 7)
            : null;
        InvalidateVisual();
    }

    public void SetInsertionPreview(Point? point) {
        if (InsertionPreview == point) return;
        InsertionPreview = point;
        InvalidateVisual();
    }

    public bool IsHighlighted { get; private set; }

    public void SetHighlighted(bool isHighlighted) {
        if (IsHighlighted == isHighlighted) return;
        IsHighlighted = isHighlighted;
        Opacity = isHighlighted ? 1 : .9;
        InvalidateVisual();
    }

    public ConnectionPathView() {
        ZIndex = -1;
        IsHitTestVisible = false;
        Opacity = .9;
        ActualThemeVariantChanged += (_, _) => {
            _strokeDirty = true;
            UpdateStroke();
        };
    }

    public Color? Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            _strokeDirty = true;
            UpdateStroke();
        }
    }

    public void Draw(Point start, PortSide startSide, Point end, PortSide endSide, ConnectionStyle style,
        IReadOnlyList<Point>? waypoints = null, IReadOnlyList<Rect>? obstacles = null,
        IReadOnlyList<OccupiedRoute>? occupiedRoutes = null, object? net = null) {
        UpdateStroke();

        var startDirection = startSide.Outward();
        var endDirection = endSide.Outward();
        var anchors = new List<Point> { start };
        anchors.AddRange(waypoints ?? []);
        anchors.Add(end);

        // Polyline legs are a pure function of their route points, curved legs of their endpoints and
        // directions. Identical anchors and leg points therefore reproduce the drawn geometry exactly:
        // skip the rebuild and the invalidation, keeping RoutingPoints identity stable for callers that
        // hold a reference to it.
        var legPoints = new List<IReadOnlyList<Point>?>(anchors.Count - 1);
        var legCaches = anchors.Count - 1 == _legCaches.Length ? _legCaches : new RouteLegCache?[anchors.Count - 1];
        for (var i = 1; i < anchors.Count; i++) {
            var a = anchors[i - 1];
            var b = anchors[i];
            var direction = FlowVector(a, b);
            var outgoing = i == 1 ? startDirection : direction;
            var incoming = i == anchors.Count - 1 ? endDirection : -direction;
            legPoints.Add(ComputeLegPoints(a, b, outgoing, incoming, i == 1, i == anchors.Count - 1, style,
                obstacles, occupiedRoutes, net, legCaches[i - 1] ??= new RouteLegCache()));
        }
        _legCaches = legCaches;

        if (SamePoints(anchors, _anchors) && SameLegPoints(legPoints)) return;

        _anchors = anchors;
        _legs.Clear();
        _legPoints.Clear();
        var routingPoints = new List<Point>();
        for (var i = 1; i < anchors.Count; i++) {
            var points = legPoints[i - 1];
            _legPoints.Add(points);
            if (points is { } legRoute) {
                _legs.Add(CreateRoundedPolyline(legRoute));
                if (style == ConnectionStyle.AutoRoutedOrthogonal) routingPoints.AddRange(legRoute);
            } else {
                var a = anchors[i - 1];
                var b = anchors[i];
                var direction = FlowVector(a, b);
                var outgoing = i == 1 ? startDirection : direction;
                var incoming = i == anchors.Count - 1 ? endDirection : -direction;
                _legs.Add(CreateCurvedGeometry(a, outgoing, b, incoming));
            }
        }
        RoutingPoints = routingPoints;
        PublishRoute();
    }

    /// <summary>Replaces the drawn route of a single-leg wire without changing <see cref="RoutingPoints"/>.</summary>
    public void DrawBundled(IReadOnlyList<Point> points) {
        _legs.Clear();
        _legPoints.Clear();
        _legs.Add(CreateRoundedPolyline(points));
        _legPoints.Add(points);
        PublishRoute();
    }

    /// <summary>Route points of one leg, or null for curved legs whose geometry follows the endpoints.</summary>
    private IReadOnlyList<Point>? ComputeLegPoints(Point a, Point b, Vector outgoing, Vector incoming,
        bool isFirst, bool isLast, ConnectionStyle style, IReadOnlyList<Rect>? obstacles,
        IReadOnlyList<OccupiedRoute>? occupiedRoutes, object? net, RouteLegCache cache) {
        switch (style) {
            case ConnectionStyle.AutoRoutedOrthogonal:
                return RoutedLegPoints(a, b, outgoing, incoming, isFirst, isLast, cache, obstacles, occupiedRoutes, net);
            case ConnectionStyle.Orthogonal:
                return CreateOrthogonalPoints(a, outgoing, b, incoming);
            case ConnectionStyle.Curved:
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(style), style, null);
        }
    }

    private IReadOnlyList<Point> RoutedLegPoints(Point a, Point b, Vector outgoing, Vector incoming,
        bool isFirst, bool isLast, RouteLegCache cache, IReadOnlyList<Rect>? obstacles,
        IReadOnlyList<OccupiedRoute>? occupiedRoutes, object? net) {
        var leadStart = isFirst ? a + outgoing * GridSpacing : a;
        var leadEnd = isLast ? b + incoming * GridSpacing : b;
        // Matching leg inputs plus an unchanged windowed dependency set reproduce the stored segment
        // exactly, so the router call (and its per-leg grid build) is skipped for this leg.
        if (cache.Reuse(a, b, outgoing, incoming, isFirst, isLast, net, obstacles ?? [], occupiedRoutes ?? [])) {
            return cache.Compose(a, b);
        }
        var routeStarted = Stopwatch.GetTimestamp();
        var routed = OrthogonalRouter.Route(
            new RouteRequest(leadStart, leadEnd, net,
                isFirst ? AxisOf(outgoing) : null,
                isLast ? AxisOf(incoming) : null),
            obstacles ?? [], occupiedRoutes ?? []);
        RoutingPerf.RecordRouter((Stopwatch.GetTimestamp() - routeStarted) * 1_000_000 / Stopwatch.Frequency);
        cache.Store(a, b, outgoing, incoming, isFirst, isLast, net, routed, obstacles ?? [], occupiedRoutes ?? []);
        var points = new List<Point> { a };
        points.AddRange(routed.Points);
        points.Add(b);
        return points;
    }

    private static Vector FlowVector(Point a, Point b) {
        return Math.Abs(b.X - a.X) >= Math.Abs(b.Y - a.Y)
            ? new Vector(b.X >= a.X ? 1 : -1, 0)
            : new Vector(0, b.Y >= a.Y ? 1 : -1);
    }

    private bool SameLegPoints(List<IReadOnlyList<Point>?> legPoints) {
        if (legPoints.Count != _legPoints.Count) return false;
        for (var leg = 0; leg < legPoints.Count; leg++) {
            if (!SamePoints(legPoints[leg], _legPoints[leg])) return false;
        }
        return true;
    }

    private static bool SamePoints(IReadOnlyList<Point>? left, IReadOnlyList<Point>? right) {
        if (left == right) return true;
        if (left == null || right == null || left.Count != right.Count) return false;
        for (var index = 0; index < left.Count; index++) {
            if (left[index] != right[index]) return false;
        }
        return true;
    }

    private static RouteAxis AxisOf(Vector direction) => direction.Y != 0 ? RouteAxis.Vertical : RouteAxis.Horizontal;

    private void PublishRoute() {
        var route = new PathGeometry { Figures = [] };
        foreach (var leg in _legs.Cast<PathGeometry>()) {
            foreach (var figure in leg.Figures!) route.Figures.Add(figure);
        }

        _route = route;
        var length = route.ContourLength;
        IssueAnchor = route.TryGetPointAtDistance(length / 2, out var midpoint) ? midpoint : null;
        _arrow = CreateDirectionArrow(route, length);
        InvalidateMeasure();
        InvalidateVisual();
    }

    public (int Leg, double Distance, Point Point)? HitTestRoute(Point position, double tolerance) {
        (int Leg, double Distance, Point Point)? hit = null;
        for (var leg = 0; leg < _legs.Count; leg++) {
            if (_legPoints[leg] is { } points) {
                var found = RouteHitTester.FindNearest(points, position, tolerance);
                if (found is { } candidate && (hit == null || candidate.Distance < hit.Value.Distance)) {
                    hit = (leg, candidate.Distance, candidate.Point);
                }
                continue;
            }

            var walked = WalkGeometry(_legs[leg], position, tolerance);
            if (walked is { } walkedHit && (hit == null || walkedHit.Distance < hit.Value.Distance)) {
                hit = (leg, walkedHit.Distance, walkedHit.Point);
            }
        }
        return hit;
    }

    private static (double Distance, Point Point)? WalkGeometry(Geometry geometry, Point position,
        double tolerance) {
        (double Distance, Point Point)? hit = null;
        var length = geometry.ContourLength;
        var steps = Math.Clamp((int)Math.Ceiling(length / Math.Max(2, tolerance / 2)), 1, 8192);
        Point? previous = null;
        for (var step = 0; step <= steps; step++) {
            if (!geometry.TryGetPointAtDistance(length * step / steps, out var point)) continue;
            var nearest = point;
            if (previous is { } from) {
                var delta = point - from;
                var squaredLength = delta.X * delta.X + delta.Y * delta.Y;
                if (squaredLength > 0) {
                    var offset = position - from;
                    var fraction = Math.Clamp((offset.X * delta.X + offset.Y * delta.Y) / squaredLength, 0, 1);
                    nearest = from + delta * fraction;
                }
            }
            previous = point;
            var distance = Distance(nearest, position);
            if (distance <= tolerance && (hit == null || distance < hit.Value.Distance)) hit = (distance, nearest);
        }
        return hit;
    }

    public override void Render(DrawingContext context) {
        if (_route == null) {
            return;
        }
        context.DrawGeometry(null, UnderlayPen, _route);
        if (_severityPen is { } severityPen) {
            context.DrawGeometry(null, severityPen, _route);
            context.DrawGeometry(null, UnderlayInnerPen, _route);
        }
        if (InsertionPreview != null || IsHighlighted) {
            context.DrawGeometry(null, _highlightPen, _route);
        }
        context.DrawGeometry(null, _pulsePen, _route);
        context.DrawGeometry(null, _dashPen, _route);
        if (_arrow != null) {
            context.DrawGeometry(null, _arrowPen, _arrow);
        }
        if (InsertionPreview is { } preview)
            context.DrawEllipse(Brushes.White, _previewRingPen, preview, 6, 6);
    }

    protected override Size MeasureOverride(Size availableSize) => _route is { } route
        ? new Size(Math.Max(0, route.Bounds.Right + 4), Math.Max(0, route.Bounds.Bottom + 4))
        : default;

    private void UpdateStroke() {
        var strokeStarted = Stopwatch.GetTimestamp();
        try {
            if (!_strokeDirty) return;
            _strokeDirty = false;
            if (_accent is { } accent) {
                _stroke = new SolidColorBrush(accent);
            } else if (this.TryFindResource("EditorConnectionBrush", ActualThemeVariant, out var resource) && resource is ISolidColorBrush brush) {
                _stroke = brush;
            }
            _highlightPen = new Pen(_stroke, 5);
            _pulsePen = new Pen(new ImmutableSolidColorBrush(_stroke.Color, _stroke.Opacity * PulseOpacity), 1.5);
            _dashPen = new Pen(_stroke, 3, ConnectionDash, PenLineCap.Round);
            _arrowPen = new Pen(_stroke, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            _previewRingPen = new Pen(_stroke, 2);
            InvalidateVisual();
        } finally {
            RoutingPerf.RecordStroke((Stopwatch.GetTimestamp() - strokeStarted) * 1_000_000 / Stopwatch.Frequency);
        }
    }

    private static Geometry? CreateDirectionArrow(Geometry route, double length) {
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

    private static IReadOnlyList<Point> CreateOrthogonalPoints(Point start, Vector startDirection, Point end,
        Vector endDirection) {
        var isStartVertical = startDirection.Y != 0;
        var isEndVertical = endDirection.Y != 0;

        if (isStartVertical && isEndVertical && startDirection == -endDirection) {
            // Route as a horizontal flow in the transposed plane. Down-to-top wires become right-to-left.
            return CreateOpposedFlowPoints(Transpose(start), Transpose(end), startDirection.Y > 0)
                .Select(Transpose).ToList();
        }

        if (!isStartVertical && !isEndVertical && startDirection == -endDirection) {
            return CreateOpposedFlowPoints(start, end, startDirection.X > 0);
        }

        var startLead = start + startDirection * GridSpacing;
        var endLead = end + endDirection * GridSpacing;
        var corner = isStartVertical ? new Point(endLead.X, startLead.Y) : new Point(startLead.X, endLead.Y);

        return [start, startLead, corner, endLead, end];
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
        ) < .001 && (second.X - first.X) * (third.X - second.X)
            + (second.Y - first.Y) * (third.Y - second.Y) >= 0;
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
