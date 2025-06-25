using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace FactoryPlanner.UI.Views;

public partial class NodeView : UserControl {
    public static readonly StyledProperty<string> LabelProperty = AvaloniaProperty.Register<NodeView, string>(nameof(Label));

    private bool _isDragging;
    private Point _dragStartPoint;

    private Visual? _parentCanvas;

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public static readonly StyledProperty<ISolidColorBrush> BackgroundColorProperty =
        AvaloniaProperty.Register<NodeView, ISolidColorBrush>(nameof(BackgroundColor));

    public ISolidColorBrush BackgroundColor
    {
        get => GetValue(BackgroundColorProperty);
        set => SetValue(BackgroundColorProperty, value);
    }

    public static readonly StyledProperty<Action<NodeView, Point>?> OnDraggedProperty =
        AvaloniaProperty.Register<NodeView, Action<NodeView, Point>?>(nameof(OnDragged));

    public Action<NodeView, Point>? OnDragged
    {
        get => GetValue(OnDraggedProperty);
        set => SetValue(OnDraggedProperty, value);
    }

    public NodeView() {
        InitializeComponent();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        _parentCanvas = this.FindAncestorOfType<Canvas>();

        if (_parentCanvas == null) {
            return;
        }

        var position = e.GetPosition(_parentCanvas);

        _isDragging = true;
        _dragStartPoint = position;

        e.Pointer.Capture(this);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        _isDragging = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        if (!_isDragging) {
            return;
        }

        var position = e.GetPosition(_parentCanvas);
        var delta = position - _dragStartPoint;

        Canvas.SetLeft(this, Canvas.GetLeft(this) + delta.X);
        Canvas.SetTop(this, Canvas.GetTop(this) + delta.Y);

        _dragStartPoint = position;
    }
}