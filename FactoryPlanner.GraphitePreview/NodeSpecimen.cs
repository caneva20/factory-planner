using Avalonia.Media;

namespace FactoryPlanner.GraphitePreview;

public enum NodeFlow { LeftToRight, RightToLeft, TopToBottom, BottomToTop }

public sealed record NodePortSpecimen {
    public required string Name { get; init; }
    public string? Artwork { get; init; }
    public Geometry? CompactIcon { get; init; }
    public required string Rate { get; init; }
    public required string Color { get; init; }
}

public sealed record NodeSpecimen {
    public required string Machine { get; init; }
    public required string Artwork { get; init; }
    public required string Recipe { get; init; }
    public required string Rate { get; init; }
    public required string Count { get; init; }
    public IReadOnlyList<NodePortSpecimen> Inputs { get; init; } = [];
    public IReadOnlyList<NodePortSpecimen> Outputs { get; init; } = [];

    public static NodeSpecimen Gears { get; } = new() {
        Machine = "Assembling machine 2", Artwork = "assembling-machine-2", Recipe = "Iron gear wheel",
        Rate = "90 / min each", Count = "2.667",
        Inputs = [Port("Iron plate", "iron-plate", "480 / min", "#93B6C7")],
        Outputs = [Port("Iron gear wheel", "iron-gear-wheel", "240 / min", "#B5A48B")]
    };

    public static NodeSpecimen Circuits { get; } = new() {
        Machine = "Assembling machine 2", Artwork = "assembling-machine-2", Recipe = "Advanced circuit",
        Rate = "7.5 / min each", Count = "12.5",
        Inputs = [Port("Electronic circuit", "electronic-circuit", "187.5 / min", "#79BB91"),
            Port("Copper cable", "copper-cable", "375 / min", "#D9A074"),
            Port("Plastic bar", "plastic-bar", "187.5 / min", "#D2D3CB")],
        Outputs = [Port("Advanced circuit", "advanced-circuit", "93.75 / min", "#DC8A7C")]
    };

    public static NodeSpecimen LongNames { get; } = Circuits with {
        Machine = "Assembling machine with a very long name",
        Recipe = "Advanced electronic circuit assembly", Count = "99999.125"
    };

    private static NodePortSpecimen Port(string name, string artwork, string rate, string color) =>
        new() { Name = name, Artwork = artwork, Rate = rate, Color = color };
}
