namespace FactoryPlanner.Sessions;

/// <summary>One reversible edit to a plan. <see cref="Undo"/> must restore exactly the state
/// <see cref="Execute"/> started from, and calling <see cref="Execute"/> again must redo it.</summary>
public interface IUndoableCommand {
    /// <summary>What replaying this command changes; drives the dirty broadcast after undo or redo.</summary>
    PlanChangeKind Change { get; }

    void Execute();
    void Undo();
}
