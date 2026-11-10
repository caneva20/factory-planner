using Avalonia;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Routing;

internal sealed record OrthogonalRoute(IReadOnlyList<Point> Points, bool UsedFallback);

internal enum RouteAxis {
    Horizontal,
    Vertical
}

/// <param name="Net">Wires with the same non-null net are siblings: they may share and follow each other.</param>
/// <param name="StartAxis">Axis the wire leaves its start port on, so an immediate turn costs extra.</param>
/// <param name="EndAxis">Axis the wire must arrive on at its end port.</param>
internal sealed record RouteRequest(Point Start, Point End, object? Net = null,
    RouteAxis? StartAxis = null, RouteAxis? EndAxis = null);

/// <summary>A net whose wires should run on one shared lane instead of neighbouring lanes.</summary>
internal sealed record TrunkNet(object Port);

internal sealed record OccupiedRoute(IReadOnlyList<Point> Points, object? Net = null) {
    // Cached once per entry so the windowed prefilter never re-derives it from the points per call.
    public Rect Bounds { get; } = OrthogonalRouter.Bounds(Points);
}

internal static class OrthogonalRouter {
    private const double LaneSpacing = EditorConstants.GridSpacing;
    private const int MaximumGridPoints = 24000;
    private const int MaximumExpansions = 72000;
    private const int MaximumInputEntries = 8192;

    private const double TurnPenalty = 20;
    private const double CrossingPenalty = 3 * LaneSpacing;
    private const double SiblingCrossingPenalty = LaneSpacing;
    private const double ForeignOverlapPenalty = 8;
    private const double ForeignAdjacentPenalty = .25;
    private const double ClearancePenalty = .3;
    private const double SiblingDiscount = .3;
    private const double TrunkDiscount = .8;
    // Lines this close draw as one wire, so they count as the same lane.
    private const double SameLineTolerance = 6;
    private const double WindowMargin = 6 * LaneSpacing;

    // Redraws serialize on one thread, and a Route runs its windowed and full attempts back to back, so
    // scratch buffers pool per thread and every use clears exactly what it fills.
    [ThreadStatic] private static Workspace? _workspace;

    private static Workspace Rent() => _workspace ??= new Workspace();

    private static T[] Cover<T>(ref T[] array, int minimum) {
        if (array.Length >= minimum) return array;
        array = new T[Math.Max(minimum, array.Length * 2)];
        return array;
    }

    private sealed class Workspace {
        public double[] Costs = [];
        public int[] Parents = [];
        public readonly PriorityQueue<(int State, double Cost), (double Cost, int Order)> Queue = new();
        public readonly TableBuffers Horizontal = new();
        public readonly TableBuffers Vertical = new();
    }

    private sealed class TableBuffers {
        public double[] Extra = [];
        public double[] Shared = [];
        public double[] Adjacent = [];
        public bool[] Blocked = [];
        public bool[] RelaxForward = [];
        public bool[] RelaxBackward = [];
        public bool[] OnLattice = [];
    }

    public static OrthogonalRoute Route(Point start, Point end, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<IReadOnlyList<Point>> occupiedRoutes) =>
        Route(new RouteRequest(start, end), obstacles,
            occupiedRoutes.Select(points => new OccupiedRoute(points)).ToArray());

    // Most wires only interact with what lies near them, so search a window around the endpoints first.
    // Everything outside it is ignored. If the window has no route, search with everything.
    public static OrthogonalRoute Route(RouteRequest request, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        var window = new Rect(request.Start, request.End).Normalize().Inflate(WindowMargin);
        var obstacleScratch = new Rect[obstacles.Count];
        var obstacleCount = 0;
        for (var index = 0; index < obstacles.Count; index++) {
            var rect = obstacles[index];
            if (rect.Intersects(window) || rect.Contains(request.Start) || rect.Contains(request.End)) {
                obstacleScratch[obstacleCount++] = rect;
            }
        }
        var routeScratch = new OccupiedRoute[occupiedRoutes.Count];
        var routeCount = 0;
        for (var index = 0; index < occupiedRoutes.Count; index++) {
            if (!occupiedRoutes[index].Bounds.Intersects(window)) continue;
            routeScratch[routeCount++] = occupiedRoutes[index];
        }
        if (obstacleCount == obstacles.Count && routeCount == occupiedRoutes.Count) {
            return RouteWithin(request, obstacles, occupiedRoutes);
        }
        var windowed = RouteWithin(request, new ArraySegment<Rect>(obstacleScratch, 0, obstacleCount),
            new ArraySegment<OccupiedRoute>(routeScratch, 0, routeCount));
        return windowed.UsedFallback ? RouteWithin(request, obstacles, occupiedRoutes) : windowed;
    }

