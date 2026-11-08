using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using System;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
    internal const double SlotSize = 28d;
    internal const double SlotInset = 5d;
    internal const double SlotSpacing = 3d;

    private const double DotRadius = 5d;

    public static readonly StyledProperty<string> ProductNameProperty =
        AvaloniaProperty.Register<NodePortView, string>(nameof(ProductName));

    public string ProductName
    {
        get => GetValue(ProductNameProperty);
        set => SetValue(ProductNameProperty, value);
    }

    public static readonly StyledProperty<string?> IconIdProperty =
        AvaloniaProperty.Register<NodePortView, string?>(nameof(IconId));

    public string? IconId
    {
        get => GetValue(IconIdProperty);
        set
        {
            SetValue(IconIdProperty, value);
            ProductIcon.Data = EditorIconRegistry.Resolve(value);
        }
    }

    public static readonly StyledProperty<string?> ValueLabelProperty =
        AvaloniaProperty.Register<NodePortView, string?>(nameof(ValueLabel));

    public string? ValueLabel
    {
        get => GetValue(ValueLabelProperty);
        set
        {
            SetValue(ValueLabelProperty, value);
            ValueText.Text = value;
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

    public Visual AnchorElement => Dot;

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
        var isHorizontal = side is PortSide.Left or PortSide.Right;
        var extent = SlotSize + SlotInset;

        Width = isHorizontal ? extent : SlotSize;
        Height = isHorizontal ? SlotSize : extent;

        Slot.HorizontalAlignment = side switch {
            PortSide.Left => HorizontalAlignment.Right,
            PortSide.Right => HorizontalAlignment.Left,
            _ => HorizontalAlignment.Center
        };
        Slot.VerticalAlignment = side switch {
            PortSide.Top => VerticalAlignment.Bottom,
            PortSide.Bottom => VerticalAlignment.Top,
            _ => VerticalAlignment.Center
        };

        Dot.HorizontalAlignment = side switch {
            PortSide.Left => HorizontalAlignment.Left,
            PortSide.Right => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };
        Dot.VerticalAlignment = side switch {
            PortSide.Top => VerticalAlignment.Top,
            PortSide.Bottom => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Center
        };
        Dot.Margin = side switch {
            PortSide.Left => new Thickness(-DotRadius, 0, 0, 0),
            PortSide.Right => new Thickness(0, 0, -DotRadius, 0),
            PortSide.Top => new Thickness(0, -DotRadius, 0, 0),
            _ => new Thickness(0, 0, 0, -DotRadius)
        };
    }
}
