using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Commands;
using FactoryPlanner.UI.Services;
using FactoryPlanner.UI.ViewModels;
using FactoryPlanner.UI.Views;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private IPort? _contextBoundaryPort;

    private void UpdateEmptyPlanAction() => EmptyTargetButton.IsVisible = _nodeService.Nodes.Count == 0;

    private void OnAddTargetClick(object? sender, RoutedEventArgs e) => AddBoundary(false);

    private void SetBoundaryRate(Node node, double? previous, double? rate) {
        if (_disposed || !_nodeViews.ContainsKey(node)) return;
        switch (node) {
            case SupplyNode supply when supply.MaximumRate == previous:
                History.Execute(new SetNodeValueCommand<SupplyNode, double?>(_nodeService, supply, previous, rate,
                    (target, value) => target.MaximumRate = value, PlanChangeKind.Content));
                break;
            case TargetNode target when previous is { } oldRate && rate is { } newRate && target.Rate == oldRate:
                History.Execute(new SetNodeValueCommand<TargetNode, double>(_nodeService, target, oldRate, newRate,
                    (goal, value) => goal.Rate = value, PlanChangeKind.Content));
                break;
        }
    }

    private async void EditNode(Node node) {
        var ownerWindow = TopLevel.GetTopLevel(this);
        if (_disposed || ownerWindow == null) return;
        if (node is RecipeNode) {
            ChangeRecipe(node);
            return;
        }
        var isSupply = node is SupplyNode;
        var itemId = node is SupplyNode supply ? supply.ItemId : ((TargetNode)node).ItemId;
        var rate = node is SupplyNode supplyNode ? supplyNode.MaximumRate : ((TargetNode)node).Rate;
        var isConnected = _nodeConnectionService.Connections
            .Any(connection => connection.InputNode == node || connection.OutputNode == node);
        var model = new BoundaryEditorViewModel(_recipes, isSupply, itemId, rate, _settingsService.ShowItemNames,
            lockItem: isConnected);
        var edit = await DialogService.Show<BoundaryEdit?>(this,
            new BoundaryEditorDialog(isSupply ? "Edit external supply" : "Edit production goal", model));
        if (edit == null || _disposed || !ReferenceEquals(ownerWindow, TopLevel.GetTopLevel(this))
            || !_nodeService.Nodes.Contains(node)) return;
        var itemChanged = itemId != edit.ItemId;
        var newRate = edit.RatePerSecond;
        if (node is SupplyNode currentSupply) {
            if (!itemChanged && currentSupply.MaximumRate == newRate) return;
        } else if (newRate is not { } || (!itemChanged && ((TargetNode)node).Rate == newRate)) {
            return;
        }
        NodeDefinitionCommand.Record(History, _nodeService, _nodeConnectionService, _recipes, node, () => {
            if (node is SupplyNode editedSupply) {
                editedSupply.ChangeItem(edit.ItemId);
                editedSupply.MaximumRate = newRate;
            } else {
                var target = (TargetNode)node;
                target.ChangeItem(edit.ItemId);
                target.Rate = newRate.GetValueOrDefault();
            }
            if (itemChanged) {
                foreach (var connection in _nodeConnectionService.Connections
                    .Where(connection => connection.InputNode == node || connection.OutputNode == node).ToList()) {
                    _nodeConnectionService.RemoveConnection(connection);
                }
                _recipes.Resolve(node);
            }
        });
        RefreshNodeView(node);
        MarkDirty();
    }

    private async void AddBoundary(bool isSupply, IPort? source = null, Point? position = null) {
        var ownerWindow = TopLevel.GetTopLevel(this);
        if (_disposed || ownerWindow == null) return;
        var itemId = (source as NodePort)?.ItemId;
        var model = new BoundaryEditorViewModel(_recipes, isSupply, itemId,
            showItemNames: _settingsService.ShowItemNames, lockItem: source != null);
        var edit = await DialogService.Show<BoundaryEdit?>(this,
            new BoundaryEditorDialog(isSupply ? "Add external supply" : "Add production goal", model));
        if (edit == null || _disposed || !ReferenceEquals(ownerWindow, TopLevel.GetTopLevel(this))) return;
        Node node;
        if (isSupply) node = new SupplyNode(edit.ItemId, default) { MaximumRate = edit.RatePerSecond };
        else if (edit.RatePerSecond is { } targetRate) node = new TargetNode(edit.ItemId, targetRate, default);
        else return;
        ApplyNodeDefaults(node);
        _recipes.Resolve(node);
        var point = position ?? NodeViewport.ScreenToWorld(new Point(NodeViewport.Bounds.Width / 2, NodeViewport.Bounds.Height / 2));
        if (source != null) {
            var owner = source is IInputPort input
                ? _nodeService.GetNodeFromPort(input)
                : _nodeService.GetNodeFromPort((IOutputPort)source);
            if (owner is not RecipeNode || source is not NodePort sourcePort || sourcePort.ItemId != edit.ItemId) return;
            var outputNode = isSupply ? node : owner;
            var inputNode = isSupply ? owner : node;
            if (!BoundaryConnections.CanAdd(outputNode, inputNode)) return;
            var port = isSupply ? node.OutputPorts.Cast<IPort>().Single() : node.InputPorts.Single();
            if (position == null && GetPortPosition(source) is { } anchor) {
                point = new Point(anchor.X + (isSupply ? -240 : 240), anchor.Y);
            }
            node.Position = GetAnchoredNodePosition(point, NodeLayout.GetPortAnchorOffset(node, port));
            using var batch = History.BeginBatch();
            History.Execute(new AddNodeCommand(_nodeService, node));
            UpdateConnection(
                isSupply ? node.OutputPorts[0] : (IOutputPort)source,
                isSupply ? (IInputPort)source : node.InputPorts[0]);
        } else {
            var size = NodeLayout.GetSize(node);
            node.Position = ApplyGridSnapping(new Position(point.X - size.Width / 2, point.Y - size.Height / 2));
            History.Execute(new AddNodeCommand(_nodeService, node));
        }
    }
}
