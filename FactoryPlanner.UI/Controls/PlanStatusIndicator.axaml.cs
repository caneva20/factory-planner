using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using FactoryPlanner.Sessions;
using System;

namespace FactoryPlanner.UI.Controls;

public partial class PlanStatusIndicator : UserControl {
    public static readonly StyledProperty<PlanSessionState?> StateProperty =
        AvaloniaProperty.Register<PlanStatusIndicator, PlanSessionState?>(nameof(State));

    public static readonly StyledProperty<bool> IsMismatchProperty =
        AvaloniaProperty.Register<PlanStatusIndicator, bool>(nameof(IsMismatch));

    public PlanStatusIndicator() {
        InitializeComponent();
        UpdateStatePresentation();
    }

    public PlanSessionState? State {
        get => GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public bool IsMismatch {
        get => GetValue(IsMismatchProperty);
        set => SetValue(IsMismatchProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);

        if (change.Property == StateProperty) {
            UpdateStatePresentation();
        }
    }

    private void UpdateStatePresentation() {
        PseudoClasses.Set(":saved", State == PlanSessionState.Saved);
        PseudoClasses.Set(":dirty", State == PlanSessionState.Dirty);
        PseudoClasses.Set(":draft", State == PlanSessionState.Draft);

        StateDot.IsVisible = State.HasValue;
        var label = State switch {
            PlanSessionState.Saved => "Saved",
            PlanSessionState.Dirty => "Dirty",
            PlanSessionState.Draft => "Draft",
            null => string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(State), State, null)
        };

        AutomationProperties.SetName(StateDot, label);
        ToolTip.SetTip(StateDot, label);
    }
}
