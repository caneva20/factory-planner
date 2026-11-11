using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Commands;

/// <summary>Swaps the plan's groups between two captured states. Every group operation, including the
/// cascade that deletes an emptied group, reduces to a before and after state.</summary>
public sealed class GroupStateCommand(
    NodeGroupService groups,
    IReadOnlyList<NodeGroupState> before,
    IReadOnlyList<NodeGroupState> after
) : IUndoableCommand {
    public PlanChangeKind Change => PlanChangeKind.Layout;

    public void Execute() => groups.RestoreState(after);

    public void Undo() => groups.RestoreState(before);

    /// <summary>Runs a group edit and records it as one undo step when it changed anything.</summary>
    public static void Record(UndoHistory history, NodeGroupService groups, Action edit) {
        var before = groups.CaptureState();
        edit();
        var after = groups.CaptureState();

        if (!before.SequenceEqual(after)) {
            history.Record(new GroupStateCommand(groups, before, after));
        }
    }
}
