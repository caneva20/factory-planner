using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FactoryPlanner.UI.Controls;
using System;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
    private PortSide _side;

    public static readonly StyledProperty<string> ProductNameProperty =
        AvaloniaProperty.Register<NodePortView, string>(nameof(ProductName));

    public string ProductName
    {
        get => GetValue(ProductNameProperty);
        set {
            SetValue(ProductNameProperty, value);
            ProductText.Text = value;
            Avalonia.Automation.AutomationProperties.SetName(this, value);
        }
    }

    public static readonly StyledProperty<string?> IconIdProperty =
        AvaloniaProperty.Register<NodePortView, string?>(nameof(IconId));

    public string? IconId
    {
        get => GetValue(IconIdProperty);
        set
        {
            SetValue(IconIdProperty, value);
            EditorIcon.Apply(ProductIcon, value);
        }
    }

    public static readonly StyledProperty<string?> ValueLabelProperty =
        AvaloniaProperty.Register<NodePortView, string?>(nameof(ValueLabel));

    public static readonly StyledProperty<bool> IsSampleRateProperty =
        AvaloniaProperty.Register<NodePortView, bool>(nameof(IsSampleRate));

    public bool IsSampleRate {
        get => GetValue(IsSampleRateProperty);
        set => SetValue(IsSampleRateProperty, value);
    }

    public string? ValueLabel
    {
        get => GetValue(ValueLabelProperty);
        set
        {
            SetValue(ValueLabelProperty, value);
            ValueText.Text = value;
            if (value?.IndexOf('/') is >= 0 and var suffixStart) {
                ValueText.Inlines = new InlineCollection {
                    new Run(value[..suffixStart]), new Run(value[suffixStart..]) { FontSize = 9 }
                };
            }
            ValueText.IsVisible = !string.IsNullOrWhiteSpace(value);
        }
    }

    public static readonly StyledProperty<bool> IsInputProperty =
        AvaloniaProperty.Register<NodePortView, bool>(nameof(IsInput));

    public bool IsInput
    {
        get => GetValue(IsInputProperty);
        set
        {
            SetValue(IsInputProperty, value);
            Classes.Set("input", value);
            Classes.Set("output", !value);
        }
    }

    public static readonly StyledProperty<bool> IsConnectedProperty =
        AvaloniaProperty.Register<NodePortView, bool>(nameof(IsConnected));

    public bool IsConnected
    {
        get => GetValue(IsConnectedProperty);
        set
        {
            SetValue(IsConnectedProperty, value);
            Classes.Set("free", !value);
        }
    }

    internal PortSide Side
    {
        set => ApplySide(value);
    }

    public static readonly StyledProperty<IBrush> ItemBrushProperty =
        AvaloniaProperty.Register<NodePortView, IBrush>(nameof(ItemBrush), Brushes.Gray);

    public IBrush ItemBrush {
        get => GetValue(ItemBrushProperty);
        set => SetValue(ItemBrushProperty, value);
    }

    public static readonly StyledProperty<bool> IsPendingProperty =
        AvaloniaProperty.Register<NodePortView, bool>(nameof(IsPending));

    public bool IsPending {
        get => GetValue(IsPendingProperty);
        set {
            SetValue(IsPendingProperty, value);
            Classes.Set("pending", value);
        }
    }

    public static readonly StyledProperty<bool> IsHighlightedProperty =
        AvaloniaProperty.Register<NodePortView, bool>(nameof(IsHighlighted));

    public bool IsHighlighted {
        get => GetValue(IsHighlightedProperty);
        set {
            SetValue(IsHighlightedProperty, value);
            Classes.Set("highlighted", value);
        }
    }

    public static readonly StyledProperty<Action> OnPressedProperty = AvaloniaProperty.Register<NodePortView, Action>(nameof(OnPressed));

    public Action OnPressed
    {
        get => GetValue(OnPressedProperty);
        set => SetValue(OnPressedProperty, value);
    }

    public static readonly StyledProperty<Action<bool>> OnHoverChangedProperty =
        AvaloniaProperty.Register<NodePortView, Action<bool>>(nameof(OnHoverChanged));

    public Action<bool> OnHoverChanged
    {
        get => GetValue(OnHoverChangedProperty);
        set => SetValue(OnHoverChangedProperty, value);
    }

    public NodePortView() {
        InitializeComponent();
        IsConnected = false;
    }

    internal Point AnchorOffset => _side switch {
        PortSide.Left => new Point(0, Height / 2),
        PortSide.Right => new Point(Width, Height / 2),
        PortSide.Top => new Point(Width / 2, 0),
        _ => new Point(Width / 2, Height)
    };

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.Key is Key.Enter or Key.Space) {
            OnPressed();
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        if (e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) {
            return;
        }

        e.Source = this;
        e.Pointer.Capture(null);

        OnPressed();
    }

    protected override void OnPointerEntered(PointerEventArgs e) {
        e.Pointer.Capture(null);

        OnHoverChanged(true);
    }

    protected override void OnPointerExited(PointerEventArgs e) {
        OnHoverChanged(false);
    }

    private void ApplySide(PortSide side) {
        _side = side;
        var vertical = side is PortSide.Top or PortSide.Bottom;
        Width = vertical ? NodeLayout.VerticalPortWidth : NodeLayout.HorizontalPortWidth;
        Height = vertical ? NodeLayout.VerticalPortHeight : NodeLayout.HorizontalPortHeight;
        Outline.Data = CreateOutline(side);
        PortContent.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        PortContent.Spacing = vertical ? 2 : 5;
        PortCopy.Width = vertical ? Width - 8 : 61;
        ProductText.TextAlignment = ValueText.TextAlignment = vertical ? TextAlignment.Center : TextAlignment.Left;
        PortContent.Margin = side switch {
            PortSide.Left => new Thickness(5, 0, 25, 0),
            PortSide.Right => new Thickness(25, 0, 5, 0),
            PortSide.Top => new Thickness(0, 0, 0, 25),
            _ => new Thickness(0, 25, 0, 0)
        };
        Socket.Width = vertical ? 20 : 10;
        Socket.Height = vertical ? 10 : 20;
        Socket.HorizontalAlignment = side switch {
            PortSide.Left => HorizontalAlignment.Left,
            PortSide.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        Socket.VerticalAlignment = side switch {
            PortSide.Top => VerticalAlignment.Top,
            PortSide.Bottom => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Center
        };
        var outward = side.Outward();
        Socket.RenderTransform = new TranslateTransform(outward.X * 5, outward.Y * 5);
    }

    private StreamGeometry CreateOutline(PortSide side) {
        var topLeft = new Point(.5, .5);
        var topRight = new Point(Width - .5, .5);
        var bottomLeft = new Point(.5, Height - .5);
        var bottomRight = new Point(Width - .5, Height - .5);
        var corners = side switch {
            PortSide.Left => new[] { topRight, topLeft, bottomLeft, bottomRight },
            PortSide.Right => new[] { topLeft, topRight, bottomRight, bottomLeft },
            PortSide.Top => new[] { bottomLeft, topLeft, topRight, bottomRight },
            _ => new[] { topLeft, bottomLeft, bottomRight, topRight }
        };
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(corners[0], true);
        foreach (var corner in corners[1..]) context.LineTo(corner);
        context.EndFigure(false);
        return geometry;
    }
}
