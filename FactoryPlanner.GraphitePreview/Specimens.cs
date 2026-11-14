using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using FactoryPlanner.UI.Controls;

namespace FactoryPlanner.GraphitePreview;

internal static class Specimens {
    public static IBrush Brush(string color) => Avalonia.Media.Brush.Parse(color);

    public static AppText Text(string text, string style = "", double? size = null) {
        var block = new AppText {
            Text = text, TextWrapping = TextWrapping.Wrap,
            Role = style switch {
                "title" => AppTextRole.Title,
                "heading" => AppTextRole.Heading,
                "muted" => AppTextRole.Caption,
                _ => AppTextRole.Body
            },
            Tone = style == "muted" ? AppTextTone.Muted : AppTextTone.Default
        };
        if (size.HasValue) block.FontSize = size.Value;
        return block;
    }

    public static AppButton Button(string text, string style = "", Action? click = null) {
        var options = style.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var button = new AppButton {
            Content = text, VerticalAlignment = VerticalAlignment.Center,
            Variant = options.Contains("primary") ? AppButtonVariant.Primary
                : options.Contains("secondary") ? AppButtonVariant.Secondary
                : options.Contains("danger") ? AppButtonVariant.Danger : AppButtonVariant.Neutral,
            Size = options.Contains("compact") ? AppButtonSize.Compact
                : options.Contains("large") ? AppButtonSize.Large : AppButtonSize.Standard
        };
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
        var header = Surface("Header", "Rule");
        header.Padding = new Thickness(16, 10);
        header.BorderThickness = new Thickness(0, 0, 0, 1);
        header.Child = Text(title, "heading");
        var panel = Surface("Housing", "Steel");
        panel.BorderThickness = new Thickness(1);
        panel.CornerRadius = new CornerRadius(3);
        panel.Child = Stack(header, content);
        return panel;
    }

    public static Border Surface(string background, string border = "Steel") {
        var surface = new Border();
        surface.Bind(Border.BackgroundProperty, new DynamicResourceExtension("Graphite" + background + "Brush"));
        surface.Bind(Border.BorderBrushProperty, new DynamicResourceExtension("Graphite" + border + "Brush"));
        return surface;
    }

    public static FormField Field(string label, Control input, string hint = "") =>
        new() { Label = label, FieldContent = input, ValidationMessage = hint };

    public static ComboBox Choice(params string[] choices) => new() {
        ItemsSource = choices, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch
    };

    public static InlineNotice Notice(string title, string detail, NoticeSeverity severity) =>
        new() { Title = title, Message = detail, Severity = severity };
}
