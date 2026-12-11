using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.Calculation;
using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Markup.Xaml.MarkupExtensions;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Views;

public partial class NodePortView : UserControl {
    private PortSide _side;
    private bool _isPower;
    private IDisposable? _diagnosticBrushBinding;
    internal IReadOnlyList<PlanDiagnostic> Diagnostics { get; private set; } = [];
    internal event Action? DiagnosticsChanged;
    internal Control DiagnosticAnchor => DiagnosticMarker;

    public static readonly StyledProperty<string> ProductNameProperty =
        AvaloniaProperty.Register<NodePortView, string>(nameof(ProductName));

    public string ProductName
    {
        get => GetValue(ProductNameProperty);
        set {
            SetValue(ProductNameProperty, value);
            ProductText.Text = value;
            UpdateToolTip();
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
            UpdateToolTip();
        }
    }

    /// <summary>Shows the port as an icon and rate on a recessed tab, half height beside a horizontal node. Set before <see cref="Side" />.</summary>
    public bool IsPower
    {
        get => _isPower;
        set
        {
            if (value == _isPower) return;
            _isPower = value;
            Classes.Set("power", value);
            ProductText.IsVisible = !value;
            ProductIcon.Width = ProductIcon.Height = value ? 14 : 28;
            PortMeta.Spacing = value ? 4 : 6;
            ValueText.FontSize = value ? 12 : 13;
            UpdateToolTip();
        }
    }

    private void UpdateToolTip() {
        var tip = _isPower && !string.IsNullOrWhiteSpace(ValueLabel) ? $"{ProductName}: {ValueLabel}" : ProductName;
        ToolTip.SetTip(this, tip);
        Avalonia.Automation.AutomationProperties.SetName(this, tip);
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

    internal void SetDiagnostics(IReadOnlyList<PlanDiagnostic> diagnostics) {
        if (Diagnostics.Select(CalculationDiagnosticIdentity.Key).SequenceEqual(diagnostics.Select(CalculationDiagnosticIdentity.Key))) return;
        Diagnostics = diagnostics;
        var highestSeverity = diagnostics.Count > 0 ? diagnostics.Max(diagnostic => diagnostic.Severity) : (PlanDiagnosticSeverity?)null;
        Classes.Set("calculation-warning", highestSeverity == PlanDiagnosticSeverity.Warning);
        Classes.Set("calculation-error", highestSeverity == PlanDiagnosticSeverity.Error);
        DiagnosticMarker.IsVisible = diagnostics.Count > 0;
        _diagnosticBrushBinding?.Dispose();
        _diagnosticBrushBinding = null;
        if (diagnostics.Count > 0) {
            var severity = diagnostics.Max(diagnostic => diagnostic.Severity);
            DiagnosticMarker.CornerRadius = new CornerRadius(severity == PlanDiagnosticSeverity.Error ? 0 : 3);
            var brush = severity switch {
                PlanDiagnosticSeverity.Error => "NodeCountErrorBrush",
                PlanDiagnosticSeverity.Warning => "NodeWarningForegroundBrush",
                _ => "NodeTextBrush"
            };
            _diagnosticBrushBinding = DiagnosticMarker.Bind(BackgroundProperty, new DynamicResourceExtension(brush));
        }
        Avalonia.Automation.AutomationProperties.SetHelpText(this,
            string.Join(". ", diagnostics.Select(diagnostic => $"{diagnostic.Severity}: {diagnostic.Message}")));
        DiagnosticsChanged?.Invoke();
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
        var compact = _isPower && !vertical;
        Width = vertical ? NodeLayout.VerticalPortWidth : compact ? NodeLayout.PowerPortWidth : NodeLayout.HorizontalPortWidth;
        Height = vertical ? NodeLayout.VerticalPortHeight : compact ? NodeLayout.PowerPortHeight : NodeLayout.HorizontalPortHeight;
        Outline.Data = CreateOutline(side);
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
        PortMeta.HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        ProductText.TextAlignment = vertical ? TextAlignment.Center : TextAlignment.Left;
        PortContent.Margin = side switch {
            PortSide.Left => new Thickness(8, 0, 28, 0),
            PortSide.Right => new Thickness(28, 0, 8, 0),
            PortSide.Top => new Thickness(8, 0, 8, 25),
            _ => new Thickness(8, 25, 8, 0)
        };
        Socket.Width = vertical ? 20 : 10;
        Socket.Height = vertical ? 10 : compact ? 16 : 20;
        var outward = side.Outward();
        Socket.RenderTransform = new TranslateTransform(outward.X * 5, outward.Y * 5);
        // Keep the marker clear of the 25px section covered by the node body.
        DiagnosticMarker.Margin = side switch {
            PortSide.Left => new Thickness(0, 3, 30, 0),
            PortSide.Bottom => new Thickness(0, 28, 5, 0),
            _ => new Thickness(0, 3, 5, 0)
        };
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
