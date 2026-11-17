using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using FactoryPlanner.IconPacks;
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

    public static readonly StyledProperty<string?> EntityIdProperty =
        AvaloniaProperty.Register<RecipeItemIcon, string?>(nameof(EntityId));
    public static readonly StyledProperty<IconEntityKind> EntityKindProperty =
        AvaloniaProperty.Register<RecipeItemIcon, IconEntityKind>(nameof(EntityKind));

    public string? EntityId {
        get => GetValue(EntityIdProperty);
        set => SetValue(EntityIdProperty, value);
    }

    public IconEntityKind EntityKind {
        get => GetValue(EntityKindProperty);
        set => SetValue(EntityKindProperty, value);
    }

    private void Refresh() => EditorIcon.Apply(this, EditorIconLibrary.ForEntity(EntityKind, EntityId, IconId));

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) {
        base.OnAttachedToVisualTree(e);
        EditorIconLibrary.CurrentChanged += Refresh;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) {
        EditorIconLibrary.CurrentChanged -= Refresh;
        base.OnDetachedFromVisualTree(e);
    }

    public RecipeItemIcon() {
        EditorIcon.Apply(this, null);
        this.Bind(ForegroundProperty, this.GetResourceObservable("NodeIconForegroundBrush"), BindingPriority.Style);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == IconIdProperty || change.Property == EntityIdProperty || change.Property == EntityKindProperty) Refresh();
    }
}
