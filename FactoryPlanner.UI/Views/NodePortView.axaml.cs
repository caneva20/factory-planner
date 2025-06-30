using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
    public static readonly StyledProperty<SolidColorBrush> BackgroundColorProperty =
        AvaloniaProperty.Register<NodePortView, SolidColorBrush>(nameof(BackgroundColor));

    public SolidColorBrush BackgroundColor
    {
        get => GetValue(BackgroundColorProperty);
        set => SetValue(BackgroundColorProperty, value);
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