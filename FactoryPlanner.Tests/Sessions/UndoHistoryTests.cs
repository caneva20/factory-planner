using FactoryPlanner.Sessions;

namespace FactoryPlanner.Tests.Sessions;

public sealed class UndoHistoryTests {
    [Fact]
    public void ExecuteAppliesUndoRevertsAndRedoReapplies() {
        var history = new UndoHistory();
        var log = new List<string>();

        history.Execute(new LogCommand("a", log));
        history.Execute(new LogCommand("b", log));

        Assert.Equal("b", Assert.IsType<LogCommand>(history.Undo()).Name);
        Assert.Equal("b", Assert.IsType<LogCommand>(history.Redo()).Name);
        Assert.Equal(["+a", "+b", "-b", "+b"], log);
    }

    [Fact]
    public void UndoAndRedoReturnNullWhenThereIsNothingToReplay() {
        var history = new UndoHistory();

        Assert.Null(history.Undo());
        Assert.Null(history.Redo());
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void RecordingClearsRedo() {
        var history = new UndoHistory();
        var log = new List<string>();
        history.Execute(new LogCommand("a", log));
        history.Undo();
        Assert.True(history.CanRedo);

        history.Execute(new LogCommand("b", log));

        Assert.False(history.CanRedo);
    }

    [Fact]
    public void RecordDoesNotExecuteTheCommand() {
        var history = new UndoHistory();
        var log = new List<string>();

        history.Record(new LogCommand("a", log));

        Assert.Empty(log);
        Assert.True(history.CanUndo);
    }

    [Fact]
    public void CommandsRecordedWhileReplayingAreIgnored() {
        var history = new UndoHistory();
        var log = new List<string>();
        history.Execute(new LogCommand("a", log) { OnUndo = () => history.Record(new LogCommand("x", log)) });

        history.Undo();

        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);
    }

    [Fact]
    public void BatchUndoesAndRedoesAsOneStep() {
        var history = new UndoHistory();
        var log = new List<string>();

        using (history.BeginBatch()) {
            history.Execute(new LogCommand("a", log));
            history.Execute(new LogCommand("b", log));
            Assert.False(history.CanUndo);
        }

        history.Undo();
        Assert.False(history.CanUndo);
        history.Redo();

        Assert.Equal(["+a", "+b", "-b", "-a", "+a", "+b"], log);
    }

    [Fact]
    public void NestedBatchesCommitOnceWhenTheOutermostEnds() {
        var history = new UndoHistory();
        var log = new List<string>();

        using (history.BeginBatch()) {
            using (history.BeginBatch()) {
                history.Execute(new LogCommand("a", log));
            }

            history.Execute(new LogCommand("b", log));
        }

        history.Undo();

        Assert.False(history.CanUndo);
        Assert.Equal(["+a", "+b", "-b", "-a"], log);
    }

    [Fact]
    public void EmptyBatchRecordsNothingAndUndoIsRejectedWhileOpen() {
        var history = new UndoHistory();

        using (history.BeginBatch()) {
            Assert.Throws<InvalidOperationException>(() => history.Undo());
        }

        Assert.False(history.CanUndo);
    }

    [Fact]
    public void CompositeIsContentWhenAnyCommandIsContent() {
        var log = new List<string>();
        var layout = new LogCommand("a", log) { Change = PlanChangeKind.Layout };
        var content = new LogCommand("b", log) { Change = PlanChangeKind.Content };

        Assert.Equal(PlanChangeKind.Layout, new CompositeCommand([layout]).Change);
        Assert.Equal(PlanChangeKind.Content, new CompositeCommand([layout, content]).Change);
        Assert.Throws<ArgumentException>(() => new CompositeCommand([]));
    }

    [Fact]
    public void CapacityDropsTheOldestCommands() {
        var history = new UndoHistory(2);
        var log = new List<string>();

        history.Execute(new LogCommand("a", log));
        history.Execute(new LogCommand("b", log));
        history.Execute(new LogCommand("c", log));
        history.Undo();
        history.Undo();

        Assert.False(history.CanUndo);
        Assert.Equal(["+a", "+b", "+c", "-c", "-b"], log);
        Assert.Throws<ArgumentOutOfRangeException>(() => new UndoHistory(0));
    }

    [Fact]
    public void SavedPointFollowsUndoAndRedo() {
        var history = new UndoHistory();
        var log = new List<string>();
        Assert.True(history.IsAtSavedPoint);

        history.Execute(new LogCommand("a", log));
        Assert.False(history.IsAtSavedPoint);
        history.MarkSaved();
        Assert.True(history.IsAtSavedPoint);

        history.Undo();
        Assert.False(history.IsAtSavedPoint);
        history.Redo();
        Assert.True(history.IsAtSavedPoint);
    }

    [Fact]
    public void SavedPointIsLostWhenANewCommandDiscardsIt() {
        var history = new UndoHistory();
        var log = new List<string>();
        history.Execute(new LogCommand("a", log));
        history.MarkSaved();
        history.Undo();

        history.Execute(new LogCommand("b", log));
        history.Undo();

        Assert.False(history.IsAtSavedPoint);
        history.Redo();
        Assert.False(history.IsAtSavedPoint);
    }

    [Fact]
    public void SavedPointSurvivesTrimmingWhileReachable() {
        var history = new UndoHistory(2);
        var log = new List<string>();
        history.Execute(new LogCommand("a", log));
        history.Execute(new LogCommand("b", log));
        history.MarkSaved();
        history.Execute(new LogCommand("c", log));

        history.Undo();

        Assert.True(history.IsAtSavedPoint);
    }

    [Fact]
    public void ClearEmptiesBothStacksAndResetsTheSavedPoint() {
        var history = new UndoHistory();
        var log = new List<string>();
        history.Execute(new LogCommand("a", log));
        history.Execute(new LogCommand("b", log));
        history.Undo();

        history.Clear();

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.True(history.IsAtSavedPoint);
    }

    [Fact]
    public void ChangedFiresOnRecordUndoRedoAndClear() {
        var history = new UndoHistory();
        var count = 0;
        history.Changed += () => count++;

        history.Execute(new LogCommand("a", []));
        history.Undo();
        history.Redo();
        history.Clear();

        Assert.Equal(4, count);
    }

    private sealed class LogCommand(string name, List<string> log) : IUndoableCommand {
        public string Name { get; } = name;
        public PlanChangeKind Change { get; init; } = PlanChangeKind.Content;
        public Action? OnUndo { get; init; }

        public void Execute() => log.Add($"+{Name}");

        public void Undo() {
            log.Add($"-{Name}");
            OnUndo?.Invoke();
        }
    }
}
