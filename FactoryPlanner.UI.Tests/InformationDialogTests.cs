using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class InformationDialogTests {
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErrorShowsKindIconHeadingAndReason(bool light) {
        var dialog = new InformationDialog(
            "Unable to Export Plan",
            "'Main' could not be exported.",
            InformationKind.Error,
            ConfirmationDetail.Reason("The destination is read-only.")
        ) {
            RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark
        };
        var owner = new Window();
        owner.Show();
        try {
            _ = dialog.ShowDialog(owner);

            Assert.Equal(AppIconName.Error, dialog.FindControl<AppIcon>("KindIcon")!.Icon);
            Assert.Contains("kind-error", dialog.FindControl<AppIcon>("KindIcon")!.Classes);
            Assert.Equal("'Main' could not be exported.", dialog.FindControl<AppText>("MessageText")!.Text);
            var facts = dialog.FindControl<FactList>("Facts")!;
            Assert.True(facts.IsVisible);
            Assert.Equal("Reason", Assert.Single(facts.Items).Label);
        } finally {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public void PlainMessageHidesFactsAndNotes() {
        var dialog = new InformationDialog("Title", "Message");

        Assert.Equal(AppIconName.Information, dialog.FindControl<AppIcon>("KindIcon")!.Icon);
        Assert.False(dialog.FindControl<FactList>("Facts")!.IsVisible);
        Assert.False(dialog.FindControl<AppText>("NoteText")!.IsVisible);
        Assert.False(dialog.FindControl<AppText>("CautionNoteText")!.IsVisible);
    }

    [Theory]
    [InlineData("Unable to Save Plan", "Could not save plan.")]
    [InlineData("Plan Exported", "Plan Exported")]
    public void HeadingFollowsTheFailureTitle(string title, string expected) {
        Assert.Equal(expected, WorkspaceOperationErrors.HeadingFor(title));
    }
}