    internal static Rect Bounds(IReadOnlyList<Point> points) {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var point in points) {
            left = Math.Min(left, point.X);
            right = Math.Max(right, point.X);
            top = Math.Min(top, point.Y);
            bottom = Math.Max(bottom, point.Y);
        }
        return new Rect(left, top, right - left, bottom - top);
    }

    private static OrthogonalRoute RouteWithin(RouteRequest request, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        var (start, end, net, startAxis, endAxis) = request;
        if (start == end) return new OrthogonalRoute([start], false);

        long inputEntries = (long)obstacles.Count + occupiedRoutes.Count;
        if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        foreach (var route in occupiedRoutes) {
            inputEntries += route.Points.Count;
            if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        }
        var xs = new List<double>(256) { start.X, end.X };
        var ys = new List<double>(256) { start.Y, end.Y };
        AddLanes(xs, start.X);
        AddLanes(xs, end.X);
        AddLanes(ys, start.Y);
        AddLanes(ys, end.Y);
        foreach (var obstacle in obstacles) {
            xs.Add(GridFloor(obstacle.Left));
            xs.Add(GridCeiling(obstacle.Right));
            ys.Add(GridFloor(obstacle.Top));
            ys.Add(GridCeiling(obstacle.Bottom));
        }
        foreach (var route in occupiedRoutes) {
            foreach (var point in route.Points) {
                AddLanes(xs, point.X);
                AddLanes(ys, point.Y);
            }
        }

        var x = SortedDistinct(xs);
        var y = SortedDistinct(ys);
        if ((long)x.Length * y.Length > MaximumGridPoints) return Fallback(start, end);

        var buffers = Rent();
        var startConnector = ConnectorBounds(start, obstacles);
        var endConnector = ConnectorBounds(end, obstacles);
        var startIndex = Array.BinarySearch(y, start.Y) * x.Length + Array.BinarySearch(x, start.X);
        var endIndex = Array.BinarySearch(y, end.Y) * x.Length + Array.BinarySearch(x, end.X);
        var initial = startIndex * 3 + (startAxis is { } axis ? (int)axis : 2);
        // Sharing and neighbouring a sibling's lane lowers the cost per pixel, so the heuristic must shrink with it.
        var heuristicWeight = net != null && occupiedRoutes.Any(route => Equals(route.Net, net))
            ? 1 - (net is TrunkNet ? TrunkDiscount : SiblingDiscount * 1.5) : 1;
        var width = x.Length;
        var height = y.Length;
        var horizontal = new EdgeTable(x, y, RouteAxis.Horizontal, buffers.Horizontal);
        var vertical = new EdgeTable(y, x, RouteAxis.Vertical, buffers.Vertical);
        var siblingMode = net is TrunkNet ? SiblingMode.Trunk : SiblingMode.Parallel;
        foreach (var rect in obstacles) {
            horizontal.AddObstacle(rect.Left, rect.Right, rect.Top, rect.Bottom);
            vertical.AddObstacle(rect.Top, rect.Bottom, rect.Left, rect.Right);
        }
        foreach (var route in occupiedRoutes) {
            var sibling = net != null && Equals(net, route.Net);
            for (var i = 1; i < route.Points.Count; i++) {
                var c = route.Points[i - 1];
                var d = route.Points[i];
                if (c == d) continue;
                if (c.Y == d.Y) AddSegment(horizontal, vertical, c.X, d.X, c.Y, sibling);
                else AddSegment(vertical, horizontal, c.Y, d.Y, c.X, sibling);
            }
        }
        horizontal.Finish(siblingMode);
        vertical.Finish(siblingMode);
        horizontal.FoldAnchorRelaxation(obstacles, start, end);
        vertical.FoldAnchorRelaxation(obstacles, start, end);
        horizontal.FoldOnLattice(start, end);
        vertical.FoldOnLattice(start, end);

        var stateCount = width * height * 3;
        var costs = Cover(ref buffers.Costs, stateCount);
        Array.Fill(costs, double.PositiveInfinity, 0, stateCount);
        var parents = Cover(ref buffers.Parents, stateCount);
        Array.Fill(parents, -1, 0, stateCount);
        costs[initial] = 0;
        var queue = buffers.Queue;
        queue.Clear();
        var order = 0;
        queue.Enqueue((initial, 0), (Distance(start, end) * heuristicWeight, order++));
        var expansions = 0;

        while (queue.TryDequeue(out var entry, out _) && expansions++ < MaximumExpansions) {
            if (entry.Cost != costs[entry.State]) continue;
            var index = entry.State / 3;
            var column = index % width;
            var row = index / width;
            var point = new Point(x[column], y[row]);
            if (index == endIndex) {
                var points = new List<Point>();
                var walk = entry.State;
                while (walk >= 0) {
                    var node = walk / 3;
                    points.Add(new Point(x[node % width], y[node / width]));
                    walk = parents[walk];
                }
                points.Reverse();
                return new OrthogonalRoute(Simplify(points), false);
            }

            // A turn next to either port is worse than one in open space: ports want a straight stub.
            var portTurnPenalty = Distance(point, start) <= LaneSpacing
                || Distance(point, end) <= LaneSpacing ? TurnPenalty * 2 : TurnPenalty;

            Visit(column - 1, row, 0);
            Visit(column + 1, row, 0);
            Visit(column, row - 1, 1);
            Visit(column, row + 1, 1);

            void Visit(int nextColumn, int nextRow, int direction) {
                if (nextColumn < 0 || nextColumn >= width || nextRow < 0 || nextRow >= height) return;
                var next = new Point(x[nextColumn], y[nextRow]);
                var table = direction == 0 ? horizontal : vertical;
                // On-lattice lines answer the gate directly; on any other line only an anchor
                // connector's hairline segment may admit the move, so those predicates still run.
                if (!table.OnLattice[direction == 0 ? row : column]
                    && !IsAnchorConnector(point, next, start, startConnector)
                    && !IsAnchorConnector(point, next, end, endConnector)) return;
                var edge = direction == 0
                    ? table.Index(row, Math.Min(column, nextColumn))
                    : table.Index(column, Math.Min(row, nextRow));
                // Interior edges open only where a port's straight lead-out crosses them; directions
                // differ because leaving a start anchor moves outward, entering an end one inward.
                if (table.Blocked[edge]) {
                    var rising = nextRow > row || nextColumn > column;
                    if (!(rising ? table.RelaxForward[edge] : table.RelaxBackward[edge])) return;
                }

                var nextIndex = nextRow * width + nextColumn;
                var nextState = nextIndex * 3 + direction;
                // Travel is axis-aligned on the lattice, so the step's Manhattan distance is one leg;
                // the other is zero exactly, keeping the sum bit-identical to Distance(point, next).
                var step = direction == 0
                    ? Math.Abs(x[nextColumn] - x[column])
                    : Math.Abs(y[nextRow] - y[row]);
                var cost = entry.Cost + step
                    + TurnCost(entry.State % 3, direction)
                    + (nextIndex == endIndex && endAxis is { } arrival && (int)arrival != direction
                        ? TurnPenalty : 0)
                    + table.Extra[edge];
                if (costs[nextState] <= cost) return;
                costs[nextState] = cost;
                parents[nextState] = entry.State;
                queue.Enqueue((nextState, cost), (cost + Distance(next, end) * heuristicWeight, order++));
            }

            // A turn next to either port is worse than one in open space: ports want a straight stub.
            // The visited node is shared by all four visits of a pop, so the adjacency test is hoisted.
            double TurnCost(int from, int to) => from == 2 || from == to ? 0 : portTurnPenalty;
        }

        return Fallback(start, end);
    }

    // A segment affects the edges on its own line, the edges on the lines one lane either side, and the
    // perpendicular edges it crosses. `along` holds edges parallel to the segment.
    private static void AddSegment(EdgeTable along, EdgeTable across, double from, double to, double line,
        bool sibling) {
        var low = Math.Min(from, to);
        var high = Math.Max(from, to);
        along.AddParallel(low, high, line, sibling);
        across.AddCrossing(line, low, high, sibling);
    }

    private enum SiblingMode {
        Parallel,
        Trunk
    }

    /// <summary>
    /// Per-edge costs of one grid direction, filled once per route so each search step is a lookup.
    /// `Positions` are the coordinates along the edges, `Lines` the coordinates they sit on.
    /// </summary>
    private sealed class EdgeTable {
        private readonly double[] _positions;
        private readonly double[] _lines;
        private readonly double[] _shared;
        private readonly double[] _adjacent;
        private readonly RouteAxis _axis;
        private readonly int _stride;

        // Per-edge slots in use this attempt; the pooled arrays may be longer, so loops bound on Count.
        public int Count { get; }

        public EdgeTable(double[] positions, double[] lines, RouteAxis axis, TableBuffers buffers) {
            _positions = positions;
            _lines = lines;
            _axis = axis;
            _stride = positions.Length - 1;
            Count = Math.Max(0, _stride) * lines.Length;
            var count = Count;
            Blocked = Cover(ref buffers.Blocked, count);
            RelaxForward = Cover(ref buffers.RelaxForward, count);
            RelaxBackward = Cover(ref buffers.RelaxBackward, count);
            OnLattice = Cover(ref buffers.OnLattice, lines.Length);
            Extra = Cover(ref buffers.Extra, count);
            _shared = Cover(ref buffers.Shared, count);
            _adjacent = Cover(ref buffers.Adjacent, count);
            Array.Clear(Blocked, 0, count);
            Array.Clear(RelaxForward, 0, count);
            Array.Clear(RelaxBackward, 0, count);
            Array.Clear(Extra, 0, count);
            Array.Clear(_shared, 0, count);
            Array.Clear(_adjacent, 0, count);
        }

        public bool[] Blocked { get; }
        public bool[] RelaxForward { get; }
        public bool[] RelaxBackward { get; }
        public bool[] OnLattice { get; }
        public double[] Extra { get; }

        public int Index(int line, int position) => line * _stride + position;

        // Blocks edges through the rectangle's interior and charges those that hug one of its sides.
        public void AddObstacle(double alongLow, double alongHigh, double lineLow, double lineHigh) {
            Range(alongLow, alongHigh, out var first, out var end);
            for (var line = UpperBound(_lines, lineLow); line < LowerBound(_lines, lineHigh); line++) {
                for (var edge = first; edge < end; edge++) Blocked[Index(line, edge)] = true;
            }
            AddClearance(UpperBound(_lines, lineLow - LaneSpacing), UpperBound(_lines, lineLow), alongLow, alongHigh);
            AddClearance(LowerBound(_lines, lineHigh), LowerBound(_lines, lineHigh + LaneSpacing), alongLow, alongHigh);
        }

        private void AddClearance(int firstLine, int endLine, double alongLow, double alongHigh) {
            Range(alongLow, alongHigh, out var first, out var end);
            for (var line = firstLine; line < endLine; line++) {
                for (var edge = first; edge < end; edge++) {
                    Extra[Index(line, edge)] +=
                        Overlap(_positions[edge], _positions[edge + 1], alongLow, alongHigh) * ClearancePenalty;
                }
            }
        }

        // Edges lying on the segment's line overlap it; edges one lane away run beside it.
        public void AddParallel(double low, double high, double line, bool sibling) {
            Range(low, high, out var first, out var end);
            var firstLine = LowerBound(_lines, line - LaneSpacing - 1);
            var endLine = UpperBound(_lines, line + LaneSpacing + 1);
            for (var lineIndex = firstLine; lineIndex < endLine; lineIndex++) {
                var distance = Math.Abs(_lines[lineIndex] - line);
                var together = distance < SameLineTolerance;
                if (!together && Math.Abs(distance - LaneSpacing) > 1) continue;
                for (var edge = first; edge < end; edge++) {
                    var overlap = Overlap(_positions[edge], _positions[edge + 1], low, high);
                    var slot = Index(lineIndex, edge);
                    if (sibling) {
                        if (together) _shared[slot] = Math.Max(_shared[slot], overlap);
                        else _adjacent[slot] = Math.Max(_adjacent[slot], overlap);
                    } else if (together) {
                        Extra[slot] += overlap * ForeignOverlapPenalty;
                    } else {
                        Extra[slot] += overlap * ForeignAdjacentPenalty;
                    }
                }
            }
        }

        // This table's edges run perpendicular to the segment, which sits at `position` on a line spanning
        // [low, high] along this table's lines. Half-open on the low end so a vertex crossing is charged once.
        public void AddCrossing(double position, double low, double high, bool sibling) {
            var next = LowerBound(_positions, position);
            if (next < 1 || next >= _positions.Length) return;
            var cost = sibling ? SiblingCrossingPenalty : CrossingPenalty;
            for (var line = LowerBound(_lines, low); line < UpperBound(_lines, high); line++) {
                Extra[Index(line, next - 1)] += cost;
            }
        }

        public void Finish(SiblingMode mode) {
            for (var edge = 0; edge < Count; edge++) {
                Extra[edge] -= mode == SiblingMode.Trunk
                    ? _shared[edge] * TrunkDiscount
                    : _shared[edge] * SiblingDiscount + _adjacent[edge] * SiblingDiscount / 2;
            }
        }

        /// <summary>
        /// Folds the search's blocked-edge relaxation rule into RelaxForward/RelaxBackward so a visit is
        /// a pair of flag checks. An embedded manual anchor may enter or leave its node on a straight
        /// ray only; that lead applies on the start's or end's own line, and per travel direction
        /// because the lead must cross the obstacle away from a start anchor or toward an end anchor.
        /// Every other blocked edge keeps the flag: one of its crossing obstacles always denies both
        /// leads. Must run after all obstacles are added and before the search visits edges.
        /// </summary>
        public void FoldAnchorRelaxation(IReadOnlyList<Rect> obstacles, Point start, Point end) {
            var horizontal = _axis == RouteAxis.Horizontal;
            RelaxRow(obstacles, start, end, horizontal ? start.Y : start.X);
            RelaxRow(obstacles, start, end, horizontal ? end.Y : end.X);
        }

        // Per-line on-lattice flags folding the search's IsGridEdge rule: moves may run along grid
        // lines, plus the start/end lines so a wire can leave a port that sits off the lattice.
        // A horizontal table's lines are y coordinates, a vertical table's are x coordinates.
        public void FoldOnLattice(Point start, Point end) {
            var lines = _lines;
            var startLine = _axis == RouteAxis.Horizontal ? start.Y : start.X;
            var endLine = _axis == RouteAxis.Horizontal ? end.Y : end.X;
            var flags = OnLattice;
            for (var line = 0; line < lines.Length; line++) {
                var value = lines[line];
                flags[line] = value == GridFloor(value) || value == startLine || value == endLine;
            }
        }

        // Fills the relax flags for the blocked edges along `line`, reusing the visit-time predicate in
        // both argument orders so forward and backward crossings stay independent decisions.
        private void RelaxRow(IReadOnlyList<Rect> obstacles, Point start, Point end, double line) {
            var row = Array.BinarySearch(_lines, line);
            if (row < 0) return;
            var horizontal = _axis == RouteAxis.Horizontal;
            var first = row * _stride;
            for (var edge = 0; edge < _stride; edge++) {
                var index = first + edge;
                if (!Blocked[index]) continue;
                Point from, to;
                if (horizontal) {
                    from = new Point(_positions[edge], line);
                    to = new Point(_positions[edge + 1], line);
                } else {
                    from = new Point(line, _positions[edge]);
                    to = new Point(line, _positions[edge + 1]);
                }

                var forward = true;
                var backward = true;
                var crossed = false;
                foreach (var rect in obstacles) {
                    if (!CrossesInterior(from, to, rect)) continue;
                    crossed = true;
                    forward &= AllowsAnchorLead(start, from, to, rect) || AllowsAnchorLead(end, to, from, rect);
                    backward &= AllowsAnchorLead(start, to, from, rect) || AllowsAnchorLead(end, from, to, rect);
                }
                if (!crossed || forward) RelaxForward[index] = true;
                if (!crossed || backward) RelaxBackward[index] = true;
            }
        }

        // Edges whose extent overlaps (low, high).
        private void Range(double low, double high, out int first, out int end) {
            first = Math.Max(0, UpperBound(_positions, low) - 1);
            end = Math.Min(_stride, LowerBound(_positions, high));
        }

        private static int LowerBound(double[] values, double value) {
            var index = Array.BinarySearch(values, value);
            if (index < 0) return ~index;
            while (index > 0 && values[index - 1] == value) index--;
            return index;
        }

        private static int UpperBound(double[] values, double value) {
            var index = Array.BinarySearch(values, value);
            if (index < 0) return ~index;
            while (index < values.Length && values[index] == value) index++;
            return index;
        }
    }

    internal static bool CrossesInterior(Point a, Point b, Rect rect) => a.Y == b.Y
        ? a.Y > rect.Top && a.Y < rect.Bottom && Math.Max(a.X, b.X) > rect.Left && Math.Min(a.X, b.X) < rect.Right
        : a.X > rect.Left && a.X < rect.Right && Math.Max(a.Y, b.Y) > rect.Top && Math.Min(a.Y, b.Y) < rect.Bottom;

    private static double GridFloor(double value) => Math.Floor(value / LaneSpacing) * LaneSpacing;
    private static double GridCeiling(double value) => Math.Ceiling(value / LaneSpacing) * LaneSpacing;

    private static double[] SortedDistinct(List<double> values) {
        values.Sort();
        var count = 0;
        for (var i = 0; i < values.Count; i++) {
            if (count == 0 || values[i] != values[count - 1]) values[count++] = values[i];
        }
        return values.GetRange(0, count).ToArray();
    }

    private static void AddLanes(List<double> coordinates, double value) {
        coordinates.Add(GridFloor(value) - LaneSpacing);
        coordinates.Add(GridFloor(value));
        coordinates.Add(GridCeiling(value));
        coordinates.Add(GridCeiling(value) + LaneSpacing);
    }

    private static Rect ConnectorBounds(Point anchor, IReadOnlyList<Rect> obstacles) {
        var left = GridFloor(anchor.X);
        var right = GridCeiling(anchor.X);
        var top = GridFloor(anchor.Y);
        var bottom = GridCeiling(anchor.Y);
        foreach (var obstacle in obstacles) {
            if (!obstacle.Contains(anchor)) continue;
            left = Math.Min(left, GridFloor(obstacle.Left));
            right = Math.Max(right, GridCeiling(obstacle.Right));
            top = Math.Min(top, GridFloor(obstacle.Top));
            bottom = Math.Max(bottom, GridCeiling(obstacle.Bottom));
        }
        return new Rect(new Point(left, top), new Point(right, bottom));
    }

    private static bool IsAnchorConnector(Point a, Point b, Point anchor, Rect bounds) => a.Y == b.Y
        ? a.Y == anchor.Y && Math.Min(a.X, b.X) >= bounds.Left && Math.Max(a.X, b.X) <= bounds.Right
        : a.X == anchor.X && Math.Min(a.Y, b.Y) >= bounds.Top && Math.Max(a.Y, b.Y) <= bounds.Bottom;

    private static bool AllowsAnchorLead(Point anchor, Point from, Point to, Rect rect) =>
        anchor.X > rect.Left && anchor.X < rect.Right && anchor.Y > rect.Top && anchor.Y < rect.Bottom
        && (from.X == anchor.X && to.X == anchor.X || from.Y == anchor.Y && to.Y == anchor.Y)
        && (from.X - anchor.X) * (to.X - anchor.X) >= 0
        && (from.Y - anchor.Y) * (to.Y - anchor.Y) >= 0
        && Distance(to, anchor) > Distance(from, anchor);

    private static double Overlap(double a, double b, double c, double d) =>
        Math.Max(0, Math.Min(Math.Max(a, b), Math.Max(c, d)) - Math.Max(Math.Min(a, b), Math.Min(c, d)));
    private static double Distance(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static OrthogonalRoute Fallback(Point start, Point end) =>
        new(Simplify([start, new Point(GridFloor(start.X), start.Y),
            new Point(GridFloor(start.X), GridFloor(start.Y)),
            new Point(GridFloor(end.X), GridFloor(start.Y)),
            new Point(GridFloor(end.X), end.Y), end]), true);

    internal static IReadOnlyList<Point> Simplify(IEnumerable<Point> points) {
        var result = new List<Point>();
        foreach (var point in points) {
            if (result.Count > 0 && result[^1] == point) continue;
            if (result.Count > 1 && (result[^2].X == result[^1].X && result[^1].X == point.X
                || result[^2].Y == result[^1].Y && result[^1].Y == point.Y)
                && (result[^1].X - result[^2].X) * (point.X - result[^1].X)
                    + (result[^1].Y - result[^2].Y) * (point.Y - result[^1].Y) >= 0) result[^1] = point;
            else result.Add(point);
        }
        return result;
    }
}
