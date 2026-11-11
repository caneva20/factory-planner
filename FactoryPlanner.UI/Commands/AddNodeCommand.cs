using FactoryPlanner.Models;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Commands;

public sealed class AddNodeCommand(NodeService nodes, Node node) : IUndoableCommand {
    public PlanChangeKind Change => PlanChangeKind.Content;

    public void Execute() => nodes.Add(node);

    public void Undo() => nodes.Remove(node);
}
