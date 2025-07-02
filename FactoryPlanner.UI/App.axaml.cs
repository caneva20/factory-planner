using System.Linq;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core.Plugins;
using Avalonia.Markup.Xaml;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System;
using System.Collections.Generic;

namespace FactoryPlanner.UI;

public partial class App : Application {
    private readonly NodeService _nodeService;
    private readonly NodeConnectionService _nodeConnectionService;

    public App() {
        var (nodes, connections) = GenerateDebugNodes();

        _nodeService = new NodeService { Nodes = nodes.ToList() };
        _nodeConnectionService = new NodeConnectionService(_nodeService) { Connections = connections.ToList() };
    }

    public override void Initialize() {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted() {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit. 
            // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
            DisableAvaloniaDataAnnotationValidation();
            desktop.MainWindow = new MainWindow(_nodeService, _nodeConnectionService) { DataContext = new MainWindowViewModel(), };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void DisableAvaloniaDataAnnotationValidation() {
        // Get an array of plugins to remove
        var dataValidationPluginsToRemove = BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        // remove each entry found
        foreach (var plugin in dataValidationPluginsToRemove) {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }

    private (IEnumerable<Node>, IEnumerable<NodeConnection>) GenerateDebugNodes() {
        var random = Random.Shared;

        var nodes = new List<Node>();
        var connections = new List<NodeConnection>();

        for (var i = 0; i < 5; i++) {
            var node = new Node($"Node {i}", new Position(random.Next(10, 600), random.Next(10, 600))) {
                InputPorts = Enumerable.Range(0, random.Next(1, 4)).Select(_ => new InputPort(NewId())).Cast<IInputPort>().ToList(),
                OutputPorts = Enumerable.Range(0, random.Next(1, 4)).Select(_ => new OutputPort(NewId())).Cast<IOutputPort>().ToList()
            };

            nodes.Add(node);

            if (i == 0) {
                continue;
            }

            for (var outputIndex = 0; outputIndex < node.OutputPorts.Count; outputIndex++) {
                var targetNode = nodes[random.Next(0, nodes.Count - 1)];

                connections.Add(new NodeConnection(node, outputIndex, targetNode, random.Next(0, targetNode.InputPorts.Count)));
            }
        }

        return (nodes, connections);

        string NewId() => Guid.NewGuid().ToString()[..5];
    }
}