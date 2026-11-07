using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using FactoryPlanner.Sessions;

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
        SetMarker(DirtyDot, State == PlanSessionState.Dirty, "Unsaved changes");
        SetMarker(DraftRing, State == PlanSessionState.Draft, "Not saved yet");
    }

    private static void SetMarker(Control marker, bool isVisible, string label) {
        marker.IsVisible = isVisible;
        AutomationProperties.SetName(marker, label);
        ToolTip.SetTip(marker, label);
    }
}
