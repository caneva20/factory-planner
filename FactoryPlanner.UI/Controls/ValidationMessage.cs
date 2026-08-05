using Avalonia;

namespace FactoryPlanner.UI.Controls;

public sealed class ValidationMessage : AppText {
    public ValidationMessage() {
        Tone = AppTextTone.Error;
        TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        IsVisible = false;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty) {
            IsVisible = !string.IsNullOrEmpty(Text);
        }
    }
}
