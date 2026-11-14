using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Styling;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class ConfirmationDialogTests {
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShowsFactsAndCautionNote(bool light) {
        var dialog = new ConfirmationDialog(
            "Update Game Definition",
            "Update to revision 14?",
            "Update",
            detail: new ConfirmationDetail {
                Facts = [
                    new ConfirmationFact("Revision", "12 → 14"),
                    new ConfirmationFact("Recipes", "8 added", "2 removed"),
                    new ConfirmationFact("Items", "No changes", IsMuted: true)
                ],
                Note = "Check your plans.",
                IsCaution = true
            }
        ) {
            RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark
        };
        var owner = new Window();
        owner.Show();
        try {
            _ = dialog.ShowDialog<bool>(owner);

            Assert.Equal("Update to revision 14?", dialog.FindControl<AppText>("MessageText")!.Text);
            Assert.True(dialog.FindControl<Border>("FactsFrame")!.IsVisible);
            Assert.Equal(3, Assert.IsAssignableFrom<IReadOnlyList<ConfirmationFact>>(
                dialog.FindControl<ItemsControl>("FactList")!.ItemsSource).Count);
            Assert.False(dialog.FindControl<AppText>("NoteText")!.IsVisible);
            Assert.True(dialog.FindControl<AppText>("CautionNoteText")!.IsVisible);
            Assert.Equal("Check your plans.", dialog.FindControl<AppText>("CautionNoteText")!.Text);
        } finally {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task PlainMessageHidesDetailAndReturnsChoice() {
        var dialog = new ConfirmationDialog("Save Plan Before Export?", "Save 'Main' before exporting it?", "Save and Export");
        var owner = new Window();
        owner.Show();
        try {
            var pending = dialog.ShowDialog<bool>(owner);

            Assert.False(dialog.FindControl<Border>("FactsFrame")!.IsVisible);
            Assert.False(dialog.FindControl<AppText>("NoteText")!.IsVisible);
            Assert.False(dialog.FindControl<AppText>("CautionNoteText")!.IsVisible);
            dialog.FindControl<AppButton>("ConfirmButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(await pending);
        } finally {
            owner.Close();
        }
    }

    [Theory]
    [InlineData("8 added", "2 removed", " · 2 removed")]
    [InlineData("", "2 removed", "2 removed")]
    [InlineData("8 added", "", "")]
    public void CautionTextJoinsOnlyWhenBothPartsExist(string value, string caution, string expected) {
        Assert.Equal(expected, new ConfirmationFact("Recipes", value, caution).CautionText);
    }
}
