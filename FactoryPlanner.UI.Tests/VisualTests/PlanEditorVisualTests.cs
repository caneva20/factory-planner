using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactoryPlanner.UI.Controls;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Calculation;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.Views;
using FactoryPlanner.UI.ViewModels;

namespace FactoryPlanner.UI.Tests.VisualTests;

public sealed class PlanEditorVisualTests {
    private static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");

    [AvaloniaFact]
    public Task Nodes_Default_Light() => VerifyEditor(1100, 720, ThemeVariant.Light);

    [AvaloniaFact]
    public Task Nodes_Default_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Diagnostics_Badges_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, diagnosticState: "badges");

    [AvaloniaFact]
    public Task Diagnostics_ReadableZoom_Dark() => VerifyEditor(1600, 1000, ThemeVariant.Dark, diagnosticState: "readable-zoom");

    [AvaloniaFact]
    public Task Diagnostics_ReadableZoom_Light() => VerifyEditor(1600, 1000, ThemeVariant.Light, diagnosticState: "readable-zoom");

    [AvaloniaFact]
    public Task Diagnostics_Details_Light() => VerifyEditor(1100, 720, ThemeVariant.Light, diagnosticState: "details");

    [AvaloniaFact]
    public Task Diagnostics_Settings_Minimum_Dark() => VerifyEditor(720, 480, ThemeVariant.Dark, diagnosticState: "settings");

    [AvaloniaFact]
    public Task Diagnostics_Failure_Light() => VerifyEditor(1100, 720, ThemeVariant.Light, diagnosticState: "failure");

    [AvaloniaFact]
    public Task Boundaries_TargetDriven_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark,
        boundaryMode: PlanningMode.TargetDriven);

    [AvaloniaFact]
    public Task Boundaries_CapacityDriven_Light() => VerifyEditor(1100, 720, ThemeVariant.Light,
        boundaryMode: PlanningMode.CapacityDriven);

    [AvaloniaFact]
    public Task Nodes_Minimum_Dark() => VerifyEditor(720, 480, ThemeVariant.Dark);

    [AvaloniaFact]
    public Task Nodes_Detail_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, detail: true);

    [AvaloniaFact]
    public Task Connections_Routed_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark,
        connectionStyle: ConnectionStyle.AutoRoutedOrthogonal, waypoints: true);

    [AvaloniaFact]
    public Task Connections_Curved_Light() => VerifyEditor(1100, 720, ThemeVariant.Light,
        connectionStyle: ConnectionStyle.Curved, waypoints: true);

    [AvaloniaFact]
    public Task Connections_Hover_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark,
        connectionStyle: ConnectionStyle.AutoRoutedOrthogonal, waypoints: true, hover: true);

    [AvaloniaFact]
    public Task Picker_Compact_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, pickerState: "compact");

    [AvaloniaFact]
    public Task Picker_Preview_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, pickerState: "preview");

    [AvaloniaFact]
    public Task Picker_Empty_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, pickerState: "empty");

    [AvaloniaFact]
    public Task Picker_Replacement_Light() => VerifyEditor(1100, 720, ThemeVariant.Light, pickerState: "replacement");

    [AvaloniaFact]
    public Task Picker_Connection_Dark() => VerifyEditor(1100, 720, ThemeVariant.Dark, pickerState: "connection");

    [AvaloniaFact]
    public Task Picker_Supply_Light() => VerifyEditor(1100, 720, ThemeVariant.Light, pickerState: "supply");

    [AvaloniaFact]
    public Task Picker_Constrained_Dark() => VerifyEditor(720, 480, ThemeVariant.Dark, pickerState: "preview");

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Create_Light(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Light, creating: true);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_Validation_Light(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Light, invalid: true);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_IconsOnly_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark,
        creating: true, showItemNames: false);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public Task BoundaryDialog_EmptyResults_Dark(bool supply) => VerifyBoundaryDialog(supply, ThemeVariant.Dark,
        creating: true, search: "missing item");

    private static async Task VerifyBoundaryDialog(bool supply, ThemeVariant theme, bool creating = false,
        bool invalid = false, bool showItemNames = true, string search = "", [CallerMemberName] string testName = "") {
        var path = Path.Combine("visual-test-workspaces", testName, supply.ToString());
        ResetDirectory(path);
        var application = Application.Current!;
        var originalTheme = application.RequestedThemeVariant;
        var workspace = CreateWorkspace(path);
        var model = new BoundaryEditorViewModel(workspace.Recipes, supply, creating ? null : "iron-ore", creating ? null : 2,
            showItemNames) { SearchText = search };
        if (invalid) {
            model.RateText = "-1";
            Assert.Null(model.Validate());
        }
        var action = creating ? "Add" : "Edit";
        var dialog = new BoundaryEditorDialog(
            $"{action} {(supply ? "external supply" : "production goal")}", model);
        try {
            application.RequestedThemeVariant = theme;
            await Verify(dialog).UseDirectory("Snapshots").UseFileName($"{nameof(PlanEditorVisualTests)}.{testName}_supply={supply}");
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                dialog.Close();
                application.RequestedThemeVariant = originalTheme;
            });
            DeleteDirectory(path);
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlanSettingsDialog_Dark(bool creating) {
        var application = Application.Current!;
        var originalTheme = application.RequestedThemeVariant;
        var dialog = new PlanSettingsDialog(
            new PlanSettingsEditorViewModel(creating) { Name = "Iron production" });
        try {
            application.RequestedThemeVariant = ThemeVariant.Dark;
            await Verify(dialog).UseDirectory("Snapshots").UseParameters(creating);
        } finally {
            await Dispatcher.UIThread.InvokeAsync(() => {
                dialog.Close();
                application.RequestedThemeVariant = originalTheme;
            });
        }
    }

    private static async Task VerifyEditor(
        double width,
        double height,
        ThemeVariant theme,
        bool detail = false,
        ConnectionStyle connectionStyle = ConnectionStyle.Orthogonal,
        bool waypoints = false,
        bool hover = false,
        string? pickerState = null,
        PlanningMode? boundaryMode = null,
        string? diagnosticState = null,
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
                AutosaveEnabled = false,
                ConnectionStyle = connectionStyle
            };
            view = new WorkspaceView();
            view.Configure(settingsService);
            var workspace = CreateWorkspace(workspaceDirectory);
            if (boundaryMode.HasValue) AddBoundaryGraph(workspace, boundaryMode.Value);
            var controlPoint = new Point(475, 350);
            if (waypoints) workspace.SelectedPlan!.Plan.Connections[0].Waypoints.Add(new Position(controlPoint.X, controlPoint.Y));
            view.LoadWorkspace(workspace);

            var window = new Window {
                Width = width,
                Height = height,
                Content = view
            };

            window.Show();
            window.UpdateLayout();
            view.GetVisualDescendants().OfType<PlanEditor>().Single().FitToContent();
            if (detail) {
                var node = view.GetVisualDescendants().OfType<NodeView>()
                    .Single(nodeView => nodeView.Node.Label == "Smelt iron");
                node.Node.InputPorts[0].ValueLabel = "2032";
                node.Node.OutputPorts[0].ValueLabel = "1016";
                node.Rebuild();
                node.IsSelected = true;
                node.SetPortConnected(node.Node.OutputPorts[0], false);
                node.SetPortPending(node.Node.OutputPorts[0], true);
                view.GetVisualDescendants().OfType<GridCanvas>().Single().SetViewport(-450, 100, 1);
            }
            window.UpdateLayout();

            Dispatcher.UIThread.RunJobs();
            if (diagnosticState != null) {
                var editor = view.GetVisualDescendants().OfType<PlanEditor>().Single();
                editor.EnableCalculation(new DiagnosticService(CreateDiagnosticFeedback(workspace.SelectedPlan!.Plan, diagnosticState)));
            }
            await CalculationVisualTestSupport.WaitForStatus(view, diagnosticState == "failure" ? "Calculation failed"
                : boundaryMode.HasValue ? "Calculated" : "Incomplete plan");
            if (diagnosticState == "readable-zoom") {
                view.GetVisualDescendants().OfType<GridCanvas>().Single().SetViewport(40, 140, .8);
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }
            if (diagnosticState == "details") {
                var badge = view.GetVisualDescendants().OfType<NodeView>().Single(node => node.Node.InputPorts.Count == 0
                    && node.Node.OutputPorts.Count == 0).FindControl<CalculationIssueBadge>("NodeIssues")!;
                var button = Assert.IsType<Button>(badge.Content);
                ToolTip.SetShowDelay(button, 0);
                window.MouseMove(button.TranslatePoint(button.Bounds.Center, window)!.Value);
                Dispatcher.UIThread.RunJobs();
                Assert.True(badge.IsExpanded);
                window.UpdateLayout();
                // Capture the settled tooltip rather than its opening animation.
                await Task.Delay(300);
                Dispatcher.UIThread.RunJobs();
            } else if (diagnosticState == "settings") {
                view.FindControl<Button>("CalculationSettingsIssue")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
            }
            if (waypoints) {
                var viewport = view.GetVisualDescendants().OfType<GridCanvas>().Single();
                if (hover) {
                    var path = view.GetVisualDescendants().OfType<ConnectionPathView>().First();
                    var segment = path.RoutingPoints.Zip(path.RoutingPoints.Skip(1))
                        .MaxBy(pair => Math.Abs(pair.Second.X - pair.First.X) + Math.Abs(pair.Second.Y - pair.First.Y));
                    controlPoint = segment.First + (segment.Second - segment.First) / 2;
                }
                var screenPoint = viewport.TranslatePoint(new Point(controlPoint.X * viewport.Zoom + viewport.PanOffset.X,
                    controlPoint.Y * viewport.Zoom + viewport.PanOffset.Y), window)!.Value;
                window.MouseMove(screenPoint);
                if (!hover) window.MouseMove(new Point(1050, 650));
                window.UpdateLayout();
            }

            if (pickerState != null) {
                var editor = view.GetVisualDescendants().OfType<PlanEditor>().Single();
                var node = view.GetVisualDescendants().OfType<NodeView>().First();
                Point Center(Control control) => control.TranslatePoint(
                    new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
                void Click(Point point) {
                    window.MouseMove(point);
                    window.MouseDown(point, MouseButton.Left);
                    window.MouseUp(point, MouseButton.Left);
                    Dispatcher.UIThread.RunJobs();
                }
                if (pickerState == "replacement") {
                    Click(Center(node.TileHost));
                } else if (pickerState is "connection" or "supply") {
                    if (pickerState == "supply") node = view.GetVisualDescendants().OfType<NodeView>()
                        .Single(candidate => candidate.Node.Label == "Smelt iron");
                    var port = node.GetVisualDescendants().OfType<NodePortView>().First(port => port.IsInput == (pickerState == "supply"));
                    var from = Center(port);
                    var to = editor.TranslatePoint(new Point(250, 350), window)!.Value;
                    window.MouseDown(from, MouseButton.Left);
                    window.MouseMove(from + new Point(10, 0));
                    window.MouseMove(to);
                    window.MouseUp(to, MouseButton.Left);
                } else {
                    var anchor = editor.TranslatePoint(new Point(editor.Bounds.Width - 20, editor.Bounds.Height - 20), window)!.Value;
                    window.MouseMove(anchor);
                    for (var click = 0; click < 2; click++) {
                        window.MouseDown(anchor, MouseButton.Left);
                        window.MouseUp(anchor, MouseButton.Left);
                    }
                }
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var picker = Assert.Single(view.GetVisualDescendants().OfType<RecipePicker>());
                picker.Model.PreviewEnabled = pickerState is "preview" or "replacement" or "connection" or "supply";
                if (pickerState == "empty") picker.Model.Search = "no such recipe";
                window.MouseMove(new Point(0, 0));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }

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

    private static PlanCalculationFeedback CreateDiagnosticFeedback(Plan plan, string state) {
        if (state == "failure") return PlanCalculationFeedback.Failure();
        if (state == "settings") return new(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(),
            [new(PlanDiagnosticCodes.InvalidSettings, PlanDiagnosticSeverity.Error, "The planning objective is not valid for this planning mode.", [])]);
        var unknown = plan.Nodes.Single(node => node.InputPorts.Count == 0 && node.OutputPorts.Count == 0);
        List<PlanDiagnostic> diagnostics = [new(PlanDiagnosticCodes.InvalidRecipe, PlanDiagnosticSeverity.Error,
            "Choose an available recipe for this machine.", [new(unknown.Id)])];
        foreach (var node in plan.Nodes.Where(node => node.InputPorts.Count > 0)) {
            var port = (NodePort)node.InputPorts[0];
            diagnostics.Add(new(PlanDiagnosticCodes.MissingSupply, PlanDiagnosticSeverity.Warning,
                $"{port.Name} supply is below the required rate.", [new(node.Id, port.Id)]));
            if (state == "readable-zoom") diagnostics.Add(new(PlanDiagnosticCodes.InvalidConnection, PlanDiagnosticSeverity.Error,
                "Check the connected product and its rate.", [new(node.Id, port.Id)]));
        }
        var connection = plan.Connections[0];
        diagnostics.Add(new(PlanDiagnosticCodes.InvalidConnection, PlanDiagnosticSeverity.Error,
            "This connection cannot carry the required product.", [new(connection.OutputNode.Id, ConnectionId: connection.Id)]));
        return new(PlanCalculationStatus.InvalidPlan, new Dictionary<Guid, decimal>(), diagnostics);
    }

    private sealed class DiagnosticService(PlanCalculationFeedback feedback) : IPlanCalculationService {
        private sealed record Input : IPlanCalculationInput;
        public IPlanCalculationInput Capture(Plan plan) => new Input();
        public PlanCalculationFeedback Calculate(IPlanCalculationInput input) => feedback;
    }

    private static void AddMachineGraph(Plan plan, RecipeCatalog recipes) {
        var nextNodeId = 1;
        RecipeNode Create(string machineId, string recipeId, Position position) {
            var node = new RecipeNode(Guid.Parse($"20000000-0000-0000-0000-{nextNodeId++:D12}"), machineId, recipeId, position);
            recipes.ChangeRecipe(node, recipes.Choices.Single(choice => choice.MachineId == machineId && choice.RecipeId == recipeId));
            return node;
        }

        var miner = Create("miner", "mine-iron", new Position(50, 75));
        miner.MachineCount = 2;
        var smelter = Create("smelter", "smelt-iron", new Position(575, 75));
        smelter.MachineCount = 1.5m;
        var gearPress = Create("gear-press", "press-gear", new Position(575, 425));
        gearPress.Orientation = NodeOrientation.Left;
        var assembler = Create("assembler", "assemble-part", new Position(1100, 75));
        assembler.Orientation = NodeOrientation.Vertical;
        var storage = Create("storage", "store-part", new Position(1100, 525));
        storage.Orientation = NodeOrientation.Up;
        var unknown = new RecipeNode("removed-machine", "removed-recipe", new Position(50, 425));

        plan.Nodes.AddRange([miner, smelter, gearPress, assembler, storage, unknown]);
        plan.Connections.Add(new NodeConnection(miner, miner.OutputPorts[0], smelter, smelter.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(smelter, smelter.OutputPorts[0], assembler, assembler.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(gearPress, gearPress.OutputPorts[0], assembler, assembler.InputPorts[1]));
        plan.Connections.Add(new NodeConnection(assembler, assembler.OutputPorts[0], storage, storage.InputPorts[0]));
    }

    private static void AddBoundaryGraph(WorkspaceSession workspace, PlanningMode mode) {
        var plan = workspace.SelectedPlan!.Plan;
        plan.Nodes.Clear();
        plan.Connections.Clear();
        plan.Settings = new PlanSettings {
            Mode = mode,
            Objective = mode == PlanningMode.TargetDriven
                ? PlanningObjective.MinimizeExternalSupply : PlanningObjective.MaximizeTargetOutput
        };
        var supply = new SupplyNode("iron-ore", new Position(50, 200)) { MaximumRate = 5 };
        var recipe = new RecipeNode("smelter", "smelt-iron", new Position(450, 200)) { MachineCount = 2.5m };
        workspace.Recipes.ChangeRecipe(recipe, workspace.Recipes.Choices.Single(choice => choice.RecipeId == "smelt-iron"));
        var target = new TargetNode("iron-ingot", 1.25, new Position(850, 200));
        plan.Nodes.AddRange([supply, recipe, target]);
        plan.Connections.Add(new NodeConnection(supply, supply.OutputPorts[0], recipe, recipe.InputPorts[0]));
        plan.Connections.Add(new NodeConnection(recipe, recipe.OutputPorts[0], target, target.InputPorts[0]));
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
