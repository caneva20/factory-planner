using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Services;

internal static class CalculationDiagnosticTargets {
    public static bool IsConnection(PlanElementReference element) => element.ConnectionId.HasValue && !element.PortId.HasValue;

    public static PlanDiagnostic[] ForNode(IReadOnlyList<PlanDiagnostic> diagnostics, Guid nodeId) =>
        diagnostics.Where(diagnostic => diagnostic.Elements.Any(element => element.NodeId == nodeId && !IsConnection(element))).ToArray();

    public static PlanDiagnostic[] ForConnection(IReadOnlyList<PlanDiagnostic> diagnostics, Guid connectionId) =>
        diagnostics.Where(diagnostic => diagnostic.Elements.Any(element => IsConnection(element) && element.ConnectionId == connectionId)).ToArray();
}
