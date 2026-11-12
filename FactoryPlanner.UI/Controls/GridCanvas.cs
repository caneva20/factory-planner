using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using System;

namespace FactoryPlanner.UI.Controls;

internal sealed class GridCanvas : Decorator {
    public static readonly StyledProperty<IBrush> BackgroundBrushProperty =
        AvaloniaProperty.Register<GridCanvas, IBrush>(nameof(BackgroundBrush), Brushes.Transparent);

    public static readonly StyledProperty<IBrush> GridBrushProperty =
        AvaloniaProperty.Register<GridCanvas, IBrush>(nameof(GridBrush), Brushes.Transparent);

    public static readonly StyledProperty<double> GridStrengthProperty =
        AvaloniaProperty.Register<GridCanvas, double>(nameof(GridStrength), EditorConstants.DefaultGridStrength,
            validate: value => double.IsFinite(value) && value >= 0 && value <= 1);

    public static readonly StyledProperty<bool> ShowMajorGridLinesProperty =
        AvaloniaProperty.Register<GridCanvas, bool>(nameof(ShowMajorGridLines), true);

    private bool _isPanning;
    internal bool IsPanning => _isPanning;
    private Point _lastPanPosition;
    private Point _panOffset;

    public event Action<double>? ZoomChanged;
    public event Action<Point, double>? ViewportChanged;

    public IBrush BackgroundBrush
    {
        get => GetValue(BackgroundBrushProperty);
        set => SetValue(BackgroundBrushProperty, value);
    }

    public IBrush GridBrush
    {
        get => GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public double Zoom { get; private set; } = EditorConstants.DefaultZoom;
    public double GridStrength
    {
        get => GetValue(GridStrengthProperty);
        set => SetValue(GridStrengthProperty, value);
    }

    public bool ShowMajorGridLines
    {
        get => GetValue(ShowMajorGridLinesProperty);
        set => SetValue(ShowMajorGridLinesProperty, value);
    }

    public Point PanOffset => _panOffset;

    public bool IsGridVisible
    {
        get;
        set
        {
            if (field == value) {
                return;
            }

            field = value;
            InvalidateVisual();
        }
    } = true;

    static GridCanvas() {
        AffectsRender<GridCanvas>(BackgroundBrushProperty, GridBrushProperty, GridStrengthProperty, ShowMajorGridLinesProperty);
    }

    public GridCanvas() {
        ClipToBounds = true;

        AddHandler(PointerPressedEvent, OnViewportPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerWheelChangedEvent, OnViewportPointerWheelChanged, RoutingStrategies.Tunnel);
    }

    public Point ScreenToWorld(Point point) {
        return new Point(
            (point.X - _panOffset.X) / Zoom,
            (point.Y - _panOffset.Y) / Zoom
        );
    }

    public void ZoomIn() {
        SetZoom(Zoom * EditorConstants.ZoomFactor, GetViewportCenter());
    }

    public void ZoomOut() {
        SetZoom(Zoom / EditorConstants.ZoomFactor, GetViewportCenter());
    }

    public void ResetZoom() {
        SetZoom(EditorConstants.DefaultZoom, GetViewportCenter());
    }

    public void FitTo(Rect world, double padding) {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) {
            return;
        }

        var fitWidth = Math.Max(1, Bounds.Width - padding * 2) / Math.Max(1, world.Width);
        var fitHeight = Math.Max(1, Bounds.Height - padding * 2) / Math.Max(1, world.Height);

        Zoom = Math.Clamp(
            Math.Min(fitWidth, fitHeight),
            EditorConstants.MinimumZoom,
            EditorConstants.DefaultZoom
        );
        _panOffset = new Point(
            Bounds.Width / 2 - world.Center.X * Zoom,
            Bounds.Height / 2 - world.Center.Y * Zoom
        );

        UpdateSceneTransform();
        ZoomChanged?.Invoke(Zoom);
        ViewportChanged?.Invoke(_panOffset, Zoom);
    }

    public void SetViewport(double panX, double panY, double zoom) {
        _panOffset = new Point(panX, panY);
        Zoom = Math.Clamp(zoom, EditorConstants.MinimumZoom, EditorConstants.MaximumZoom);
        UpdateSceneTransform();
        ZoomChanged?.Invoke(Zoom);
    }

    public override void Render(DrawingContext context) {
        base.Render(context);

        context.FillRectangle(BackgroundBrush, new Rect(Bounds.Size));

        if (!IsGridVisible) {
            return;
        }

        var gridSpacing = EditorConstants.GridSpacing * Zoom;
        DrawGrid(context, gridSpacing, GridStrength * 0.4);
        if (ShowMajorGridLines) {
            DrawGrid(context, gridSpacing * 5, GridStrength);
        }
    }

