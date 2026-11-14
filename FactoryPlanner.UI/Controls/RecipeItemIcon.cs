using Avalonia;
using Avalonia.Controls;
using System;

namespace FactoryPlanner.UI.Controls;

public sealed class RecipeItemIcon : PathIcon {
    protected override Type StyleKeyOverride => typeof(PathIcon);

    public static readonly StyledProperty<string?> IconIdProperty =
        AvaloniaProperty.Register<RecipeItemIcon, string?>(nameof(IconId));

    public string? IconId {
        get => GetValue(IconIdProperty);
        set => SetValue(IconIdProperty, value);
    }

    public RecipeItemIcon() {
        EditorIcon.Apply(this, null);
        this.Bind(ForegroundProperty, this.GetResourceObservable("NodeIconForegroundBrush"), Avalonia.Data.BindingPriority.Style);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == IconIdProperty) EditorIcon.Apply(this, IconId);
    }
}
