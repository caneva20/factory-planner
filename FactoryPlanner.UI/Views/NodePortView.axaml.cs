using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using System;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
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
            Classes.Remove("input");
            Classes.Remove("output");
            Classes.Add(value ? "input" : "output");
            ConnectionAnchor.HorizontalAlignment = value
                ? Avalonia.Layout.HorizontalAlignment.Left
                : Avalonia.Layout.HorizontalAlignment.Right;
            ConnectionAnchor.Margin = value ? new Thickness(3, 0, 0, 0) : new Thickness(0, 0, -1, 0);
            IconArea.HorizontalAlignment = value ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left;
            ValueArea.HorizontalAlignment = value ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right;
            ValueText.HorizontalAlignment = value ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Left;
        }
    }

    public static readonly StyledProperty<Action> OnPressedProperty = AvaloniaProperty.Register<NodePortView, Action>(nameof(OnPressed));

    public Action OnPressed
    {
        get => GetValue(OnPressedProperty);
        set => SetValue(OnPressedProperty, value);
    }

    public static readonly StyledProperty<Action> OnHoverProperty = AvaloniaProperty.Register<NodePortView, Action>(nameof(OnHover));

    public Action OnHover
    {
        get => GetValue(OnHoverProperty);
        set => SetValue(OnHoverProperty, value);
    }

    public NodePortView() {
        InitializeComponent();
    }

    public Visual AnchorElement => ConnectionAnchor;

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        e.Source = this;
        e.Pointer.Capture(null);

        OnPressed();
    }

    protected override void OnPointerEntered(PointerEventArgs e) {
        e.Pointer.Capture(null);

        OnHover();
    }
}
