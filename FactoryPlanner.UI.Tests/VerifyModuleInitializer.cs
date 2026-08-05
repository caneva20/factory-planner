using System.Runtime.CompilerServices;
using VerifyTests;

namespace FactoryPlanner.UI.Tests;

public static class VerifyModuleInitializer {
    [ModuleInitializer]
    public static void Initialize() {
        VerifierSettings.UseSsimForPng();
        VerifyAvalonia.Initialize();
    }
}
