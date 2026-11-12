using FactoryPlanner.Calculation;
using System.Linq;

namespace FactoryPlanner.UI.Services;

internal static class CalculationDiagnosticIdentity {
    internal static string Key(PlanDiagnostic diagnostic) =>
        $"{diagnostic.Code}\n{diagnostic.Severity}\n{diagnostic.Message}\n{string.Join(";", diagnostic.Elements.Select(element => $"{element.NodeId}/{element.PortId}/{element.ConnectionId}").Order())}";
}
