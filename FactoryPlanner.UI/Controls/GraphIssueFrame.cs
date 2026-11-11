using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using FactoryPlanner.Calculation;

namespace FactoryPlanner.UI.Controls;

/// <summary>
///     Outlines one connected graph that has a calculation problem and reports its status and diagnostics above it.
/// </summary>
public sealed class GraphIssueFrame : Grid {
    public const double HeaderHeight = 24;

    private readonly TextBlock _status = new() {
        FontSize = 11, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false
    };
    private readonly CalculationIssueBadge _badge = new();

    public GraphIssueFrame() {
        RowDefinitions = new RowDefinitions($"{HeaderHeight},*");
        var outline = new Border {
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), IsHitTestVisible = false
        };
        outline.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("AppUnavailableForegroundBrush"));
        _status.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("AppUnavailableForegroundBrush"));
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        header.Children.Add(_status);
        header.Children.Add(_badge);
        Children.Add(header);
        Children.Add(outline);
        SetRow(outline, 1);
    }

    public CalculationIssueBadge Badge => _badge;
    public string? StatusText => _status.Text;

    public void SetFeedback(PlanGraphFeedback graph) {
        _status.Text = graph.Status switch {
            PlanCalculationStatus.InvalidPlan => "Incomplete plan",
            PlanCalculationStatus.Infeasible => "No feasible solution",
            PlanCalculationStatus.Unbounded => "Unbounded plan",
            PlanCalculationStatus.Failed => "Calculation failed",
            _ => "Issues"
        };
        _badge.SetDiagnostics(graph.Diagnostics);
    }
}
