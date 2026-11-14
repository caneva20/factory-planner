using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class UnsavedChangesDialogTests {
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListsAffectedPlansAndSummarizesOverflow(bool light) {
        var plans = Enumerable.Range(1, 6)
            .Select(index => new UnsavedPlanItem($"Plan {index}", index % 2 == 0))
            .ToList();
        var dialog = new UnsavedChangesDialog("Save changes before quitting?", plans, "Save All", "Discard All") {
            RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark
        };
        var owner = new Window();
        owner.Show();
        try {
            _ = dialog.ShowDialog<UnsavedChangesChoice?>(owner);

            Assert.Equal("Save changes before quitting?", dialog.FindControl<AppText>("PromptText")!.Text);
            Assert.Equal(3, Assert.IsAssignableFrom<IReadOnlyList<UnsavedPlanItem>>(
                dialog.FindControl<ItemsControl>("PlanList")!.ItemsSource).Count);
            Assert.True(dialog.FindControl<Border>("MoreRow")!.IsVisible);
            Assert.Equal("and 3 more", dialog.FindControl<AppText>("MoreText")!.Text);
            Assert.False(dialog.FindControl<AppText>("NoteText")!.IsVisible);
            Assert.Equal("Save All", dialog.FindControl<AppButton>("SaveButton")!.Content);
            Assert.Equal("Discard All", dialog.FindControl<AppButton>("DiscardButton")!.Content);
        } finally {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task SinglePlanShowsNoteWithoutListAndReturnsChoice() {
        var dialog = new UnsavedChangesDialog(
            "Save 'Main' before moving it to Trash?",
            [],
            "Save Draft",
            "Discard Draft",
            "Discard removes this unsaved draft instead of adding it to Trash."
        );
        var owner = new Window();
        owner.Show();
        try {
            var pending = dialog.ShowDialog<UnsavedChangesChoice?>(owner);

            Assert.False(dialog.FindControl<Border>("PlanListFrame")!.IsVisible);
            Assert.True(dialog.FindControl<AppText>("NoteText")!.IsVisible);
            Assert.True(dialog.FindControl<AppButton>("CancelButton")!.IsVisible);
            dialog.FindControl<AppButton>("DiscardButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(UnsavedChangesChoice.Discard, await pending);
        } finally {
            owner.Close();
        }
    }
}
