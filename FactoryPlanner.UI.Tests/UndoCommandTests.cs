using FactoryPlanner.Models;
using FactoryPlanner.Models.Ports;
using FactoryPlanner.Services;
using FactoryPlanner.Sessions;
using FactoryPlanner.UI.Commands;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class UndoCommandTests {
    [Fact]
    public void RemovingNodesCascadesAndUndoRestoresEverythingInPlace() {
        var editor = new Editor(4);
        var (a, b, c, d) = (editor.Nodes[0], editor.Nodes[1], editor.Nodes[2], editor.Nodes[3]);
        var ab = editor.Connect(a, b);
        var bc = editor.Connect(b, c);
        var cd = editor.Connect(c, d);
        var abGroup = editor.Groups.CreateGroup([a, b])!;
        var cGroup = editor.Groups.CreateGroup([c])!;
        var groupsBefore = editor.Groups.CaptureState();
        var command = new RemoveNodesCommand(editor.NodeService, editor.Connections, editor.Groups, [b, c]);

        command.Execute();

        Assert.Equal([a, d], editor.Nodes);
        Assert.Empty(editor.ConnectionList);
        Assert.Equal([abGroup], editor.Groups.Groups);
        Assert.Equal([a], abGroup.Nodes);

        command.Undo();

        Assert.Equal([a, b, c, d], editor.Nodes);
        Assert.Equal([ab, bc, cd], editor.ConnectionList);
        Assert.Equal(groupsBefore, editor.Groups.CaptureState());
        Assert.Equal([abGroup, cGroup], editor.Groups.Groups);
        Assert.Same(abGroup, editor.Groups.GetGroup(b));

        command.Execute();

        Assert.Equal([a, d], editor.Nodes);
        Assert.Equal([abGroup], editor.Groups.Groups);
    }

    [Fact]
    public void RemoveNodesIgnoresNodesThatAreNotInThePlan() {
        var editor = new Editor(2);
        var outsider = Editor.Recipe();

        var command = new RemoveNodesCommand(editor.NodeService, editor.Connections, editor.Groups, [outsider]);

        Assert.True(command.IsEmpty);
        Assert.False(new RemoveNodesCommand(
            editor.NodeService, editor.Connections, editor.Groups, [editor.Nodes[0], outsider]).IsEmpty);
    }

    [Fact]
    public void UndoingAnAddedNodeRemovesItAndRedoAppendsIt() {
        var editor = new Editor(1);
        var added = Editor.Recipe();
        var command = new AddNodeCommand(editor.NodeService, added);

        command.Execute();
        Assert.Equal([editor.Nodes[0], added], editor.Nodes);
        command.Undo();
        Assert.Equal([editor.Nodes[0]], editor.Nodes);
        command.Execute();
        Assert.Equal(2, editor.Nodes.Count);
    }

    [Fact]
    public void ConnectionCommandsRestoreListPosition() {
        var editor = new Editor(3);
        var first = editor.Connect(editor.Nodes[0], editor.Nodes[1]);
        var second = editor.Connect(editor.Nodes[1], editor.Nodes[2]);
        var third = editor.Connect(editor.Nodes[0], editor.Nodes[2]);
        var remove = new RemoveConnectionCommand(editor.Connections, second);

        remove.Execute();
        Assert.Equal([first, third], editor.ConnectionList);
        remove.Undo();
        Assert.Equal([first, second, third], editor.ConnectionList);

        var added = new NodeConnection(editor.Nodes[2], 0, editor.Nodes[0], 0);
        var add = new AddConnectionCommand(editor.Connections, added);
        add.Execute();
        Assert.Equal(added, editor.ConnectionList[^1]);
        add.Undo();
        Assert.DoesNotContain(added, editor.ConnectionList);
    }

    [Fact]
    public void RedoingAnInvalidConnectionThrowsInsteadOfSilentlyFailing() {
        var editor = new Editor(2);
        var duplicate = new NodeConnection(editor.Nodes[0], 0, editor.Nodes[1], 0);
        editor.Connect(editor.Nodes[0], editor.Nodes[1]);

        Assert.Throws<InvalidOperationException>(() =>
            new AddConnectionCommand(editor.Connections, duplicate).Execute());
    }

    [Fact]
    public void WaypointCommandSwapsListsAndNotifies() {
        var editor = new Editor(2);
        var connection = editor.Connect(editor.Nodes[0], editor.Nodes[1]);
        var original = new Position(1, 1);
        connection.Waypoints.Add(original);
        var notified = new List<NodeConnection>();
        editor.Connections.OnConnectionChanged += notified.Add;
        var command = new SetWaypointsCommand(editor.Connections, connection, [original], [new Position(5, 5), new Position(6, 6)]);

        command.Execute();
        Assert.Equal([new Position(5, 5), new Position(6, 6)], connection.Waypoints);
        command.Undo();

        Assert.Equal([original], connection.Waypoints);
        Assert.Equal([connection, connection], notified);
        Assert.Equal(PlanChangeKind.Layout, command.Change);
    }

    [Fact]
    public void ValueCommandsSetBothDirectionsAndNotify() {
        var editor = new Editor(1);
        var recipe = (RecipeNode)editor.Nodes[0];
        var notified = new List<Node>();
        editor.NodeService.OnNodeChanged += notified.Add;

        var move = NodeValueCommands.Move(editor.NodeService, recipe, new Position(0, 0), new Position(40, 50));
        move.Execute();
        Assert.Equal(new Position(40, 50), recipe.Position);
        move.Undo();
        Assert.Equal(new Position(0, 0), recipe.Position);

        var rotate = NodeValueCommands.Rotate(editor.NodeService, recipe, NodeOrientation.Horizontal, NodeOrientation.Vertical);
        rotate.Execute();
        Assert.Equal(NodeOrientation.Vertical, recipe.Orientation);

        var count = NodeValueCommands.SetMachineCount(editor.NodeService, recipe, 1m, 2.5m);
        count.Execute();
        Assert.Equal(2.5m, recipe.MachineCount);
        count.Undo();
        Assert.Equal(1m, recipe.MachineCount);

        Assert.Equal(PlanChangeKind.Layout, move.Change);
        Assert.Equal(PlanChangeKind.Layout, rotate.Change);
        Assert.Equal(PlanChangeKind.Content, count.Change);
        Assert.Equal(5, notified.Count);
    }

    [Fact]
    public void GroupEditsRecordOneStepAndRestoreGroupsNamesAndColors() {
        var editor = new Editor(3);
        var history = new UndoHistory();
        var (a, b, c) = (editor.Nodes[0], editor.Nodes[1], editor.Nodes[2]);
        NodeGroup? group = null;

        GroupStateCommand.Record(history, editor.Groups, () => group = editor.Groups.CreateGroup([a, b]));
        var name = group!.Name;
        var color = group.Color;
        GroupStateCommand.Record(history, editor.Groups, () => editor.Groups.RenameGroup(group, "Smelting"));
        GroupStateCommand.Record(history, editor.Groups, () => editor.Groups.AddToGroup(group, [c]));

        history.Undo();
        Assert.Equal([a, b], group.Nodes);
        Assert.Null(editor.Groups.GetGroup(c));
        history.Undo();
        Assert.Equal(name, group.Name);
        history.Undo();
        Assert.Empty(editor.Groups.Groups);
        history.Redo();
        Assert.Same(group, Assert.Single(editor.Groups.Groups));
        Assert.Equal(color, group.Color);
        Assert.Same(group, editor.Groups.GetGroup(a));
    }

    [Fact]
    public void GroupEditThatChangesNothingRecordsNothing() {
        var editor = new Editor(2);
        var history = new UndoHistory();

        GroupStateCommand.Record(history, editor.Groups, () => editor.Groups.RemoveFromGroups(editor.Nodes));

        Assert.False(history.CanUndo);
    }

    [Fact]
    public void RestoringGroupsRaisesAddedChangedAndRemovedEvents() {
        var editor = new Editor(3);
        var (a, b, c) = (editor.Nodes[0], editor.Nodes[1], editor.Nodes[2]);
        var kept = editor.Groups.CreateGroup([a, b])!;
        var gone = editor.Groups.CreateGroup([c])!;
        var before = editor.Groups.CaptureState();
        editor.Groups.RemoveFromGroups([b, c]);
        var events = new List<string>();
        editor.Groups.GroupAdded += group => events.Add($"added {group.Name}");
        editor.Groups.GroupChanged += group => events.Add($"changed {group.Name}");
        editor.Groups.GroupRemoved += group => events.Add($"removed {group.Name}");

        editor.Groups.RestoreState(before);

        Assert.Equal([$"added {gone.Name}", $"changed {kept.Name}"], events);
    }

    [Fact]
    public void BatchedCommandsUndoAsOneStepWithTheStrongestChangeKind() {
        var editor = new Editor(2);
        var history = new UndoHistory();
        var (a, b) = (editor.Nodes[0], editor.Nodes[1]);
        var connection = new NodeConnection(a, 0, b, 0);

        using (history.BeginBatch()) {
            history.Execute(new AddConnectionCommand(editor.Connections, connection));
            history.Execute(NodeValueCommands.Move(editor.NodeService, a, default, new Position(9, 9)));
        }

        Assert.True(history.Undo()!.Change == PlanChangeKind.Content);
        Assert.Empty(editor.ConnectionList);
        Assert.Equal(default, a.Position);
        Assert.False(history.CanUndo);
    }

    private sealed class Editor {
        private readonly Plan _plan = new(Guid.NewGuid(), "Plan", new GameReference("game", "1", "standard"));

        public NodeService NodeService { get; }
        public NodeConnectionService Connections { get; }
        public NodeGroupService Groups { get; }
        public IReadOnlyList<Node> Nodes => _plan.Nodes;
        public IReadOnlyList<NodeConnection> ConnectionList => _plan.Connections;

        public Editor(int nodeCount) {
            for (var i = 0; i < nodeCount; i++) {
                _plan.Nodes.Add(Recipe());
            }

            NodeService = new NodeService { Nodes = _plan.Nodes };
            Connections = new NodeConnectionService(NodeService) { Connections = _plan.Connections };
            Groups = new NodeGroupService(_plan.Groups);
        }

        public NodeConnection Connect(Node output, Node input) {
            var connection = new NodeConnection(output, 0, input, 0);
            Assert.True(Connections.AddConnection(connection));

            return connection;
        }

        public static RecipeNode Recipe() {
            var node = new RecipeNode("machine", "recipe", default);
            node.InputPorts.Add(new InputPort("Ore") { ItemId = "ore" });
            node.OutputPorts.Add(new OutputPort("Ore") { ItemId = "ore" });

            return node;
        }
    }
}
