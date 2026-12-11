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
        stage.Child = nodes;
        return stage;
    }
}
