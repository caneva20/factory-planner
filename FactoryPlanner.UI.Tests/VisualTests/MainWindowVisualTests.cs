using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using VerifyTests;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class MainWindowVisualTests {
    [AvaloniaFact]
    public Task Home_Default_Light() => VerifyHome(1100, 720, ThemeVariant.Light);

    [AvaloniaFact]
    public Task Home_Default_Dark() => VerifyHome(1100, 720, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Home_Minimum_Light() => VerifyHome(720, 480, ThemeVariant.Light);

    [AvaloniaFact]
    public Task Home_Minimum_Dark() => VerifyHome(720, 480, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Home_Populated_Light() => VerifyHome(1100, 720, ThemeVariant.Light, populated: true);

    [AvaloniaFact]
    public Task Home_Populated_Dark() => VerifyHome(1100, 720, ThemeVariant.Dark, populated: true);

    [AvaloniaFact]
    public Task Home_PopulatedMinimum_Light() => VerifyHome(720, 480, ThemeVariant.Light, populated: true);

    [AvaloniaFact]
    public Task Home_PopulatedMinimum_Dark() => VerifyHome(720, 480, ThemeVariant.Dark, populated: true);

    private static async Task VerifyHome(
        double width,
        double height,
        ThemeVariant theme,
        bool populated = false,
        [CallerMemberName] string testName = ""
    ) {
        var application = Application.Current
                          ?? throw new InvalidOperationException("Avalonia application is not initialized.");
        application.RequestedThemeVariant = theme;

        var settingsDirectory = Path.Combine("visual-test-settings", testName);
        ResetDirectory(settingsDirectory);

        try {
            var settingsService = new SettingsService(settingsDirectory);

            if (populated) {
                SeedRecentFactories(settingsService);
            }

            var window = new MainWindow(
                new WorkspaceApplication(TestDefinitions.Source),
                new AppearanceService(settingsService),
                settingsService
            ) {
                Width = width,
                Height = height
            };

            await Verify(window)
                .UseDirectory("Snapshots")
                .UseMethodName(testName);
        } finally {
            if (Directory.Exists(settingsDirectory)) {
                Directory.Delete(settingsDirectory, true);
            }
        }
    }

    private static void AddSampleGraph(Plan plan) {
        var nodes = new[] {
            new Node("test-machine", "test-recipe", new Position(0, 40)) {
            Label = "Mine", OutputPorts = [new OutputPort("Ore")] },
            new Node("test-machine", "test-recipe", new Position(160, 0)) {
            Label = "Smelter", InputPorts = [new InputPort("Ore")], OutputPorts = [new OutputPort("Ingot")] },
            new Node("test-machine", "test-recipe", new Position(160, 90)) {
            Label = "Press", InputPorts = [new InputPort("Ore")], OutputPorts = [new OutputPort("Plate")] },
            new Node("test-machine", "test-recipe", new Position(330, 45)) {
            Label = "Assembler", InputPorts = [new InputPort("Ingot"), new InputPort("Plate")] }
        };
        plan.Nodes.AddRange(nodes);
        plan.Connections.Add(new NodeConnection(nodes[0], nodes[0].OutputPorts[0], nodes[1], nodes[1].InputPorts[0]));
        plan.Connections.Add(new NodeConnection(nodes[0], nodes[0].OutputPorts[0], nodes[2], nodes[2].InputPorts[0]));
        plan.Connections.Add(new NodeConnection(nodes[1], nodes[1].OutputPorts[0], nodes[3], nodes[3].InputPorts[0]));
        plan.Connections.Add(new NodeConnection(nodes[2], nodes[2].OutputPorts[0], nodes[3], nodes[3].InputPorts[1]));
    }

    private static void SeedRecentFactories(SettingsService settingsService) {
        var root = Path.Combine(Path.GetTempPath(), "factory-planner-visual-home");
        ResetDirectory(root);
        var application = new WorkspaceApplication(TestDefinitions.Source);
        var games = TestDefinitions.Games;
        var factories = new[] {
            ("Old Save Archive", 0, 1, true),
            ("Orbital Test Bench", 1, 0, false),
            ("Deep Mining Co-op", 4, 1, false),
            ("Early Game Starter", 3, 2, false),
            ("Mega Base", 6, 0, false)
        };

        foreach (var (name, planCount, gameIndex, missing) in factories) {
            var path = Path.Combine(root, name.ToLowerInvariant().Replace(' ', '-'));
            var session = application.CreateFactory(path, name, games[gameIndex].Game);

            for (var index = 1; index <= planCount; index++) {
                AddSampleGraph(session.CreateDraft($"Plan {index}").Plan);
            }

            session.SaveAll();
            application.CloseFactory(UnsavedChangesChoice.Discard);
            settingsService.RecordRecentFactory(path, name);

            if (missing) {
                Directory.Delete(path, true);
            }
        }
    }

    private static void ResetDirectory(string path) {
        if (Directory.Exists(path)) {
            Directory.Delete(path, true);
        }

        Directory.CreateDirectory(path);
    }
}
