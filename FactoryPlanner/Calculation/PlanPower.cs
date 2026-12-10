using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;

namespace FactoryPlanner.Calculation;

/// <param name="DrawnFromOutside">The power the plan's unconnected power inputs take, per second.</param>
/// <param name="SentOutside">The power the plan's unconnected power outputs send, per second.</param>
public sealed record PowerTotal(string ItemId, string Name, string Unit, double DrawnFromOutside, double SentOutside);

public static class PlanPower {
    private static readonly string[] Prefixes = ["", "k", "M", "G", "T"];

    /// <summary>Totals the rates of unconnected power ports on recipe nodes, one entry per power item.</summary>
    public static IReadOnlyList<PowerTotal> Summarize(Plan plan, IReadOnlyDictionary<Guid, double> portRates) {
        var connected = new HashSet<IPort>(ReferenceEqualityComparer.Instance);
        foreach (var connection in plan.Connections) {
            connected.Add(connection.InputPort);
            connected.Add(connection.OutputPort);
        }

        var totals = new Dictionary<string, (string Name, string Unit, double Drawn, double Sent)>();
        foreach (var node in plan.Nodes.OfType<RecipeNode>()) {
            Add(node.InputPorts, isOutput: false);
            Add(node.OutputPorts, isOutput: true);

            void Add(IEnumerable<IPort> ports, bool isOutput) {
                foreach (var port in ports) {
                    if (port is not NodePort { ItemId: { } itemId, PowerUnit: { } unit } nodePort || connected.Contains(port)) {
                        continue;
                    }

                    portRates.TryGetValue(nodePort.Id, out var rate);
                    var (name, _, drawn, sent) = totals.GetValueOrDefault(itemId, (nodePort.Name, unit, 0d, 0d));
                    totals[itemId] = isOutput ? (name, unit, drawn, sent + rate) : (name, unit, drawn + rate, sent);
                }
            }
        }

        return totals.Select(entry => new PowerTotal(entry.Key, entry.Value.Name, entry.Value.Unit, entry.Value.Drawn, entry.Value.Sent))
            .OrderBy(total => total.Name, StringComparer.CurrentCulture).ToArray();
    }

    /// <summary>Formats a per-second power amount with an SI prefix, such as <c>8 kW</c>.</summary>
    public static string Format(double amount, string unit) {
        var prefix = 0;
        while (Math.Abs(amount) >= 1000 && prefix < Prefixes.Length - 1) {
            amount /= 1000;
            prefix++;
        }

        return $"{amount:0.###} {Prefixes[prefix]}{unit}";
    }
}
