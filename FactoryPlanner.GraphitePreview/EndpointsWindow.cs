using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class EndpointsWindow : PreviewWindow {
    public EndpointsWindow() : base("Endpoints", "Sample flow rates stay fixed while you edit.",
        Study()) {
        Width = 1160;
        Height = 480;
    }

    private static Control Study() {
        var recipe = NodeSpecimen.Gears;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), MinWidth = 1060, Height = 224 };
        var supplyLink = Link(recipe.Inputs[0]);
        var targetLink = Link(recipe.Outputs[0]);
        supplyLink.Margin = new Thickness(110, 4, 0, 0);
        targetLink.Margin = new Thickness(0, 4, 110, 0);
        Grid.SetColumn(targetLink, 1);
        grid.Children.Add(supplyLink);
        grid.Children.Add(targetLink);

        var machine = new NodeComponent { Specimen = recipe };
        Grid.SetColumnSpan(machine, 2);
        grid.Children.Add(machine);
        grid.Children.Add(Endpoint(recipe.Inputs[0], supplyLink, supply: true));
        var target = Endpoint(recipe.Outputs[0], targetLink, supply: false);
        Grid.SetColumn(target, 1);
        grid.Children.Add(target);

        var stage = Specimens.Surface("Canvas", "Rule");
        stage.BorderThickness = new Thickness(1);
        stage.VerticalAlignment = VerticalAlignment.Top;
        stage.Child = new ScrollViewer {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = grid
        };
        return stage;
    }

    private static Line Link(NodePortSpecimen item) => new() {
        StartPoint = new Point(0, 1), EndPoint = new Point(100, 1),
        Stretch = Stretch.Fill, Height = 4, StrokeThickness = 2, VerticalAlignment = VerticalAlignment.Center,
        Stroke = Specimens.Brush(item.Color), StrokeDashArray = [5, 3], IsHitTestVisible = false
    };

    private static Control Endpoint(NodePortSpecimen item, Line link, bool supply) {
        var role = supply ? "External supply" : "Production goal";
        var title = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        title.Children.Add(Specimens.Text(role, "muted", 11));
        title.Children.Add(Specimens.Text(item.Name, "heading", 14));

        var identity = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        identity.Children.Add(NodeComponent.Image(item.Artwork, 30));
        identity.Children.Add(title);

        var rate = new ValueSlider {
            Label = supply ? "Supply limit" : "Goal rate",
            Unit = "/ min", Minimum = 0, Maximum = 600, Value = supply ? 480 : 240,
            Marks = [120, 240, 360, 480, 600], ShowReset = false
        };
        var editor = new StackPanel { Spacing = 8, Width = 270, Margin = new Thickness(8) };
        var unlimited = new ToggleSwitch { IsChecked = true };
        if (supply) {
            AutomationProperties.SetName(unlimited, "Unlimited supply");
            var label = Specimens.Text("Unlimited", "muted", 12);
            label.VerticalAlignment = VerticalAlignment.Center;
            editor.Children.Add(new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 8, Children = { label, unlimited }
            });
        }
        editor.Children.Add(rate);

        var edit = Specimens.Button(string.Empty, "secondary compact");
        edit.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(edit, supply ? "Edit supply limit" : "Edit production goal");
        var flyout = new Flyout {
            Content = editor,
            Placement = supply ? PlacementMode.BottomEdgeAlignedLeft : PlacementMode.BottomEdgeAlignedRight
        };
        edit.Flyout = flyout;
        editor.AddHandler(InputElement.KeyDownEvent, (_, args) => {
            if (args.Key != Key.Enter) return;
            args.Handled = true;
            flyout.Hide();
        }, RoutingStrategies.Bubble, handledEventsToo: true);

        void UpdateReadout() {
            var isUnlimited = supply && unlimited.IsChecked == true;
            rate.IsEnabled = !isUnlimited;
            rate.DisplayText = isUnlimited ? "∞" : null;
            var configuredRate = isUnlimited ? "Unlimited" : $"{rate.Value:0.###} / min";
            edit.Content = supply ? $"Limit: {configuredRate}" : $"Goal: {configuredRate}";
        }
        unlimited.IsCheckedChanged += (_, _) => UpdateReadout();
        rate.PropertyChanged += (_, change) => {
            if (change.Property == ValueSlider.ValueProperty) UpdateReadout();
        };
        UpdateReadout();

        var body = Specimens.Surface("Recess");
        body.Padding = new Thickness(12, 9);
        body.BorderThickness = new Thickness(1);
        body.Child = new StackPanel { Spacing = 8, Children = { identity, edit } };

        return new Grid {
            Width = 180, Margin = new Thickness(14, 0),
            HorizontalAlignment = supply ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { body, Port(item, link, supply) }
        };
    }

    private static ToggleButton Port(NodePortSpecimen item, Line link, bool supply) {
        const int width = 100;
        var handle = new ToggleButton {
            Width = width, Height = 50,
            HorizontalAlignment = supply ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = supply ? new Thickness(0, 0, 1 - width, 0) : new Thickness(1 - width, 0, 0, 0),
            Cursor = new Cursor(StandardCursorType.Hand),
            Content = new Grid {
                Children = {
                    NodeComponent.PortContent(item, vertical: false),
                    NodeComponent.PortSocket(item, vertical: false, leading: !supply)
                }
            }
        };
        handle.Classes.Add("endpoint-handle");
        var label = $"{item.Name} · {item.Rate} {(supply ? "drawn" : "received")}";
        AutomationProperties.SetName(handle, label);
        ToolTip.SetTip(handle, label);
        handle.IsCheckedChanged += (_, _) => link.StrokeThickness = handle.IsChecked == true ? 4 : 2;
        return handle;
    }
}
