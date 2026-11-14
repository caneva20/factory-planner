using Avalonia;
using Avalonia.Controls;
using FactoryPlanner.UI.Services;
using System.Collections.Generic;

namespace FactoryPlanner.UI.Controls;

public partial class FactList : UserControl {
    public static readonly StyledProperty<IReadOnlyList<ConfirmationFact>> ItemsProperty =
        AvaloniaProperty.Register<FactList, IReadOnlyList<ConfirmationFact>>(nameof(Items), []);

    public static readonly StyledProperty<GridLength> LabelWidthProperty =
        AvaloniaProperty.Register<FactList, GridLength>(nameof(LabelWidth), new GridLength(88));

    public FactList() {
        InitializeComponent();
    }

    public IReadOnlyList<ConfirmationFact> Items {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public GridLength LabelWidth {
        get => GetValue(LabelWidthProperty);
        set => SetValue(LabelWidthProperty, value);
    }
}
