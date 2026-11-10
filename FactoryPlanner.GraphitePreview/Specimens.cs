using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace FactoryPlanner.GraphitePreview;

internal static class Specimens {
    public static IBrush Brush(string color) => Avalonia.Media.Brush.Parse(color);

    public static TextBlock Text(string text, string style = "", double? size = null) {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (style.Length > 0) block.Classes.Add(style);
        if (size.HasValue) block.FontSize = size.Value;
        return block;
    }

    public static Button Button(string text, string style = "", Action? click = null) {
        var button = new Button { Content = text, VerticalAlignment = VerticalAlignment.Center };
        foreach (var item in style.Split(' ', StringSplitOptions.RemoveEmptyEntries)) button.Classes.Add(item);
        if (click is not null) button.Click += (_, _) => click();
        return button;
    }

    public static StackPanel Stack(params Control[] children) {
        var stack = new StackPanel { Spacing = 12 };
        foreach (var child in children) stack.Children.Add(child);
        return stack;
    }

    public static WrapPanel Row(params Control[] children) {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var child in children) {
            child.Margin = new Thickness(0, 0, 8, 8);
            row.Children.Add(child);
        }
        return row;
    }

    public static Border Panel(string title, Control body, string description = "") {
        var content = Stack();
        if (description.Length > 0) content.Children.Add(Text(description, "muted"));
        content.Children.Add(body);
        content.Margin = new Thickness(20);
        return new Border {
            Background = Brush("#30383E"), BorderBrush = Brush("#67737B"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Child = Stack(new Border {
                Background = Brush("#39434B"), Padding = new Thickness(16, 10),
                BorderBrush = Brush("#47545E"), BorderThickness = new Thickness(0, 0, 0, 1),
                Child = Text(title, "heading")
            }, content)
        };
    }

    public static Control Field(string label, Control input, string hint = "") {
        var stack = Stack(Text(label, size: 12), input);
        if (hint.Length > 0) stack.Children.Add(Text(hint, "muted"));
        return stack;
    }

    public static ComboBox Choice(params string[] choices) => new() {
        ItemsSource = choices, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch
    };

    public static Border Notice(string title, string detail, string color) => new() {
        Background = Brush("#20282E"), BorderBrush = Brush(color),
        BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(14, 12),
        Child = Stack(new TextBlock { Text = title, Foreground = Brush(color), FontWeight = FontWeight.SemiBold },
            Text(detail, "muted"))
    };
}
