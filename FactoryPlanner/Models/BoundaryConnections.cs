namespace FactoryPlanner.Models;

public static class BoundaryConnections {
    public static bool CanAdd(IEnumerable<NodeConnection> connections, Node output, Node input) {
        return output is not TargetNode && input is not SupplyNode
            && (output is not SupplyNode || input is RecipeNode)
            && (input is not TargetNode || output is RecipeNode)
            && !connections.Any(connection =>
                output is SupplyNode && connection.OutputNode == output
                || input is TargetNode && connection.InputNode == input);
    }

    public static void Validate(IEnumerable<NodeConnection> connections) {
        var accepted = new List<NodeConnection>();
        foreach (var connection in connections) {
            if (!CanAdd(accepted, connection.OutputNode, connection.InputNode)) {
                throw new InvalidDataException("A boundary must connect to one recipe node at most.");
            }
            accepted.Add(connection);
        }
    }
}
