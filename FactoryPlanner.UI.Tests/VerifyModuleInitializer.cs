using System.Runtime.CompilerServices;
using DiffEngine;
using VerifyTests;

namespace FactoryPlanner.UI.Tests;

public static class VerifyModuleInitializer {
    [ModuleInitializer]
    public static void Initialize() {
        DiffRunner.Disabled = true;
        VerifierSettings.UseSsimForPng();
        VerifyAvalonia.Initialize();
        VerifierSettings.IgnoreMembers((string name) =>
            name.StartsWith("__AvaloniaReserved::Classes::", StringComparison.Ordinal));
    }
}
