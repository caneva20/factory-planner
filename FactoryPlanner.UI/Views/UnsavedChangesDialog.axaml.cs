using Avalonia.Interactivity;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Views;

public sealed record UnsavedPlanItem(string Name, bool IsDraft);

public partial class UnsavedChangesDialog : DialogWindow {
    private const int MaxListedPlans = 4;

    public UnsavedChangesDialog() {
        InitializeComponent();
    }

    public UnsavedChangesDialog(
        string prompt,
        IReadOnlyList<UnsavedPlanItem> plans,
        string saveText,
        string discardText,
        string note = ""
    ) : this() {
        PromptText.Text = prompt;
        NoteText.Text = note;
        NoteText.IsVisible = note.Length > 0;
        SaveButton.Content = saveText;
        DiscardButton.Content = discardText;
        ShowPlans(plans);
    }

    public static UnsavedChangesDialog ForWorkspace(WorkspaceSession workspace, string action) {
        var plans = workspace.UnsavedPlans
            .Select(plan => new UnsavedPlanItem(plan.Plan.Name, plan.IsDraft))
            .ToList();
        var suffix = plans.Count > 1 ? " All" : "";

        return new UnsavedChangesDialog($"Save changes before {action}?", plans, $"Save{suffix}", $"Discard{suffix}");
    }

    private void ShowPlans(IReadOnlyList<UnsavedPlanItem> plans) {
        var hidden = plans.Count > MaxListedPlans ? plans.Count - (MaxListedPlans - 1) : 0;

        PlanList.ItemsSource = plans.Take(plans.Count - hidden).ToList();
        MoreRow.IsVisible = hidden > 0;
        MoreText.Text = $"and {hidden} more";
        PlanListFrame.IsVisible = plans.Count > 0;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Save);
    }

    private void OnDiscardClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Discard);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) {
        Close(UnsavedChangesChoice.Cancel);
    }
}
