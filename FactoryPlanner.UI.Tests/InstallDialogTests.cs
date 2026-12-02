using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.Definitions;
using FactoryPlanner.Installation;
using FactoryPlanner.Sources;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests;

public sealed class InstallDialogTests {
    private static CatalogExtractor Catalog() => new(
        new IndexExtractorDocument {
            GameId = "game", Name = "Game", SourceId = "game-x", Version = "1.0.0",
            Download = "https://example.org/a.zip", Guide = "https://example.org/g"
        },
        new SourceRegistration { Location = "https://example.org/index.json" },
        true);

    private static InstallRecipe Recipe() => new() {
        Requires = 1, SteamAppId = 1, ArchiveUrl = "https://example.org/a.zip",
        ArchiveSha256 = new string('a', 64), ExtractTo = "Mods"
    };

    private static InstallPlan InstallPlanWithReplacements() =>
        InstallPlan.ForInstall(Catalog(), Recipe(), Path.GetTempPath(), null, ["Mods/a.dll"]);

    private static InstallPlan Plan(InstallAction action = InstallAction.Install) {
        var folder = Path.GetTempPath();
        return action == InstallAction.Remove
            ? InstallPlan.ForRemove(Catalog().Extractor, new InstallRecord { GameId = "game", GameFolder = folder, Files = ["Mods/a.dll"] })
            : InstallPlan.ForInstall(Catalog(), Recipe(), folder, null);
    }

    private static (InstallDialog Dialog, Task<InstallStoppedException?> Result) Open(
        InstallPlan plan,
        Func<Task> run,
        InstallStoppedException? stopped = null
    ) {
        var owner = new Window();
        owner.Show();
        var dialog = new InstallDialog(plan, stopped, run);
        var result = dialog.ShowDialog<InstallStoppedException?>(owner);
        Dispatcher.UIThread.RunJobs();
        return (dialog, result);
    }

    private static AppButton Button(InstallDialog dialog, string label) =>
        dialog.GetVisualDescendants().OfType<AppButton>().Single(button => Equals(button.Content, label));

    private static void Click(AppButton button) {
        button.RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static IReadOnlyList<string?> Texts(InstallDialog dialog) =>
        dialog.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToArray();

    [AvaloniaFact]
    public void ReviewListsTheActionsAndWaitsForApproval() {
        var ran = false;
        var (dialog, _) = Open(Plan(), () => {
            ran = true;
            return Task.CompletedTask;
        });

        Assert.Contains("Install the Game extractor?", Texts(dialog));
        Assert.True(Button(dialog, "Cancel").IsEffectivelyVisible);
        Assert.True(Button(dialog, "Install").IsEffectivelyVisible);
        Assert.False(ran);
    }

    [AvaloniaFact]
    public async Task ApprovingRunsThePlanAndTheSameWindowReportsItFinished() {
        var release = new TaskCompletionSource();
        var (dialog, result) = Open(Plan(), () => release.Task);

        Click(Button(dialog, "Install"));

        Assert.Contains("Installing the Game extractor…", Texts(dialog));
        Assert.All(dialog.GetVisualDescendants().OfType<AppButton>(), button => Assert.False(button.IsEffectivelyVisible));

        release.SetResult();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Installation finished", Texts(dialog));
        Assert.Contains("Start the game once to export its data.", Texts(dialog));
        Assert.False(Button(dialog, "Cancel").IsEffectivelyVisible);
        Click(Button(dialog, "Ok"));
        Assert.Null(await result);
    }

    [AvaloniaFact]
    public async Task RemovalFinishesWithoutANextStep() {
        var (dialog, result) = Open(Plan(InstallAction.Remove), () => Task.CompletedTask);

        Click(Button(dialog, "Remove"));
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Removal finished", Texts(dialog));
        Assert.DoesNotContain("Start the game once to export its data.", Texts(dialog));
        Click(Button(dialog, "Ok"));
        Assert.Null(await result);
    }

    [AvaloniaFact]
    public async Task AFailureIsShownInTheSameWindow() {
        var (dialog, result) = Open(Plan(), () => throw new InstallStoppedException(StopReason.Blocked, "The download does not match the published file."));

        Click(Button(dialog, "Install"));
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Installation failed", Texts(dialog));
        Assert.Contains("The download does not match the published file.", Texts(dialog));
        Click(Button(dialog, "Close"));
        Assert.Null(await result);
    }

    [AvaloniaFact]
    public async Task ARunThatDiffersFromTheReviewClosesWithTheStop() {
        var stop = new InstallStoppedException(StopReason.Changed, "The game folder changed.");
        var (dialog, result) = Open(Plan(), () => throw stop);

        Click(Button(dialog, "Install"));

        Assert.Same(stop, await result);
    }

    [AvaloniaFact]
    public void AStoppedRunIsExplainedOnTheNextReviewAndOffersTryAgain() {
        var stop = new InstallStoppedException(StopReason.InUse, "Game.dll is in use.");
        var (dialog, _) = Open(Plan(), () => Task.CompletedTask, stop);

        Assert.Contains("Game.dll is in use. Nothing was changed.", Texts(dialog));
        Assert.True(Button(dialog, "Try Again").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AReviewOfReplacementsOffersReplace() {
        var plan = InstallPlanWithReplacements();
        var stop = new InstallStoppedException(StopReason.Conflict, "Files the app did not install are in the way.", ["Mods/a.dll"]);
        var (dialog, _) = Open(plan, () => Task.CompletedTask, stop);

        Assert.Contains("Files the app did not install are in the way. Nothing was changed.", Texts(dialog));
        Assert.Contains("1 files that are already there", Texts(dialog));
        Assert.True(Button(dialog, "Replace").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task ReinstallUsesItsOwnWords() {
        var existing = new InstallRecord { GameId = "game", Version = "1.0.0", GameFolder = Path.GetTempPath(), Files = ["Mods/a.dll"] };
        var plan = InstallPlan.ForInstall(Catalog(), Recipe(), Path.GetTempPath(), existing, reinstall: true);
        var (dialog, result) = Open(plan, () => Task.CompletedTask);

        Assert.Contains("Reinstall the Game extractor?", Texts(dialog));
        Click(Button(dialog, "Reinstall"));
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Reinstallation finished", Texts(dialog));
        Click(Button(dialog, "Ok"));
        Assert.Null(await result);
    }

    [AvaloniaFact]
    public async Task CancelClosesWithoutRunning() {
        var ran = false;
        var (dialog, result) = Open(Plan(), () => {
            ran = true;
            return Task.CompletedTask;
        });

        Click(Button(dialog, "Cancel"));

        Assert.Null(await result);
        Assert.False(ran);
    }
}
