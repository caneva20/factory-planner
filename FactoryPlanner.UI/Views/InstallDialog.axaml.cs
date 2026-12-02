using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Installation;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.UI.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Views;

/// <summary>
/// Reviews an install plan, runs it once approved and reports the result without opening another window.
/// Closes with the stop when the run changed nothing because it differed from the review.
/// </summary>
public partial class InstallDialog : DialogWindow {
    private enum Phase {
        Review,
        Running,
        Finished
    }

    private readonly InstallPlan _plan = null!;
    private readonly Func<Task> _run = null!;
    private Phase _phase;

    public InstallDialog() {
        InitializeComponent();
    }

    public InstallDialog(InstallPlan plan, InstallStoppedException? stopped, Func<Task> run) : this() {
        _plan = plan;
        _run = run;
        Title = $"{Verb} {plan.GameName} Extractor";
        ShowReview(stopped);
    }

    private string Verb => _plan.Action.ToString();

    private string Progressive => _plan.Action switch {
        InstallAction.Install => "Installing",
        InstallAction.Update => "Updating",
        InstallAction.Reinstall => "Reinstalling",
        _ => "Removing"
    };

    private string Noun => _plan.Action switch {
        InstallAction.Install => "Installation",
        InstallAction.Update => "Update",
        InstallAction.Reinstall => "Reinstallation",
        _ => "Removal"
    };

    private string NextStep => _plan.Action switch {
        InstallAction.Install => "Start the game once to export its data.",
        InstallAction.Update or InstallAction.Reinstall => "Start the game once to export again.",
        _ => ""
    };

    private void ShowReview(InstallStoppedException? stopped) {
        _phase = Phase.Review;
        MessageText.Text = $"{Verb} the {_plan.GameName} extractor?";
        var facts = new List<ConfirmationFact>();
        if (_plan.SourceName is { } source) facts.Add(new ConfirmationFact("Source", source));
        facts.Add(new ConfirmationFact("Game folder", _plan.GameFolder));
        facts.AddRange(_plan.Rows.Select(row => new ConfirmationFact(row.Action, row.What)));
        Show(facts, caution: stopped is null ? "" : $"{stopped.Message} Nothing was changed.");
        CancelButton.IsVisible = true;
        ConfirmButton.Content = stopped?.Reason == StopReason.InUse ? "Try Again" : _plan.ReplaceFiles.Count > 0 ? "Replace" : Verb;
    }

    private void ShowRunning() {
        _phase = Phase.Running;
        MessageText.Text = $"{Progressive} the {_plan.GameName} extractor…";
        Show([]);
        Actions.IsVisible = false;
    }

    private void ShowFinished(string heading, IReadOnlyList<ConfirmationFact> facts, string note) {
        _phase = Phase.Finished;
        MessageText.Text = heading;
        Show(facts, note);
        CancelButton.IsVisible = false;
        ConfirmButton.Content = "Ok";
    }

    private void Show(IReadOnlyList<ConfirmationFact> facts, string note = "", string caution = "") {
        Facts.Items = facts;
        Facts.IsVisible = facts.Count > 0;
        NoteText.Text = note;
        NoteText.IsVisible = note.Length > 0;
        CautionNoteText.Text = caution;
        CautionNoteText.IsVisible = caution.Length > 0;
        Actions.IsVisible = true;
    }

    private async void OnConfirmClick(object? sender, RoutedEventArgs e) {
        if (_phase != Phase.Review) {
            Close(null);
            return;
        }

        ShowRunning();
        try {
            await _run();
            ShowFinished($"{Noun} finished", [], NextStep);
        } catch (InstallStoppedException stop) when (stop.Reason != StopReason.Blocked) {
            _phase = Phase.Finished;
            Close(stop);
        } catch (Exception exception) when (exception is InstallStoppedException || WorkspaceOperationErrors.IsExpected(exception)) {
            ShowFinished($"{Noun} failed", [new ConfirmationFact("Reason", exception.Message)], "");
            ConfirmButton.Content = "Close";
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    // The run cannot be abandoned half way, so the window stays until it ends.
    protected override void OnClosing(WindowClosingEventArgs e) {
        e.Cancel = _phase == Phase.Running;
        base.OnClosing(e);
    }
}
