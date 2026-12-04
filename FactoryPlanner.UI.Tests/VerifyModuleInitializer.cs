using System.Runtime.CompilerServices;
using DiffEngine;
using FactoryPlanner.UI.Controls;
using VerifyTests;

namespace FactoryPlanner.UI.Tests;

public static class VerifyModuleInitializer {
    [ModuleInitializer]
    public static void Initialize() {
        DiffRunner.Disabled = true;
        // A wall-clock batch budget interleaves wires and nodes differently from run to run.
        PlanEditor.StagedBatchBudget = TimeSpan.MaxValue;
        VerifierSettings.UseSsimForPng();
        VerifyAvalonia.Initialize();
        VerifierSettings.IgnoreMembers((string name) =>
            name.StartsWith("__AvaloniaReserved::Classes::", StringComparison.Ordinal));
    }
}