    // A solid grid brush takes the opacity into its colour; a pushed opacity layer costs a viewport-sized
    // offscreen pass per grid level on every frame, so only other brushes use one.
    private void DrawGrid(DrawingContext context, double gridSpacing, double opacity) {
        if (GridBrush is ISolidColorBrush solid) {
            DrawGrid(context, gridSpacing, new Pen(new ImmutableSolidColorBrush(solid.Color, solid.Opacity * opacity)));
            return;
        }
        using (context.PushOpacity(opacity)) {
            DrawGrid(context, gridSpacing, new Pen(GridBrush));
        }
    }

    private void DrawGrid(DrawingContext context, double gridSpacing, Pen gridPen) {
        var firstGridX = PositiveModulo(_panOffset.X, gridSpacing);
        var firstGridY = PositiveModulo(_panOffset.Y, gridSpacing);

        for (var x = firstGridX; x < Bounds.Width; x += gridSpacing) {
            context.DrawLine(gridPen, new Point(x, 0), new Point(x, Bounds.Height));
        }

        for (var y = firstGridY; y < Bounds.Height; y += gridSpacing) {
            context.DrawLine(gridPen, new Point(0, y), new Point(Bounds.Width, y));
        }
    }

    protected override Size MeasureOverride(Size availableSize) {
        Child?.Measure(new Size(EditorConstants.EditorCanvasExtent, EditorConstants.EditorCanvasExtent));

        return new Size(
            double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height
        );
    }

    protected override Size ArrangeOverride(Size finalSize) {
        Child?.Arrange(new Rect(new Size(EditorConstants.EditorCanvasExtent, EditorConstants.EditorCanvasExtent)));

        return finalSize;
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);

        if (!_isPanning) {
            return;
        }

        var position = e.GetPosition(this);
        _panOffset += position - _lastPanPosition;
        _lastPanPosition = position;

        UpdateSceneTransform();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);

        if (!_isPanning) {
            return;
        }

        _isPanning = false;
        e.Pointer.Capture(null);
        e.Handled = true;
        ViewportChanged?.Invoke(_panOffset, Zoom);
    }

    private void OnViewportPointerPressed(object? sender, PointerPressedEventArgs e) {
        if (CalculationIssueBadge.ContainsSource(e.Source)) return;
        var pointerPoint = e.GetCurrentPoint(this);
        var isMiddleButtonPressed = pointerPoint.Properties.PointerUpdateKind == PointerUpdateKind.MiddleButtonPressed;
        var isModifiedRightButtonPressed =
            pointerPoint.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed
            && e.KeyModifiers.HasFlag(KeyModifiers.Control);

        if (!isMiddleButtonPressed && !isModifiedRightButtonPressed) {
            return;
        }

        _isPanning = true;
        _lastPanPosition = pointerPoint.Position;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    private void OnViewportPointerWheelChanged(object? sender, PointerWheelEventArgs e) {
        if (CalculationIssueBadge.ContainsSource(e.Source)) return;
        var pointerPosition = e.GetPosition(this);
        var requestedZoom = Zoom * Math.Pow(EditorConstants.ZoomFactor, e.Delta.Y);

        SetZoom(requestedZoom, pointerPosition);
        e.Handled = true;
    }

    private void SetZoom(double requestedZoom, Point anchor) {
        var newZoom = Math.Clamp(requestedZoom, EditorConstants.MinimumZoom, EditorConstants.MaximumZoom);

        if (Math.Abs(newZoom - Zoom) < double.Epsilon) {
            return;
        }

        var worldPosition = ScreenToWorld(anchor);
        Zoom = newZoom;
        _panOffset = new Point(
            anchor.X - worldPosition.X * Zoom,
            anchor.Y - worldPosition.Y * Zoom
        );

        UpdateSceneTransform();
        ZoomChanged?.Invoke(Zoom);
        ViewportChanged?.Invoke(_panOffset, Zoom);
    }

    private Point GetViewportCenter() {
        return new Point(Bounds.Width / 2, Bounds.Height / 2);
    }

    private void UpdateSceneTransform() {
        if (Child != null) {
            Child.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
            Child.RenderTransform = new MatrixTransform(
                new Matrix(Zoom, 0, 0, Zoom, _panOffset.X, _panOffset.Y)
            );
        }

        InvalidateVisual();
    }

    private static double PositiveModulo(double value, double divisor) {
        return (value % divisor + divisor) % divisor;
    }
}
