using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public sealed class CalculationIssueBadge : UserControl {
    private readonly Button _button;
    private readonly StackPanel _messages = new() { Spacing = 8, MaxWidth = 280 };
    private readonly StackPanel _hoverMessages = new() { Spacing = 8, MaxWidth = 280 };
    private readonly Flyout _flyout;
    private readonly ToolTip _tooltip;
    private IDisposable? _severityForegroundBinding;
    private IDisposable? _severityBorderBinding;
    private IDisposable? _backgroundBinding;

    public IReadOnlyList<PlanDiagnostic> Diagnostics { get; private set; } = [];
    public bool IsExpanded => ClickToOpen ? _flyout.IsOpen : ToolTip.GetIsOpen(_button);
    public static readonly StyledProperty<bool> ClickToOpenProperty =
        AvaloniaProperty.Register<CalculationIssueBadge, bool>(nameof(ClickToOpen));

    public bool ClickToOpen {
        get => GetValue(ClickToOpenProperty);
        set => SetValue(ClickToOpenProperty, value);
    }
    internal bool IsSeverityBound => _severityForegroundBinding != null;

    internal static Color SeverityColor(PlanDiagnosticSeverity severity) => Color.Parse(severity switch {
        PlanDiagnosticSeverity.Error => "#FF9C94",
        PlanDiagnosticSeverity.Warning => "#F2C66D",
        _ => "#9CCBFF"
    });

    private static string SeverityBrush(PlanDiagnosticSeverity severity) => severity switch {
        PlanDiagnosticSeverity.Error => "AppUnavailableForegroundBrush",
        PlanDiagnosticSeverity.Warning => "WorkspaceWarningForegroundBrush",
        _ => "AppStrongForegroundBrush"
    };

    public CalculationIssueBadge() {
        IsVisible = false;
        _button = new Button {
            MinWidth = 28, Height = 24, MinHeight = 0, Padding = new Thickness(6, 2),
            FontSize = 11, FontWeight = FontWeight.SemiBold,
            CornerRadius = new CornerRadius(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var close = new IconButton { Label = "Close diagnostics", Content = new AppIcon { Icon = AppIconName.Close, Width = 10, Height = 10 } };
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new Thickness(8, 0, 0, 0);
        var popup = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Width = 300 };
        var scroll = new ScrollViewer { Content = _messages, MaxHeight = 320, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        popup.Children.Add(scroll);
        Grid.SetColumn(close, 1);
        popup.Children.Add(close);
        _flyout = new Flyout { Content = popup, Placement = PlacementMode.RightEdgeAlignedTop };
        close.Click += (_, _) => { _flyout.Hide(); _button.Focus(); };
        _button.Click += (_, e) => {
            if (ClickToOpen && Diagnostics.Count > 0) {
                if (_flyout.IsOpen) _flyout.Hide();
                else _flyout.ShowAt(_button);
            }
            e.Handled = true;
        };
        BindTriggerBackground();
        _tooltip = new ToolTip { Content = _hoverMessages, Padding = new Thickness(8), BorderThickness = new Thickness(1) };
        _tooltip.Bind(BackgroundProperty, new DynamicResourceExtension("AppSurfaceBrush"));
        _tooltip.Bind(BorderBrushProperty, new DynamicResourceExtension("AppBorderBrush"));
        ToolTip.SetTip(_button, _tooltip);
        ToolTip.SetPlacement(_button, PlacementMode.BottomEdgeAlignedLeft);
        Content = _button;
        DetachedFromVisualTree += (_, _) => Close();
    }

    private void Close() {
        ToolTip.SetIsOpen(_button, false);
        _flyout.Hide();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property != ClickToOpenProperty) return;
        Close();
        ToolTip.SetTip(_button, ClickToOpen ? null : _tooltip);
        _button.MinWidth = ClickToOpen ? 24 : 28;
        _button.Padding = ClickToOpen ? new Thickness(4) : new Thickness(6, 2);
        _button.BorderThickness = ClickToOpen ? new Thickness(0) : new Thickness(1);
        BindTriggerBackground();
        if (Diagnostics.Count > 0) BindSeverity();
        UpdateTrigger();
    }

    private void BindTriggerBackground() {
        _backgroundBinding?.Dispose();
        _backgroundBinding = _button.Bind(BackgroundProperty,
            new DynamicResourceExtension(ClickToOpen ? "NodeHeaderBrush" : "AppSurfaceBrush"));
    }

    private void UpdateTrigger() {
        if (Diagnostics.Count == 0) return;
        var label = Diagnostics.Max(d => d.Severity).ToString();
        _button.Content = ClickToOpen
            ? new AppIcon { Icon = AppIconName.Alert, Width = 14, Height = 14 }
            : $"{label[0]} {Diagnostics.Count}";
        var issue = Diagnostics.Count == 1 ? "issue" : "issues";
        AutomationProperties.SetName(_button, $"{label}: {Diagnostics.Count} calculation {issue}. {(ClickToOpen ? "Open" : "Hover for")} details");
    }

    public void SetDiagnostics(IReadOnlyList<PlanDiagnostic> diagnostics) {
        if (Diagnostics.Select(CalculationDiagnosticIdentity.Key).SequenceEqual(diagnostics.Select(CalculationDiagnosticIdentity.Key))) return;
        Close();
        Diagnostics = diagnostics;
        IsVisible = diagnostics.Count > 0;
        _messages.Children.Clear();
        _hoverMessages.Children.Clear();
        if (diagnostics.Count == 0) {
            // Disposing the severity bindings, so a badge that clears mid-flight
            // does not keep brushes from the previous severity hidden behind the scenes.
            _severityForegroundBinding?.Dispose();
            _severityBorderBinding?.Dispose();
            _severityForegroundBinding = null;
            _severityBorderBinding = null;
            AutomationProperties.SetName(_button, string.Empty);
            _button.Content = null;
            return;
        }

        BindSeverity();
        UpdateTrigger();
        foreach (var diagnostic in diagnostics) {
            _messages.Children.Add(CreateMessage(diagnostic));
            _hoverMessages.Children.Add(CreateMessage(diagnostic));
        }
    }

    private void BindSeverity() {
        var severity = Diagnostics.Max(diagnostic => diagnostic.Severity);
        // Replacing bindings on every change; the previous ones are disposed first
        // so repeated updates do not stack resource subscriptions on the button.
        _severityForegroundBinding?.Dispose();
        _severityBorderBinding?.Dispose();
        var brush = ClickToOpen ? severity switch {
            PlanDiagnosticSeverity.Error => "NodeCountErrorBrush",
            PlanDiagnosticSeverity.Warning => "NodeWarningForegroundBrush",
            _ => "NodeTextBrush"
        } : SeverityBrush(severity);
        _severityForegroundBinding = _button.Bind(ForegroundProperty, new DynamicResourceExtension(brush));
        _severityBorderBinding = _button.Bind(BorderBrushProperty, new DynamicResourceExtension(brush));
    }

    internal static Control CreateMessage(PlanDiagnostic diagnostic) {
        var panel = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var severity = new AppIcon {
            Icon = diagnostic.Severity switch {
                PlanDiagnosticSeverity.Error => AppIconName.Error,
                PlanDiagnosticSeverity.Warning => AppIconName.Alert,
                _ => AppIconName.Information
            },
            Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 8, 0)
        };
        severity.Bind(ForegroundProperty, new DynamicResourceExtension(SeverityBrush(diagnostic.Severity)));
        AutomationProperties.SetName(severity, diagnostic.Severity.ToString());
        AutomationProperties.SetHelpText(panel, $"{diagnostic.Severity}: {diagnostic.Message}");
        panel.Children.Add(severity);
        var message = new TextBlock { Text = diagnostic.Message, FontSize = 13, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(message, 1);
        panel.Children.Add(message);
        return panel;
    }

    internal static bool ContainsSource(object? source) => source is Visual visual
        && (visual is CalculationIssueBadge || visual.FindAncestorOfType<CalculationIssueBadge>() != null);
}
