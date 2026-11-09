using FactoryPlanner.Models;

namespace FactoryPlanner.Calculation;

/// <summary>
///     Groups plan nodes into lines. Nodes share a line when a connection joins them, valid or not.
/// </summary>
internal sealed class PlanLineMap {
    private readonly Dictionary<Guid, int> _lines = [];

    public int Count { get; }

    public PlanLineMap(IReadOnlyCollection<Node> nodes, IEnumerable<NodeConnection> connections) {
        var parents = new Dictionary<Guid, Guid>();
        foreach (var node in nodes) {
            parents.TryAdd(node.Id, node.Id);
        }

        Guid Root(Guid id) {
            while (parents[id] != id) {
                parents[id] = parents[parents[id]];
                id = parents[id];
            }
            return id;
        }

        foreach (var connection in connections) {
            var output = connection.OutputNode.Id;
            var input = connection.InputNode.Id;
            if (parents.ContainsKey(output) && parents.ContainsKey(input)) {
                parents[Root(output)] = Root(input);
            }
        }

        var roots = new Dictionary<Guid, int>();
        foreach (var id in parents.Keys) {
            var root = Root(id);
            if (!roots.TryGetValue(root, out var line)) {
                line = roots.Count;
                roots.Add(root, line);
            }
            _lines.Add(id, line);
        }
        Count = roots.Count;
    }

    public int? LineOf(Guid nodeId) => _lines.TryGetValue(nodeId, out var line) ? line : null;
}
