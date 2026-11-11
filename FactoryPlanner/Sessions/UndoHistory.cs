namespace FactoryPlanner.Sessions;

/// <summary>Undo and redo stacks for one plan. Commands are recorded after their effect is applied;
/// <see cref="Execute"/> applies and records in one call. Positions count every command ever kept, so
/// the saved marker survives the depth cap trimming the oldest entries.</summary>
public sealed class UndoHistory {
    public const int DefaultCapacity = 200;

    private readonly List<IUndoableCommand> _undo = [];
    private readonly Stack<IUndoableCommand> _redo = new();
    private readonly int _capacity;
    private List<IUndoableCommand>? _batch;
    private int _batchDepth;
    private int _trimmed;
    private int? _savedPosition = 0;
    private bool _isReplaying;

    public event Action? Changed;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    /// <summary>True while an undo or redo is applying a command.</summary>
    public bool IsReplaying => _isReplaying;
    public bool IsAtSavedPoint => _savedPosition == Position;

    private int Position => _trimmed + _undo.Count;

    public UndoHistory(int capacity = DefaultCapacity) {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>Applies the command, then records it.</summary>
    public void Execute(IUndoableCommand command) {
        command.Execute();
        Record(command);
    }

    /// <summary>Records a command whose effect is already applied, such as a finished drag. Ignored
    /// while an undo or redo replays, so side effects of replaying cannot grow the history.</summary>
    public void Record(IUndoableCommand command) {
        if (_isReplaying) {
            return;
        }

        if (_batch != null) {
            _batch.Add(command);

            return;
        }

        if (_savedPosition > Position) {
            _savedPosition = null;
        }

        _redo.Clear();
        _undo.Add(command);

        if (_undo.Count > _capacity) {
            _undo.RemoveAt(0);
            _trimmed++;
        }

        Changed?.Invoke();
    }

    /// <summary>Groups commands recorded until the scope is disposed into one undo step.</summary>
    public IDisposable BeginBatch() {
        if (_isReplaying) {
            return new BatchScope(null);
        }

        _batch ??= [];
        _batchDepth++;

        return new BatchScope(this);
    }

    public IUndoableCommand? Undo() {
        RequireNoOpenBatch();

        if (_undo.Count == 0) {
            return null;
        }

        var command = _undo[^1];
        Replay(command.Undo);
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Push(command);
        Changed?.Invoke();

        return command;
    }

    public IUndoableCommand? Redo() {
        RequireNoOpenBatch();

        if (_redo.Count == 0) {
            return null;
        }

        var command = _redo.Peek();
        Replay(command.Execute);
        _redo.Pop();
        _undo.Add(command);
        Changed?.Invoke();

        return command;
    }

    /// <summary>Marks the current position as the saved state.</summary>
    public void MarkSaved() => _savedPosition = Position;

    /// <summary>Drops all history; the now-empty position becomes the saved state.</summary>
    public void Clear() {
        _undo.Clear();
        _redo.Clear();
        _batch = null;
        _batchDepth = 0;
        _trimmed = 0;
        _savedPosition = 0;
        Changed?.Invoke();
    }

    private void Replay(Action action) {
        _isReplaying = true;

        try {
            action();
        } finally {
            _isReplaying = false;
        }
    }

    private void RequireNoOpenBatch() {
        if (_batch != null) {
            throw new InvalidOperationException("Cannot undo or redo while a batch is open.");
        }
    }

    private void EndBatch() {
        if (--_batchDepth > 0) {
            return;
        }

        var commands = _batch;
        _batch = null;

        if (commands is not { Count: > 0 }) {
            return;
        }

        Record(commands.Count == 1 ? commands[0] : new CompositeCommand(commands));
    }

    private sealed class BatchScope(UndoHistory? history) : IDisposable {
        private UndoHistory? _history = history;

        public void Dispose() {
            _history?.EndBatch();
            _history = null;
        }
    }
}
