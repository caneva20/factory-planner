using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace FactoryPlanner.GraphitePreview;

public sealed partial class NodeComponent {
    private readonly bool _isRecipeStudy;
    private readonly Func<IBrush, Button>? _createSetupButton;

    private Control BuildRecipeStudyBody() {
        var body = new Grid {
            RowDefinitions = new RowDefinitions("32,*,48"),
            Background = Brush("HousingBrush")
        };

        var title = Label(Specimen.Recipe, 14, "TextBrush");
        title.FontWeight = FontWeight.SemiBold;
        body.Children.Add(StudyBand(title, "HeaderBrush", new Thickness(0, 0, 0, 1)));

        var machine = StudyBand(BuildStudyMachineRow(), "HeaderBrush", new Thickness(0, 1, 0, 0));
        Grid.SetRow(machine, 2);
        body.Children.Add(machine);

        if (_createSetupButton is not null) {
            var button = _createSetupButton(Brush("TextBrush"));
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.VerticalAlignment = VerticalAlignment.Bottom;
            button.Margin = new Thickness(0, 0, 8, 8);
            Grid.SetRow(button, 1);
            body.Children.Add(button);
        }

        var rate = Label("", 26, "TextBrush");
        rate.FontWeight = FontWeight.SemiBold;
        rate.Inlines = new InlineCollection {
            new Run("4"), new Run(" /min") { FontSize = 12, Foreground = Brush("MutedBrush") }
        };
        var equation = Label("= 1 × 4/min", 12, "MutedBrush");
        var recipeArtwork = Specimen.Outputs.FirstOrDefault()?.Artwork ?? Specimen.Artwork;

        var rateDetails = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { rate, equation } };
        var readout = new Grid { ColumnDefinitions = new ColumnDefinitions("96,*"), ColumnSpacing = 12 };
        readout.Children.Add(Image(recipeArtwork, 88));
        Grid.SetColumn(rateDetails, 1);
        readout.Children.Add(rateDetails);
        var module = StudyBand(readout, "RecessBrush", new Thickness(1));
        module.Height = 120;
        module.Margin = new Thickness(12, 0);
        module.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(module, 1);
        body.Children.Add(module);

        return Frame(body, new Thickness(IsSelected ? 2 : 1), "NodeBody");
    }

    private Control BuildStudyMachineRow() {
        var count = Label(Specimen.Count, 22, "TextBrush");
        count.FontWeight = FontWeight.SemiBold;
        var multiplier = Label("×", 14, "MutedBrush");
        Grid.SetColumn(multiplier, 1);
        var picker = new ComboBox {
            Name = "StudyMachine",
            ItemsSource = new[] { Specimen.Machine, "Assembler II" },
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ItemTemplate = new FuncDataTemplate<string>((name, _) => new StackPanel {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { Image(Specimen.Artwork, 16), Label(name ?? "", 12, "TextBrush") }
            })
        };
        AutomationProperties.SetName(picker, "Machine");
        Grid.SetColumn(picker, 2);
        return new Grid {
            ColumnDefinitions = new ColumnDefinitions("36,Auto,*"), ColumnSpacing = 6,
            Children = { count, multiplier, picker }
        };
    }

    private static Control StudyPortContent(NodePortSpecimen port) {
        var flow = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*"), ColumnSpacing = 5 };
        var rate = PortRate(port);
        Grid.SetColumn(rate, 1);
        flow.Children.Add(Image(port.Artwork, 24));
        flow.Children.Add(rate);
        return new StackPanel {
            Margin = new Thickness(7, 0), Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
            Children = { Label(port.Name, 11, "MutedBrush"), flow }
        };
    }

    private static Border StudyBand(Control content, string material, Thickness edges) => new() {
        Background = Brush(material), BorderBrush = Brush("RuleBrush"), BorderThickness = edges,
        Padding = new Thickness(10, 0), Child = content
    };
}
