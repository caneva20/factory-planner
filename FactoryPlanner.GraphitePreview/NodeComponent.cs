using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace FactoryPlanner.GraphitePreview;

/// <summary>A presentation-only node, including its body, tabs and sockets.</summary>
public sealed partial class NodeComponent : UserControl {
    public static readonly StyledProperty<NodeSpecimen> SpecimenProperty =
        AvaloniaProperty.Register<NodeComponent, NodeSpecimen>(nameof(Specimen), NodeSpecimen.Gears);
    public static readonly StyledProperty<NodeFlow> FlowProperty =
        AvaloniaProperty.Register<NodeComponent, NodeFlow>(nameof(Flow));
    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<NodeComponent, bool>(nameof(IsSelected));

    private static readonly Dictionary<string, Bitmap> Artwork = new();
    private readonly List<Border> _frames = [];

    public NodeSpecimen Specimen { get => GetValue(SpecimenProperty); set => SetValue(SpecimenProperty, value); }
    public NodeFlow Flow { get => GetValue(FlowProperty); set => SetValue(FlowProperty, value); }
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

    public NodeComponent() : this(false) { }

    internal NodeComponent(bool isRecipeStudy, Func<IBrush, Button>? createSetupButton = null) {
        _isRecipeStudy = isRecipeStudy;
        _createSetupButton = createSetupButton;
        ClipToBounds = false;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Rebuild();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == SpecimenProperty) ResetCount();
        if (change.Property == SpecimenProperty || change.Property == FlowProperty)
            Rebuild();
        else if (change.Property == IsSelectedProperty) UpdateSelection();
    }

    private void Rebuild() {
        _frames.Clear();
        var vertical = Flow is NodeFlow.TopToBottom or NodeFlow.BottomToTop;
        var reverse = Flow is NodeFlow.RightToLeft or NodeFlow.BottomToTop;
        var bodyBounds = new Rect(0, 0, 225, _isRecipeStudy ? 400 : 200);
        var tabs = new List<(NodePortSpecimen Port, Rect Bounds, bool Leading)>();
        AddPorts(Specimen.Inputs, !reverse);
        AddPorts(Specimen.Outputs, reverse);
        var bounds = tabs.Aggregate(bodyBounds, (area, tab) => area.Union(tab.Bounds));
        var offset = new Vector(4 - bounds.X, 4 - bounds.Y);
        var canvas = new Canvas { Width = bounds.Width + 8, Height = bounds.Height + 8 };
        foreach (var tab in tabs)
            Place(canvas, BuildPort(tab.Port, vertical, tab.Leading), tab.Bounds.Translate(offset));
        Place(canvas, BuildBody(), bodyBounds.Translate(offset));
        Content = canvas;

        void AddPorts(IReadOnlyList<NodePortSpecimen> ports, bool leading) {
            var pinned = vertical ? [] : ports.Where(port => port.CompactIcon is not null).ToArray();
            for (var i = 0; i < pinned.Length; i++) {
                tabs.Add((pinned[i], new Rect(leading ? -75 : bodyBounds.Width, 25 + i * 25, 75, 25), leading));
            }

            var regular = pinned.Length == 0 ? ports : ports.Where(port => port.CompactIcon is null).ToArray();
            var top = pinned.Length == 0 ? 0 : 25 + pinned.Length * 25;
            var size = vertical ? 75 : 50;
            var span = vertical ? bodyBounds.Width : bodyBounds.Height;
            var pitch = vertical ? 100 : 75;
            if (top > 0 && regular.Count > 1 && top + (regular.Count - 1) * pitch + size > span) {
                pitch = size;
            }

            var centered = Math.Floor(((span - (regular.Count - 1) * pitch - size) / 2) / 25 + .5) * 25;
            var start = pinned.Length == 0 ? centered : Math.Max(top, centered);
            for (var i = 0; i < regular.Count; i++) {
                var rect = vertical
                    ? new Rect(start + i * pitch, leading ? -75 : bodyBounds.Height, 75, 75)
                    : new Rect(leading ? -100 : bodyBounds.Width, start + i * pitch, 100, 50);
                if (vertical && regular[i].CompactIcon is not null) {
                    rect = new Rect(rect.X, leading ? -rect.Height / 2 : rect.Y, rect.Width, rect.Height / 2);
                }
                tabs.Add((regular[i], rect, leading));
            }
        }
    }

    private Control BuildBody() {
        if (_isRecipeStudy) return BuildRecipeStudyBody();

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("16,*,24"), ColumnSpacing = 6, Margin = new Thickness(8, 0) };
        header.Children.Add(Image(Specimen.Artwork, 16));
        var machine = Label(Specimen.Machine, 12, "TextBrush");
        machine.FontWeight = FontWeight.SemiBold;
        Grid.SetColumn(machine, 1);
        header.Children.Add(machine);
        var ribs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        for (var i = 0; i < 5; i++) ribs.Children.Add(new Border { Width = 1, Height = 11, Background = Brush("SteelBrush") });
        Grid.SetColumn(ribs, 2);
        header.Children.Add(ribs);

        var hero = new Grid { ColumnDefinitions = new ColumnDefinitions("96,12,*"), Margin = new Thickness(12, 0) };
        hero.Children.Add(new Border {
            Width = 96, Height = 96, Background = Brush("RecessBrush"), BorderBrush = Brush("RuleBrush"),
            BorderThickness = new Thickness(1), Child = Image(Specimen.Artwork, 84)
        });
        var recipe = Label(Specimen.Recipe, 16, "TextBrush");
        recipe.TextWrapping = TextWrapping.Wrap;
        recipe.MaxLines = 2;
        recipe.LineHeight = 18;
        recipe.FontWeight = FontWeight.SemiBold;
        var products = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Margin = new Thickness(0, 4, 0, 0) };
        var materialOutputs = Specimen.Outputs.Where(port => port.CompactIcon is null).ToArray();
        foreach (var port in materialOutputs.Take(3)) products.Children.Add(Image(port.Artwork, 24));
        if (materialOutputs.Length > 3) products.Children.Add(Label($"+{materialOutputs.Length - 3}", 11, "MutedBrush"));
        var details = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
        details.Children.Add(recipe);
        details.Children.Add(Label(Specimen.Rate, 11, "MutedBrush"));
        if (products.Children.Count > 0) details.Children.Add(products);
        Grid.SetColumn(details, 2);
        hero.Children.Add(details);

        var count = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        count.Children.Add(BuildCountEditor());
        count.Children.Add(Label("machines", 12, "MutedBrush"));
        var body = new Grid { RowDefinitions = new RowDefinitions("25,125,50"), Background = Brush("HousingBrush") };
        body.Children.Add(new Border { Background = Brush("HeaderBrush"), Child = header });
        Grid.SetRow(hero, 1);
        body.Children.Add(hero);
        var footer = new Border { Background = Brush("RecessBrush"), BorderBrush = Brush("RuleBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Child = count };
        Grid.SetRow(footer, 2);
        body.Children.Add(footer);
        ToolTip.SetTip(body, $"{Specimen.Machine}\n{Specimen.Recipe}");
        var frame = Frame(body, new Thickness(IsSelected ? 2 : 1), "NodeBody");
        var errors = new Canvas { IsHitTestVisible = false };
        Canvas.SetTop(_countError, 208);
        errors.Children.Add(_countError);
        frame.Children.Add(errors);
        return frame;
    }

    private Control BuildPort(NodePortSpecimen port, bool vertical, bool leading) {
        var tab = port.CompactIcon is { } icon
            ? PowerPortContent(port, icon)
            : _isRecipeStudy && !vertical ? StudyPortContent(port) : PortContent(port, vertical);
        var content = new Grid { Background = Brush("HousingBrush"), Children = { tab } };
        var edge = IsSelected ? 2 : 1;
        var thickness = vertical
            ? new Thickness(edge, leading ? edge : 0, edge, leading ? 0 : edge)
            : new Thickness(leading ? edge : 0, edge, leading ? 0 : edge, edge);
        var frame = Frame(content, thickness, "NodePort");
        frame.Children.Add(PortSocket(port, vertical, leading));
        ToolTip.SetTip(frame, $"{port.Name}: {port.Rate}");
        return frame;
    }

    internal static Grid PortContent(NodePortSpecimen port, bool vertical) {
        var labels = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(Label(port.Name, 11, "MutedBrush"));
        labels.Children.Add(PortRate(port));
        var layout = new Grid { Margin = new Thickness(vertical ? 4 : 5, 4) };
        if (vertical) {
            layout.RowDefinitions = new RowDefinitions("24,*");
            foreach (var label in labels.Children.OfType<TextBlock>()) label.TextAlignment = TextAlignment.Center;
            Grid.SetRow(labels, 1);
        } else {
            layout.ColumnDefinitions = new ColumnDefinitions("24,*");
            layout.ColumnSpacing = 5;
            Grid.SetColumn(labels, 1);
        }
        layout.Children.Add(Image(port.Artwork, 24));
        layout.Children.Add(labels);
        return layout;
    }

    private static TextBlock PortRate(NodePortSpecimen port) {
        var rate = Label("", 13, "TextBrush");
        rate.FontWeight = FontWeight.SemiBold;
        var rateParts = port.Rate.Split(" / ", 2, StringSplitOptions.None);
        var inlines = new InlineCollection { new Run(rateParts[0]) };
        if (rateParts.Length == 2) inlines.Add(new Run(" /" + rateParts[1]) { FontSize = 9 });
        rate.Inlines = inlines;
        return rate;
    }

    internal static Border PortSocket(NodePortSpecimen port, bool vertical, bool leading) => new() {
        Width = vertical ? 16 : 6, Height = vertical ? 6 : 16,
        Background = Brush("FieldBrush"), BorderBrush = Specimens.Brush(port.Color), BorderThickness = new Thickness(2),
        HorizontalAlignment = vertical ? HorizontalAlignment.Center : leading ? HorizontalAlignment.Left : HorizontalAlignment.Right,
        VerticalAlignment = vertical ? leading ? VerticalAlignment.Top : VerticalAlignment.Bottom : VerticalAlignment.Center,
        Margin = vertical ? new Thickness(0, leading ? -3 : 0, 0, leading ? 0 : -3) : new Thickness(leading ? -3 : 0, 0, leading ? 0 : -3, 0)
    };

    private Grid Frame(Control content, Thickness thickness, string name) {
        var frame = new Grid { Name = name };
        frame.Children.Add(content);
        var outline = new Border {
            BorderBrush = Brush(IsSelected ? "AmberBrush" : "SteelBrush"), BorderThickness = thickness,
            IsHitTestVisible = false
        };
        frame.Children.Add(outline);
        _frames.Add(outline);
        return frame;
    }

    private void UpdateSelection() {
        var edge = IsSelected ? 2 : 1;
        foreach (var frame in _frames) {
            var old = frame.BorderThickness;
            frame.BorderBrush = Brush(IsSelected ? "AmberBrush" : "SteelBrush");
            frame.BorderThickness = new Thickness(old.Left > 0 ? edge : 0, old.Top > 0 ? edge : 0,
                old.Right > 0 ? edge : 0, old.Bottom > 0 ? edge : 0);
        }
    }

    private static TextBlock Label(string text, double size, string brush) => new() {
        Text = text, FontSize = size, Foreground = Brush(brush), VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static IBrush Brush(string key) => Application.Current is { } app && app.FindResource(app.ActualThemeVariant, "Graphite" + key) is IBrush brush
        ? brush : throw new InvalidOperationException($"Missing preview brush {key}.");

    internal static Image Image(string? artwork, double size) {
        Bitmap? bitmap = null;
        if (artwork is not null && !Artwork.TryGetValue(artwork, out bitmap)) {
            using var stream = AssetLoader.Open(new Uri($"avares://FactoryPlanner.GraphitePreview/Assets/Nodes/{artwork}.png"));
            bitmap = new Bitmap(stream);
            Artwork.Add(artwork, bitmap);
        }
        return new Image { Source = bitmap, Width = size, Height = size, Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    }

    private static void Place(Canvas canvas, Control control, Rect bounds) {
        control.Width = bounds.Width;
        control.Height = bounds.Height;
        Canvas.SetLeft(control, bounds.X);
        Canvas.SetTop(control, bounds.Y);
        canvas.Children.Add(control);
    }
}
