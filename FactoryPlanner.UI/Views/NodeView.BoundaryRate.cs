using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using FactoryPlanner.Models;
using FactoryPlanner.UI.Controls;
using System;

namespace FactoryPlanner.UI.Views;

public partial class NodeView {
    internal Action<double?, double?>? OnBoundaryRateChanged { get; set; }

    private void UpdateBoundaryRate() {
        var (multiplier, suffix) = GetRateScale();
        BoundaryRateButton.Content = Node switch {
            SupplyNode { MaximumRate: { } cap } => $"Limit: {cap * multiplier:0.###} {suffix}",
            SupplyNode => "Limit: Unlimited",
            TargetNode target => $"Goal: {target.Rate * multiplier:0.###} {suffix}",
            _ => ""
        };
        AutomationProperties.SetName(BoundaryRateButton, Node is SupplyNode ? "Edit supply limit" : "Edit production goal");
    }

    private void ShowBoundaryRateEditor() {
        var node = Node;
        var isSupply = node is SupplyNode;
        var original = node is SupplyNode supply ? supply.MaximumRate : ((TargetNode)node).Rate;
        var (multiplier, suffix) = GetRateScale();
        var rate = new ValueSlider {
            Label = isSupply ? "Supply limit" : "Goal rate",
            Unit = suffix, Maximum = 600, NumericMaximum = decimal.MaxValue,
            Value = original.GetValueOrDefault() * multiplier,
            Marks = [120, 240, 360, 480, 600], ShowReset = false
        };
        var initialValue = rate.Value;
        var editor = new StackPanel { Spacing = 8, Width = 270, Margin = new Thickness(8) };
        var unlimited = new ToggleSwitch { IsChecked = isSupply && original is null };
        if (isSupply) {
            AutomationProperties.SetName(unlimited, "Unlimited supply");
            editor.Children.Add(new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children = {
                    new AppText { Text = "Unlimited", Role = AppTextRole.Caption, Tone = AppTextTone.Muted,
                        VerticalAlignment = VerticalAlignment.Center },
                    unlimited
                }
            });
        }
        void UpdateUnlimited() {
            rate.IsEnabled = unlimited.IsChecked != true;
            rate.DisplayText = rate.IsEnabled ? null : "∞";
        }
        unlimited.IsCheckedChanged += (_, _) => UpdateUnlimited();
        UpdateUnlimited();
        editor.Children.Add(rate);

        var flyout = new Flyout {
            Content = editor,
            Placement = isSupply ? PlacementMode.BottomEdgeAlignedLeft : PlacementMode.BottomEdgeAlignedRight
        };
        var canceled = false;
        editor.AddHandler(KeyDownEvent, (_, args) => {
            if (args.Key != Key.Escape) return;
            args.Handled = true;
            canceled = true;
            flyout.Hide();
        }, RoutingStrategies.Tunnel);
        editor.AddHandler(KeyDownEvent, (_, args) => {
            if (args.Key != Key.Enter) return;
            args.Handled = true;
            flyout.Hide();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        flyout.Closed += (_, _) => {
            if (canceled || !ReferenceEquals(Node, node) || !this.IsAttachedToVisualTree()) return;
            double? value = unlimited.IsChecked == true ? null
                : original.HasValue && rate.Value == initialValue ? original : rate.Value / multiplier;
            if (value != original) OnBoundaryRateChanged?.Invoke(original, value);
        };
        flyout.ShowAt(BoundaryRateButton);
    }
}
