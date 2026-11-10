using FactoryPlanner.Abstractions;

namespace FactoryPlanner.Models;

public static class BoundaryConnections {
    public static bool CanAdd(Node output, Node input) {
        return output is not TargetNode && input is not SupplyNode
            && (output is not SupplyNode || input is RecipeNode)
            && (input is not TargetNode || output is RecipeNode);
    }

    public static void Validate(IEnumerable<NodeConnection> connections) {
        var ports = new HashSet<(IPort Output, IPort Input)>();
        foreach (var connection in connections) {
            if (!CanAdd(connection.OutputNode, connection.InputNode)) {
                throw new InvalidDataException("A boundary must connect to recipe nodes only.");
            }
            if (!ports.Add((connection.OutputPort, connection.InputPort))) {
                throw new InvalidDataException("A port pair can be connected only once.");
            }
        }
    }
}
