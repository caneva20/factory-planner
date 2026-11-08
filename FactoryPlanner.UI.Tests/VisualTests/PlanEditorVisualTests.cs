using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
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
        repository.SaveTestManifest(workspace, null, []);

        var session = WorkspaceSession.Open(repository);
        AddMachineGraph(session.CreateDraft("Smelting line").Plan);

        return session;
    }

    private static void AddMachineGraph(Plan plan) {
        var miner = new Node("Miner", new Position(50, 75)) {
            Machine = new NodeMachine("miner", "Miner") { IconId = "miner" },
            MachineCount = 2,
            OutputPorts = [new OutputPort("Iron ore") { IconId = "iron", ValueLabel = "60" }]
        };
        var smelter = new Node("Smelter", new Position(250, 75)) {
            Machine = new NodeMachine("smelter", "Smelter") { IconId = "furnace" },
            MachineCount = 1.5m,
            InputPorts = [new InputPort("Iron ore") { IconId = "iron", ValueLabel = "60" }],
            OutputPorts = [new OutputPort("Iron ingot") { IconId = "iron", ValueLabel = "30" }]
        };
        var gearPress = new Node("Gear press", new Position(250, 225)) {
            Machine = new NodeMachine("press", "Gear press") { IconId = "gear" },
            InputPorts = [new InputPort("Iron ingot") { IconId = "iron", ValueLabel = "15" }],
            OutputPorts = [new OutputPort("Gear") { IconId = "gear", ValueLabel = "15" }]
        };
        var assembler = new Node("Assembler", new Position(450, 300)) {
            Machine = new NodeMachine("assembler", "Assembler") { IconId = "assembler" },
            Orientation = NodeOrientation.Vertical,
            InputPorts = [
                new InputPort("Iron ingot") { IconId = "iron", ValueLabel = "30" },
                new InputPort("Gear") { IconId = "gear", ValueLabel = "15" }
            ],
            OutputPorts = [new OutputPort("Part") { IconId = "copper", ValueLabel = "10" }]
        };
        var storage = new Node("Storage", new Position(650, 440)) {
            InputPorts = [new InputPort("Part")]
        };

        plan.Nodes.AddRange([miner, smelter, gearPress, assembler, storage]);
        plan.Connections.Add(new NodeConnection(miner, miner.OutputPorts[0], smelter, smelter.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(smelter, smelter.OutputPorts[0], assembler, assembler.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(gearPress, gearPress.OutputPorts[0], assembler, assembler.InputPorts[1]));
        plan.Connections.Add(new NodeConnection(assembler, assembler.OutputPorts[0], storage, storage.InputPorts[0]));
    }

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
