using Avalonia;
using System;
using System.Collections.Generic;
using System.Diagnostics;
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
        public readonly SearchQueue Queue = new();
        public readonly TableBuffers Horizontal = new();
        public readonly TableBuffers Vertical = new();
        // Everything below is scratch reused per attempt; a use may only read the range it just wrote.
        public Rect[] ObstacleScratch = [];
        public OccupiedRoute[] RouteScratch = [];
        public double[] Xs = [];
        public double[] Ys = [];
    }

    /// <summary>
    /// A 4-ary min-heap ordered by priority, then insertion order. The keys are unique, so it pops in
    /// exactly the order a <see cref="PriorityQueue{TElement,TPriority}"/> keyed on (priority, order)
    /// would, without the interface comparer over tuples on every sift step.
    /// </summary>
    private sealed class SearchQueue {
        private struct Entry {
            public double Priority;
            public int Order;
            public int State;
            public double Cost;
        }

        private Entry[] _entries = new Entry[256];
        private int _count;

        public void Clear() => _count = 0;

        public void Enqueue(int state, double cost, double priority, int order) {
            if (_count == _entries.Length) Array.Resize(ref _entries, _count * 2);
            var entries = _entries;
            var index = _count++;
            while (index > 0) {
                var parent = (index - 1) >> 2;
                ref var above = ref entries[parent];
                if (priority > above.Priority || priority == above.Priority && order > above.Order) break;
                entries[index] = above;
                index = parent;
            }
            entries[index] = new Entry { Priority = priority, Order = order, State = state, Cost = cost };
        }

        public bool TryDequeue(out int state, out double cost) {
            if (_count == 0) {
                state = 0;
                cost = 0;
                return false;
            }
            var entries = _entries;
            state = entries[0].State;
            cost = entries[0].Cost;
            var last = entries[--_count];
            var count = _count;
            var index = 0;
            while (true) {
                var first = (index << 2) + 1;
                if (first >= count) break;
                var best = first;
                var end = Math.Min(first + 4, count);
                for (var child = first + 1; child < end; child++) {
                    if (Precedes(entries[child], entries[best])) best = child;
                }
                if (!Precedes(entries[best], last)) break;
                entries[index] = entries[best];
                index = best;
            }
            entries[index] = last;
            return true;
        }

        private static bool Precedes(in Entry a, in Entry b) =>
            a.Priority < b.Priority || a.Priority == b.Priority && a.Order < b.Order;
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
    /// <summary>
    /// The inputs a route can depend on beyond its request: this window around its endpoints, plus an
    /// obstacle a port sits inside of, because the search opens edges from within the port's grid
    /// cell. <see cref="RouteLegCache"/> keys exactly on this dependency set.
    /// </summary>
    internal static Rect RouteWindow(Point start, Point end) =>
        new Rect(start, end).Normalize().Inflate(WindowMargin);

    internal static bool AffectsWindow(Rect rect, Point start, Point end, Rect window) =>
        rect.Intersects(window) || rect.Contains(start) || rect.Contains(end);

    public static OrthogonalRoute Route(RouteRequest request, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        var window = RouteWindow(request.Start, request.End);
        var workspace = Rent();
        var obstacleScratch = Cover(ref workspace.ObstacleScratch, obstacles.Count);
        var obstacleCount = 0;
        for (var index = 0; index < obstacles.Count; index++) {
            var rect = obstacles[index];
            if (AffectsWindow(rect, request.Start, request.End, window)) {
                obstacleScratch[obstacleCount++] = rect;
            }
        }
        var routeScratch = Cover(ref workspace.RouteScratch, occupiedRoutes.Count);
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

    // The setup/search split feeds the perf benches: setup covers the coordinate grid and the edge
    // tables up to the first queue enqueue, search covers the priority-queue loop. Path building and
    // walking stay untimed inside RouterMicros.
    private static OrthogonalRoute RouteWithin(RouteRequest request, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes) {
        long setupMicros = 0, searchMicros = 0;
        try {
            return RouteWithinCore(request, obstacles, occupiedRoutes, ref setupMicros, out searchMicros);
        } finally {
            RoutingPerf.RecordRouterPhases(setupMicros, searchMicros);
        }
    }

    private static OrthogonalRoute RouteWithinCore(RouteRequest request, IReadOnlyList<Rect> obstacles,
        IReadOnlyList<OccupiedRoute> occupiedRoutes, ref long setupMicros, out long searchMicros) {
        searchMicros = 0;
        var (start, end, net, startAxis, endAxis) = request;
        if (start == end) return new OrthogonalRoute([start], false);

        long inputEntries = (long)obstacles.Count + occupiedRoutes.Count;
        if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        long occupiedPoints = 0;
        foreach (var route in occupiedRoutes) {
            inputEntries += route.Points.Count;
            occupiedPoints += route.Points.Count;
            if (inputEntries > MaximumInputEntries) return Fallback(start, end);
        }
        var setupStart = Stopwatch.GetTimestamp();
        var workspace = Rent();
        var coordinateCap = (int)(16 + 2L * obstacles.Count + 4L * occupiedPoints);
        var xs = Cover(ref workspace.Xs, coordinateCap);
        var ys = Cover(ref workspace.Ys, coordinateCap);
        var xCount = 2;
        var yCount = 2;
        xs[0] = start.X;
        xs[1] = end.X;
        ys[0] = start.Y;
        ys[1] = end.Y;
        AddLanes(xs, ref xCount, start.X);
        AddLanes(xs, ref xCount, end.X);
        AddLanes(ys, ref yCount, start.Y);
        AddLanes(ys, ref yCount, end.Y);
        for (var index = 0; index < obstacles.Count; index++) {
            var obstacle = obstacles[index];
            xs[xCount++] = GridFloor(obstacle.Left);
            xs[xCount++] = GridCeiling(obstacle.Right);
            ys[yCount++] = GridFloor(obstacle.Top);
            ys[yCount++] = GridCeiling(obstacle.Bottom);
        }
        for (var routeIndex = 0; routeIndex < occupiedRoutes.Count; routeIndex++) {
            var points = occupiedRoutes[routeIndex].Points;
            for (var index = 0; index < points.Count; index++) {
                AddLanes(xs, ref xCount, points[index].X);
                AddLanes(ys, ref yCount, points[index].Y);
            }
        }
        xCount = SortDistinct(xs, xCount);
        yCount = SortDistinct(ys, yCount);
        if ((long)xCount * yCount > MaximumGridPoints) return Fallback(start, end);

        var startConnector = ConnectorBounds(start, obstacles);
        var endConnector = ConnectorBounds(end, obstacles);
        var startIndex = Array.BinarySearch(ys, 0, yCount, start.Y) * xCount + Array.BinarySearch(xs, 0, xCount, start.X);
        var endIndex = Array.BinarySearch(ys, 0, yCount, end.Y) * xCount + Array.BinarySearch(xs, 0, xCount, end.X);
        var initial = startIndex * 3 + (startAxis is { } axis ? (int)axis : 2);
        // Sharing and neighbouring a sibling's lane lowers the cost per pixel, so the heuristic must shrink with it.
        var heuristicWeight = net != null && occupiedRoutes.Any(route => Equals(route.Net, net))
            ? 1 - (net is TrunkNet ? TrunkDiscount : SiblingDiscount * 1.5) : 1;
        var width = xCount;
        var height = yCount;
        var horizontal = new EdgeTable(xs, xCount, ys, yCount, RouteAxis.Horizontal, workspace.Horizontal);
        var vertical = new EdgeTable(ys, yCount, xs, xCount, RouteAxis.Vertical, workspace.Vertical);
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
        var costs = Cover(ref workspace.Costs, stateCount);
        Array.Fill(costs, double.PositiveInfinity, 0, stateCount);
        var parents = Cover(ref workspace.Parents, stateCount);
        Array.Fill(parents, -1, 0, stateCount);
        costs[initial] = 0;
        var queue = workspace.Queue;
        queue.Clear();
        var order = 0;
        queue.Enqueue(initial, 0, Distance(start, end) * heuristicWeight, order++);
        var expansions = 0;
        var arrivalAxis = endAxis is { } arrival ? (int)arrival : -1;
        setupMicros = (Stopwatch.GetTimestamp() - setupStart) * 1_000_000 / Stopwatch.Frequency;
        var searchStart = Stopwatch.GetTimestamp();
        IReadOnlyList<Point>? found = null;

        while (queue.TryDequeue(out var entryState, out var entryCost) && expansions++ < MaximumExpansions) {
            if (entryCost != costs[entryState]) continue;
            var index = entryState / 3;
            var column = index % width;
            var row = index / width;
            var point = new Point(xs[column], ys[row]);
            if (index == endIndex) {
                var points = new List<Point>();
                var walk = entryState;
                while (walk >= 0) {
                    var node = walk / 3;
                    points.Add(new Point(xs[node % width], ys[node / width]));
                    walk = parents[walk];
                }
                points.Reverse();
                found = Simplify(points);
                break;
            }

            // A turn next to either port is worse than one in open space: ports want a straight stub.
            // The visited node is shared by all four moves of a pop, so the adjacency test is hoisted.
            var portTurnPenalty = Distance(point, start) <= LaneSpacing
                || Distance(point, end) <= LaneSpacing ? TurnPenalty * 2 : TurnPenalty;
            var arrivedOn = entryState % 3;

            // The moves are a plain loop rather than a local function so the search state stays in
            // registers instead of a captured closure struct. Order: left, right, up, down.
            for (var move = 0; move < 4; move++) {
                var direction = move >> 1;
                var delta = (move & 1) == 0 ? -1 : 1;
                var nextColumn = direction == 0 ? column + delta : column;
                var nextRow = direction == 0 ? row : row + delta;
                if (nextColumn < 0 || nextColumn >= width || nextRow < 0 || nextRow >= height) continue;
                var next = new Point(xs[nextColumn], ys[nextRow]);
                var table = direction == 0 ? horizontal : vertical;
                // On-lattice lines answer the gate directly; on any other line only an anchor
                // connector's hairline segment may admit the move, so those predicates still run.
                if (!table.OnLattice[direction == 0 ? row : column]
                    && !IsAnchorConnector(point, next, start, startConnector)
                    && !IsAnchorConnector(point, next, end, endConnector)) continue;
                var edge = direction == 0
                    ? table.Index(row, Math.Min(column, nextColumn))
                    : table.Index(column, Math.Min(row, nextRow));
                // Interior edges open only where a port's straight lead-out crosses them; directions
                // differ because leaving a start anchor moves outward, entering an end one inward.
                if (table.Blocked[edge] && !(delta > 0 ? table.RelaxForward[edge] : table.RelaxBackward[edge])) {
                    continue;
                }

                var nextIndex = nextRow * width + nextColumn;
                var nextState = nextIndex * 3 + direction;
                // Travel is axis-aligned on the lattice, so the step's Manhattan distance is one leg;
                // the other is zero exactly, keeping the sum bit-identical to Distance(point, next).
                var step = direction == 0
                    ? Math.Abs(xs[nextColumn] - xs[column])
                    : Math.Abs(ys[nextRow] - ys[row]);
                var cost = entryCost + step
                    + (arrivedOn == 2 || arrivedOn == direction ? 0 : portTurnPenalty)
                    + (nextIndex == endIndex && arrivalAxis >= 0 && arrivalAxis != direction ? TurnPenalty : 0)
                    + table.Extra[edge];
                if (costs[nextState] <= cost) continue;
                costs[nextState] = cost;
                parents[nextState] = entryState;
                queue.Enqueue(nextState, cost, cost + Distance(next, end) * heuristicWeight, order++);
            }
        }

        searchMicros = (Stopwatch.GetTimestamp() - searchStart) * 1_000_000 / Stopwatch.Frequency;
        return found is not null ? new OrthogonalRoute(found, false) : Fallback(start, end);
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
        private readonly int _positionCount;
        private readonly double[] _lines;
        private readonly int _lineCount;
        private readonly double[] _shared;
        private readonly double[] _adjacent;
        private readonly RouteAxis _axis;
        private readonly int _stride;

        // Per-edge slots in use this attempt; the pooled arrays may be longer, so loops bound on Count.
        public int Count { get; }

        public EdgeTable(double[] positions, int positionCount, double[] lines, int lineCount,
            RouteAxis axis, TableBuffers buffers) {
            _positions = positions;
            _positionCount = positionCount;
            _lines = lines;
            _lineCount = lineCount;
            _axis = axis;
            _stride = positionCount - 1;
            Count = Math.Max(0, _stride) * lineCount;
            var count = Count;
            Blocked = Cover(ref buffers.Blocked, count);
            RelaxForward = Cover(ref buffers.RelaxForward, count);
            RelaxBackward = Cover(ref buffers.RelaxBackward, count);
            OnLattice = Cover(ref buffers.OnLattice, lineCount);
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
            for (var line = UpperBound(_lines, _lineCount, lineLow); line < LowerBound(_lines, _lineCount, lineHigh); line++) {
                for (var edge = first; edge < end; edge++) Blocked[Index(line, edge)] = true;
            }
            AddClearance(UpperBound(_lines, _lineCount, lineLow - LaneSpacing), UpperBound(_lines, _lineCount, lineLow), alongLow, alongHigh);
            AddClearance(LowerBound(_lines, _lineCount, lineHigh), LowerBound(_lines, _lineCount, lineHigh + LaneSpacing), alongLow, alongHigh);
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
            var firstLine = LowerBound(_lines, _lineCount, line - LaneSpacing - 1);
            var endLine = UpperBound(_lines, _lineCount, line + LaneSpacing + 1);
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
            var next = LowerBound(_positions, _positionCount, position);
            if (next < 1 || next >= _positionCount) return;
            var cost = sibling ? SiblingCrossingPenalty : CrossingPenalty;
            for (var line = LowerBound(_lines, _lineCount, low); line < UpperBound(_lines, _lineCount, high); line++) {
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
            for (var line = 0; line < _lineCount; line++) {
                var value = lines[line];
                flags[line] = value == GridFloor(value) || value == startLine || value == endLine;
            }
        }

        // Fills the relax flags for the blocked edges along `line`, reusing the visit-time predicate in
        // both argument orders so forward and backward crossings stay independent decisions.
        private void RelaxRow(IReadOnlyList<Rect> obstacles, Point start, Point end, double line) {
            var row = Array.BinarySearch(_lines, 0, _lineCount, line);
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
            first = Math.Max(0, UpperBound(_positions, _positionCount, low) - 1);
            end = Math.Min(_stride, LowerBound(_positions, _positionCount, high));
        }

        private static int LowerBound(double[] values, int count, double value) {
            var index = Array.BinarySearch(values, 0, count, value);
            if (index < 0) return ~index;
            while (index > 0 && values[index - 1] == value) index--;
            return index;
        }

        private static int UpperBound(double[] values, int count, double value) {
            var index = Array.BinarySearch(values, 0, count, value);
            if (index < 0) return ~index;
            while (index < count && values[index] == value) index++;
            return index;
        }
    }

    internal static bool CrossesInterior(Point a, Point b, Rect rect) => a.Y == b.Y
        ? a.Y > rect.Top && a.Y < rect.Bottom && Math.Max(a.X, b.X) > rect.Left && Math.Min(a.X, b.X) < rect.Right
        : a.X > rect.Left && a.X < rect.Right && Math.Max(a.Y, b.Y) > rect.Top && Math.Min(a.Y, b.Y) < rect.Bottom;

    private static double GridFloor(double value) => Math.Floor(value / LaneSpacing) * LaneSpacing;
    private static double GridCeiling(double value) => Math.Ceiling(value / LaneSpacing) * LaneSpacing;

    private static int SortDistinct(double[] values, int count) {
        Array.Sort(values, 0, count);
        var unique = 0;
        for (var i = 0; i < count; i++) {
            if (unique == 0 || values[i] != values[unique - 1]) values[unique++] = values[i];
        }
        return unique;
    }

    private static void AddLanes(double[] coordinates, ref int count, double value) {
        coordinates[count++] = GridFloor(value) - LaneSpacing;
        coordinates[count++] = GridFloor(value);
        coordinates[count++] = GridCeiling(value);
        coordinates[count++] = GridCeiling(value) + LaneSpacing;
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
