using Avalonia;
using Avalonia.Controls;

namespace FactoryPlanner.GraphitePreview;

public sealed class RecipeStudyWindow : PreviewWindow {
    private static readonly NodeSpecimen CleaningBot = new() {
        Recipe = "Cleaning Bot", Machine = "Assembler I", Artwork = "assembling-machine-2",
        Rate = "4 / min each", Count = "1",
        Inputs = [
            Port("Circuit Board", "electronic-circuit", "#79BB91"),
            Port("Energy Cell", "advanced-circuit", "#7AB0C5"),
            Port("Machinery Parts", "iron-gear-wheel", "#96A8BC"),
            Port("Polymer Board", "plastic-bar", "#C1A790"),
            Port("Xenoferrite Plate", "iron-plate", "#9E9AB6")
        ],
        Outputs = [Port("Cleaning Bot", "iron-gear-wheel", "#B5A48B")]
    };

    public RecipeStudyWindow() : base("Recipe node", "Cleaning Bot", BuildStudy()) { }

    private static Control BuildStudy() {
        var stage = Specimens.Surface("Canvas", "Rule");
        stage.BorderThickness = new Thickness(1);
        stage.Padding = new Thickness(4, 16);
        stage.Child = new NodeComponent(isRecipeStudy: true) { Specimen = CleaningBot };
        return stage;
    }

    private static NodePortSpecimen Port(string name, string artwork, string color) =>
        new() { Name = name, Artwork = artwork, Rate = "4 / min", Color = color };
}
