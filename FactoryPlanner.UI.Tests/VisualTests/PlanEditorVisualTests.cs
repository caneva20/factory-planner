using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class PlanEditorVisualTests {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");

    [AvaloniaFact]
    public Task Nodes_Default_Light() => VerifyEditor(1100, 720, ThemeVariant.Light);

    [AvaloniaFact]
    public Task Nodes_Default_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Nodes_Minimum_Dark() => VerifyEditor(720, 480, ThemeVariant.Dark);

    private static async Task VerifyEditor(
        double width,
        double height,
        ThemeVariant theme,
        [CallerMemberName] string testName = ""
    ) {
        var application = Application.Current
                          ?? throw new InvalidOperationException("Avalonia application is not initialized.");
        application.RequestedThemeVariant = theme;

        var settingsDirectory = Path.Combine("visual-test-settings", testName);
        var workspaceDirectory = Path.Combine("visual-test-workspaces", testName);
        ResetDirectory(settingsDirectory);
        ResetDirectory(workspaceDirectory);

        WorkspaceView? view = null;

        try {
            var settingsService = new SettingsService(settingsDirectory) {
                AutosaveEnabled = false
            };
            view = new WorkspaceView();
            view.Configure(settingsService);
            view.LoadWorkspace(CreateWorkspace(workspaceDirectory));

            var window = new Window {
                Width = width,
                Height = height,
                Content = view
            };

            await Verify(window)
                .UseDirectory("Snapshots")
                .UseMethodName(testName);
        } finally {
            if (view != null) {
                await Dispatcher.UIThread.InvokeAsync(view.UnloadWorkspace);
            }

            DeleteDirectory(settingsDirectory);
            DeleteDirectory(workspaceDirectory);
        }
    }

    private static WorkspaceSession CreateWorkspace(string path) {
        var workspace = new FactoryWorkspace(
            Guid.Parse("10000000-0000-0000-0000-000000000000"),
            "Node Workspace",
            FactoryGame
        );
        var repository = new WorkspaceRepository(path);
        repository.SaveTestManifest(workspace, null, [], TestDefinitions.FromJson(FactoryGame, MachineGraphDefinition));

        var session = WorkspaceSession.Open(repository);
        AddMachineGraph(session.CreateDraft("Smelting line").Plan, session.Recipes);

        return session;
    }

    private static void AddMachineGraph(Plan plan, RecipeCatalog recipes) {
        Node Create(string machineId, string recipeId, Position position) => recipes.CreateNode(
            recipes.Choices.Single(choice => choice.MachineId == machineId && choice.RecipeId == recipeId),
            position
        );

        var miner = Create("miner", "mine-iron", new Position(50, 75));
        miner.MachineCount = 2;
        var smelter = Create("smelter", "smelt-iron", new Position(250, 75));
        smelter.MachineCount = 1.5m;
        var gearPress = Create("gear-press", "press-gear", new Position(250, 225));
        var assembler = Create("assembler", "assemble-part", new Position(450, 300));
        assembler.Orientation = NodeOrientation.Vertical;
        var storage = Create("storage", "store-part", new Position(650, 440));
        var unknown = new Node("removed-machine", "removed-recipe", new Position(50, 250));

        plan.Nodes.AddRange([miner, smelter, gearPress, assembler, storage, unknown]);
        plan.Connections.Add(new NodeConnection(miner, miner.OutputPorts[0], smelter, smelter.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(smelter, smelter.OutputPorts[0], assembler, assembler.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(gearPress, gearPress.OutputPorts[0], assembler, assembler.InputPorts[1]));
        plan.Connections.Add(new NodeConnection(assembler, assembler.OutputPorts[0], storage, storage.InputPorts[0]));
    }

    private const string MachineGraphDefinition = """
        {"schemaVersion":1,"revision":1,"game":{"id":"sample-game","version":"1.0","variant":"standard"},"rateUnit":"minute",
        "items":[{"id":"iron-ore","name":"Iron ore","icon":"iron"},{"id":"iron-ingot","name":"Iron ingot","icon":"iron"},
                 {"id":"gear","name":"Gear","icon":"gear"},{"id":"part","name":"Part","icon":"copper"},{"id":"stock","name":"Stock"}],
        "machines":[{"id":"miner","name":"Miner","icon":"miner"},{"id":"smelter","name":"Smelter","icon":"furnace"},
                    {"id":"gear-press","name":"Gear press","icon":"gear"},{"id":"assembler","name":"Assembler","icon":"assembler"},
                    {"id":"storage","name":"Storage"}],
        "recipes":[
          {"id":"mine-iron","name":"Mine iron","machineIds":["miner"],"duration":1,"inputs":[],"outputs":[{"itemId":"iron-ore","amount":1}]},
          {"id":"smelt-iron","name":"Smelt iron","machineIds":["smelter"],"duration":2,
           "inputs":[{"itemId":"iron-ore","amount":1}],"outputs":[{"itemId":"iron-ingot","amount":1}]},
          {"id":"press-gear","name":"Press gear","machineIds":["gear-press"],"duration":2,
           "inputs":[{"itemId":"iron-ingot","amount":1}],"outputs":[{"itemId":"gear","amount":1}]},
          {"id":"assemble-part","name":"Assemble part","machineIds":["assembler"],"duration":4,
           "inputs":[{"itemId":"iron-ingot","amount":2},{"itemId":"gear","amount":1}],"outputs":[{"itemId":"part","amount":1}]},
          {"id":"store-part","name":"Store part","machineIds":["storage"],"duration":1,
           "inputs":[{"itemId":"part","amount":1}],"outputs":[{"itemId":"stock","amount":1}]}
        ]}
        """;

    private static void ResetDirectory(string path) {
        DeleteDirectory(path);
        Directory.CreateDirectory(path);
    }

    private static void DeleteDirectory(string path) {
        if (Directory.Exists(path)) {
            Directory.Delete(path, true);
        }
    }
}
