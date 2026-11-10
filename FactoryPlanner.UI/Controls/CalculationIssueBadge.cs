using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using FactoryPlanner.Calculation;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public sealed class CalculationIssueBadge : UserControl {
    private readonly Button _button;
    private readonly StackPanel _messages = new() { Spacing = 8, MaxWidth = 280 };
    private IDisposable? _severityForegroundBinding;
    private IDisposable? _severityBorderBinding;

    public IReadOnlyList<PlanDiagnostic> Diagnostics { get; private set; } = [];
    public bool IsExpanded => ToolTip.GetIsOpen(_button);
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
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _button.Click += (_, e) => e.Handled = true;
        _button.Bind(BackgroundProperty, new DynamicResourceExtension("AppSurfaceBrush"));
        var tooltip = new ToolTip { Content = _messages, Padding = new Thickness(8), BorderThickness = new Thickness(1) };
        tooltip.Bind(BackgroundProperty, new DynamicResourceExtension("AppSurfaceBrush"));
        tooltip.Bind(BorderBrushProperty, new DynamicResourceExtension("AppBorderBrush"));
        ToolTip.SetTip(_button, tooltip);
        ToolTip.SetPlacement(_button, PlacementMode.BottomEdgeAlignedLeft);
        Content = _button;
        DetachedFromVisualTree += (_, _) => ToolTip.SetIsOpen(_button, false);
    }

    public void SetDiagnostics(IReadOnlyList<PlanDiagnostic> diagnostics) {
        if (Diagnostics.SequenceEqual(diagnostics)) return;
        ToolTip.SetIsOpen(_button, false);
        Diagnostics = diagnostics;
        IsVisible = diagnostics.Count > 0;
        _messages.Children.Clear();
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

        var severity = diagnostics.Max(diagnostic => diagnostic.Severity);
        var label = severity switch {
            PlanDiagnosticSeverity.Error => "Error",
            PlanDiagnosticSeverity.Warning => "Warning",
            _ => "Information"
        };
        // Replacing bindings on every change; the previous ones are disposed first
        // so repeated updates do not stack resource subscriptions on the button.
        _severityForegroundBinding?.Dispose();
        _severityBorderBinding?.Dispose();
        _severityForegroundBinding = _button.Bind(ForegroundProperty, new DynamicResourceExtension(SeverityBrush(severity)));
        _severityBorderBinding = _button.Bind(BorderBrushProperty, new DynamicResourceExtension(SeverityBrush(severity)));
        _button.Content = $"{label[0]} {diagnostics.Count}";
        AutomationProperties.SetName(_button, $"{label}: {diagnostics.Count} calculation issues. Hover for details");
        foreach (var diagnostic in diagnostics) {
            var text = new TextBlock {
                Text = $"{diagnostic.Severity}: {diagnostic.Message}",
                FontSize = 13, FontWeight = FontWeight.Normal, TextWrapping = TextWrapping.Wrap
            };
            text.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension(SeverityBrush(diagnostic.Severity)));
            _messages.Children.Add(text);
        }
    }

    internal static bool ContainsSource(object? source) => source is Visual visual
        && (visual is CalculationIssueBadge || visual.FindAncestorOfType<CalculationIssueBadge>() != null);
}
