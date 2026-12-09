using FactoryPlanner.Calculation;
using FactoryPlanner.Definitions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Tests.VisualTests;

/// <summary>
/// The seeded editor graph shared by the editor state tests and the remaining
/// visual snapshot tests: five valid recipe nodes around an unknown machine, so
/// calculations end partially solved with one node-scoped diagnostic.
/// </summary>
internal static class PlanEditorTestGraph {
    public static readonly GameReference FactoryGame = new("sample-game", "1.0", "standard");

    public const string MachineGraphDefinition = """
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

    /// <summary>Smelter and foundry have a clock and slots, the assembler has slots only.</summary>
    public const string MachineSetupDefinition = """
        {"schemaVersion":1,"revision":1,"game":{"id":"sample-game","version":"1.0","variant":"standard"},"rateUnit":"minute",
        "requiredFeatures":["machineClock","machineModules"],
        "items":[{"id":"iron-ore","name":"Iron ore"},{"id":"iron-ingot","name":"Iron ingot"},{"id":"gear","name":"Gear"},
                 {"id":"power-shard","name":"Power Shard"}],
        "modules":[{"id":"somersloop","name":"Somersloop","effects":{"productivity":1}},
                   {"id":"speed-module","name":"Speed module","effects":{"speed":0.2}}],
        "machines":[
          {"id":"smelter","name":"Smelter","clock":{"min":0.01,"max":2.5,"unlockItem":{"itemId":"power-shard","step":0.5}},
           "moduleSlots":{"count":1}},
          {"id":"foundry","name":"Foundry","speed":2,"clock":{"min":0.01,"max":2.5,"unlockItem":{"itemId":"power-shard","step":0.5}},
           "moduleSlots":{"count":2,"effectScale":0.5}},
          {"id":"assembler","name":"Assembler","moduleSlots":{"count":2}}],
        "recipes":[
          {"id":"smelt-iron","name":"Smelt iron","machineIds":["smelter","foundry"],"duration":2,
           "inputs":[{"itemId":"iron-ore","amount":1}],"outputs":[{"itemId":"iron-ingot","amount":1}]},
          {"id":"make-gear","name":"Make gear","machineIds":["assembler"],"duration":2,
           "inputs":[{"itemId":"iron-ingot","amount":1}],"outputs":[{"itemId":"gear","amount":1}]}
        ]}
        """;

    public static WorkspaceSession CreateMachineSetupWorkspace(string path) {
        var workspace = new FactoryWorkspace(Guid.Parse("10000000-0000-0000-0000-000000000000"), "Setup Workspace", FactoryGame);
        var repository = new WorkspaceRepository(path);
        repository.SaveTestManifest(workspace, null, [], TestDefinitions.FromJson(FactoryGame, MachineSetupDefinition));

        var session = WorkspaceSession.Open(repository);
        var recipes = session.Recipes;
        var nextNodeId = 1;
        RecipeNode Create(string machineId, string recipeId, Position position) {
            var node = new RecipeNode(Guid.Parse($"20000000-0000-0000-0000-{nextNodeId++:D12}"), machineId, recipeId, position);
            recipes.ChangeRecipe(node, recipes.Choices.Single(choice => choice.MachineId == machineId && choice.RecipeId == recipeId));
            return node;
        }

        var boosted = Create("smelter", "smelt-iron", new Position(50, 75));
        (boosted.Clock, boosted.Modules) = (1.5m, new Dictionary<string, int> { ["somersloop"] = 1 });
        var plain = Create("smelter", "smelt-iron", new Position(575, 75));
        var foundry = Create("foundry", "smelt-iron", new Position(1100, 75));
        var assembler = Create("assembler", "make-gear", new Position(50, 425));
        assembler.Modules = new Dictionary<string, int> { ["speed-module"] = 2 };
        session.CreateDraft("Setup line").Plan.Nodes.AddRange([boosted, plain, foundry, assembler]);
        return session;
    }

    public static WorkspaceSession CreateWorkspace(string path) {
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

    public static void AddBoundaryGraph(WorkspaceSession workspace, PlanningMode mode) {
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

    public static PlanCalculationFeedback CreateDiagnosticFeedback(Plan plan, string state) {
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
}

/// <summary>Stands in for the calculation service and returns the same feedback on every run.</summary>
internal sealed class PlanCalculationStubService(PlanCalculationFeedback feedback) : IPlanCalculationService {
    private sealed record Input : IPlanCalculationInput;
    public IPlanCalculationInput Capture(Plan plan) => new Input();
    public PlanCalculationFeedback Calculate(IPlanCalculationInput input) => feedback;
}
