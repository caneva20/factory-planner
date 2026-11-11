namespace FactoryPlanner.Sessions;

/// <summary>Several commands that undo and redo as one step.</summary>
public sealed class CompositeCommand : IUndoableCommand {
    private readonly IReadOnlyList<IUndoableCommand> _commands;

    public PlanChangeKind Change { get; }

    public CompositeCommand(IReadOnlyList<IUndoableCommand> commands) {
        if (commands.Count == 0) {
            throw new ArgumentException("A composite command needs at least one command.", nameof(commands));
        }

        _commands = commands;
        Change = commands.Any(command => command.Change == PlanChangeKind.Content)
            ? PlanChangeKind.Content
            : PlanChangeKind.Layout;
    }

    public void Execute() {
        foreach (var command in _commands) {
            command.Execute();
        }
    }

    public void Undo() {
        for (var i = _commands.Count - 1; i >= 0; i--) {
            _commands[i].Undo();
        }
    }
}
