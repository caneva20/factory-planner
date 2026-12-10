using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.GraphitePreview;

public sealed class PowerWindow : PreviewWindow {
    private static readonly NodePortSpecimen ElectricityDraw = new() {
        Name = "Electricity", Rate = "8 kW", Color = ItemColors.ForKey("electricity").ToString(),
        CompactIcon = StreamGeometry.Parse("M13,1 L4,14 H10 L9,23 L20,10 H14 Z")
    };
    private static readonly NodePortSpecimen ElectricitySent = ElectricityDraw with { Rate = "75 kW" };
    private static readonly NodePortSpecimen ShaftDraw = new() {
        Name = "Shaft power", Rate = "80 kW", Color = ItemColors.ForKey("shaft-power").ToString(),
        CompactIcon = StreamGeometry.Parse("M2,9 H6 V5 H10 V9 H14 V5 H18 V9 H22 V15 H18 V19 H14 V15 H10 V19 H6 V15 H2 Z")
    };
    private static readonly NodeSpecimen Assembler = NodeSpecimen.Gears with {
        Count = "2",
        Inputs = [NodeSpecimen.Gears.Inputs[0] with { Rate = "360 / min" }, ElectricityDraw],
        Outputs = [NodeSpecimen.Gears.Outputs[0] with { Rate = "180 / min" }]
    };
    private static readonly NodeSpecimen Generator = new() {
        Machine = "Generator", Artwork = "assembling-machine-2", Recipe = "Generate electricity",
        Rate = "15 cycles / min", Count = "1", Inputs = [ShaftDraw], Outputs = [ElectricitySent]
    };

    public PowerWindow() : base("Power", "Unconnected power ports", Study()) { }

    private static Control Study() {
        var nodes = Specimens.Row(
            new NodeComponent { Specimen = Assembler },
            new NodeComponent { Specimen = Generator });
        nodes.Margin = new Thickness(12);
        nodes.HorizontalAlignment = HorizontalAlignment.Center;

        var stage = Specimens.Surface("Canvas", "Rule");
        stage.BorderThickness = new Thickness(1);
        stage.Child = new StackPanel { Children = { nodes, PlanPower() } };
        return stage;
    }

    private static Border PlanPower() {
        var totals = new Grid {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 24, RowSpacing = 6
        };
        AddCell(0, 0, "Plan power", "heading");
        AddCell(0, 1, "Drawn from outside", "muted");
        AddCell(0, 2, "Sent outside", "muted");
        AddCell(1, 0, ElectricityDraw.Name);
        AddCell(1, 1, ElectricityDraw.Rate);
        AddCell(1, 2, ElectricitySent.Rate);
        AddCell(2, 0, ShaftDraw.Name);
        AddCell(2, 1, ShaftDraw.Rate);
        AddCell(2, 2, "0 W");

        var bar = Specimens.Surface("Housing", "Rule");
        bar.BorderThickness = new Thickness(0, 1, 0, 0);
        bar.Padding = new Thickness(12, 8);
        bar.Child = totals;
        return bar;

        void AddCell(int row, int column, string text, string style = "") {
            var cell = Specimens.Text(text, style);
            cell.VerticalAlignment = VerticalAlignment.Center;
            if (column > 0) cell.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            totals.Children.Add(cell);
        }
    }
}
