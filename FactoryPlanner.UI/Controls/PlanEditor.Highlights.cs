using FactoryPlanner.Abstractions;
using FactoryPlanner.Models;
using System.Collections.Generic;
using System.Linq;

namespace FactoryPlanner.UI.Controls;

public partial class PlanEditor {
    private IPort? _hoveredPort;
    private HashSet<IPort> _highlightedPorts = [];

    private void HandlePortHover(IPort port, bool isHovered) {
        SetPortTarget(port, isHovered);

        if (isHovered) {
            _hoveredPort = port;
        } else if (_hoveredPort == port) {
            _hoveredPort = null;
        }

        RefreshHighlights();
    }

    private void RefreshHighlights() {
        if (_isStagedLoading) return;

        var hovered = _isDrawingConnection ? null : _hoveredPort;
        var selectedNodes = _selectionService.SelectedNodes.ToHashSet();
        var highlighted = _paths.Keys
            .Where(connection => selectedNodes.Contains(connection.InputNode)
                || selectedNodes.Contains(connection.OutputNode)
                || hovered != null && (connection.InputPort == hovered || connection.OutputPort == hovered))
            .ToHashSet();
        var ports = highlighted.SelectMany(connection => new IPort[] { connection.InputPort, connection.OutputPort }).ToHashSet();

        foreach (var (connection, path) in _paths) {
            path.SetHighlighted(highlighted.Contains(connection));
        }

        foreach (var port in _highlightedPorts.Union(ports)) {
            foreach (var view in _nodeViews.Values) {
                view.SetPortHighlighted(port, ports.Contains(port));
            }
        }

        _highlightedPorts = ports;
    }
}
