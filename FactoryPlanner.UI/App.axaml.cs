using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Services;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI;

public partial class App : Application {
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;
    private readonly EditorSelectionService _selectionService;
    private readonly NodeGroupService _nodeGroupService;
    private readonly EditorContextMenuService _editorContextMenuService;
    private readonly SettingsService _settingsService;
    private readonly AppearanceService _appearanceService;

    public App() {
        _settingsService = new SettingsService();
        _appearanceService = new AppearanceService(_settingsService);

        var (nodes, connections) = GenerateDebugNodes();

        _nodeService = new NodeService { Nodes = nodes.ToList() };
        _nodeConnectionService = new NodeConnectionService(_nodeService) { Connections = connections.ToList() };
        _selectionService = new EditorSelectionService();
        _nodeGroupService = new NodeGroupService();
        _editorContextMenuService = new EditorContextMenuService();
    }

    public override void Initialize() {
        AvaloniaXamlLoader.Load(this);
        _appearanceService.ApplyCurrentMode();
    }

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            desktop.MainWindow = new MainWindow(
                _nodeService,
                _nodeConnectionService,
                _selectionService,
                _nodeGroupService,
                _editorContextMenuService,
                _appearanceService,
                _settingsService
            ) {
                DataContext = new MainWindowViewModel(),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private (IEnumerable<Node>, IEnumerable<NodeConnection>) GenerateDebugNodes() {
        var ironMiner = new Node("Iron extraction", new Position(50, 100)) {
            IconId = "miner",
            Detail = "1 product / cycle",
            OutputPorts = [Output("Iron ore", "iron", "3 / cycle")]
        };
        var copperMiner = new Node("Copper extraction", new Position(50, 350)) {
            IconId = "miner",
            Detail = "1 product / cycle",
            OutputPorts = [Output("Copper ore", "copper", "2 / cycle")]
        };
        var smelter = new Node("Basic smelting", new Position(350, 100)) {
            IconId = "furnace",
            Detail = "2 products / cycle",
            InputPorts = [Input("Iron ore", "iron", "3 / cycle"), Input("Cooling fluid", "fluid", "1 / cycle")],
            OutputPorts = [Output("Iron plate", "iron", "2 / cycle"), Output("Slag", null, "1 / cycle")]
        };
        var assembler = new Node("Precision component assembly", new Position(650, 175)) {
            IconId = "assembler",
            Detail = "2 products / cycle",
            InputPorts = [
                Input("Iron plate", "iron", "4 / cycle"),
                Input("Copper plate", "copper", "2 / cycle"),
                Input("Gear", "gear", "3 / cycle"),
                Input("Lubricant", "fluid", "1 / cycle")
            ],
            OutputPorts = [Output("Precision gear", "gear", "1 / cycle"), Output("Scrap", null, ".5 / cycle")]
        };
        var packing = new Node("Packing", new Position(950, 225)) {
            Detail = "Ready for transport",
            InputPorts = [Input("Precision gear", "gear", "1 / cycle")]
        };

        var nodes = new List<Node> { ironMiner, copperMiner, smelter, assembler, packing };
        var connections = new List<NodeConnection> {
            new(ironMiner, ironMiner.OutputPorts[0], smelter, smelter.InputPorts[0]),
            new(smelter, smelter.OutputPorts[0], assembler, assembler.InputPorts[0]),
            new(copperMiner, copperMiner.OutputPorts[0], assembler, assembler.InputPorts[1]),
            new(assembler, assembler.OutputPorts[0], packing, packing.InputPorts[0])
        };

        return (nodes, connections);

        static IInputPort Input(string name, string? iconId, string valueLabel) => new InputPort(name) {
            IconId = iconId,
            ValueLabel = valueLabel
        };

        static IOutputPort Output(string name, string? iconId, string valueLabel) => new OutputPort(name) {
            IconId = iconId,
            ValueLabel = valueLabel
        };
    }
}
