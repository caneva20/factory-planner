using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Sessions;

public enum PlanSessionState {
    Saved,
    Dirty,
    Draft
}

/// <summary>What a dirty mark changed in the plan. Layout only changes editor geometry (positions,
/// orientation, groups); content changes what the calculation reads from nodes and connections.</summary>
public enum PlanChangeKind {
    Layout,
    Content
}

public sealed class PlanSession {
    private Plan? _lastSavedPlan;

    public event Action<PlanChangeKind>? ContentChanged;
    public event Action? ContentReplaced;

    public Plan Plan { get; }
    public PlanSessionState State { get; private set; }
    public PlanViewportState Viewport { get; internal set; }
    public EditorSelectionService SelectionService { get; private set; }
    public NodeGroupService GroupService { get; private set; }
    public UndoHistory History { get; } = new();

    public bool IsDraft => State == PlanSessionState.Draft;
    public bool IsDirty => State == PlanSessionState.Dirty;

    internal PlanSession(Plan plan, PlanViewportState viewport, bool isDraft) {
        Plan = plan;
        Viewport = viewport;
        State = isDraft ? PlanSessionState.Draft : PlanSessionState.Saved;
        _lastSavedPlan = isDraft ? null : Clone(plan);
        SelectionService = new EditorSelectionService();
        GroupService = new NodeGroupService(plan.Groups);
        SubscribeToContentChanges();
    }

    public void MarkDirty() => MarkDirty(PlanChangeKind.Content);

    public void MarkDirty(PlanChangeKind change) {
        MarkDirtyStateOnly();
        ContentChanged?.Invoke(change);
    }

    /// <summary>Lands the dirty state without broadcasting <see cref="ContentChanged"/>. Callers that
    /// coalesce many changes deliver one broadcast themselves when the batching ends.</summary>
    public void MarkDirtyStateOnly() {
        if (!IsDraft) {
            State = PlanSessionState.Dirty;
        }
    }

    public bool Undo() => Replay(History.Undo());

    public bool Redo() => Replay(History.Redo());

    /// <summary>A replay returns the plan to the saved state when it lands on the saved position,
    /// and marks it dirty otherwise. Drafts have no saved state and stay drafts.</summary>
    private bool Replay(IUndoableCommand? command) {
        if (command == null) {
            return false;
        }

        if (!IsDraft) {
            State = History.IsAtSavedPoint ? PlanSessionState.Saved : PlanSessionState.Dirty;
        }

        ContentChanged?.Invoke(command.Change);

        return true;
    }

    internal Plan CreateRenamedSavedPlan(string name) {
        var renamed = Clone(_lastSavedPlan ?? throw new InvalidOperationException("A draft has no saved content."));
        renamed.Rename(name);

        return renamed;
    }

    internal void AcceptRename(string name, Plan? renamedSavedPlan) {
        Plan.Rename(name);

        if (renamedSavedPlan != null) {
            _lastSavedPlan = renamedSavedPlan;
        }
    }

    internal void AcceptSave() {
        _lastSavedPlan = Clone(Plan);
        State = PlanSessionState.Saved;
        History.MarkSaved();
    }

    internal Plan CreateSavedPlanWithIcon(PlanIcon icon) {
        var saved = Clone(_lastSavedPlan ?? throw new InvalidOperationException("A draft has no saved content."));
        saved.ChangeIcon(icon);
        return saved;
    }

    internal void AcceptIcon(PlanIcon icon, Plan? savedPlan) {
        Plan.ChangeIcon(icon);
        if (savedPlan != null) {
            _lastSavedPlan = savedPlan;
        }
    }

    internal void DiscardChanges() {
        var savedPlan = Clone(_lastSavedPlan ?? throw new InvalidOperationException("A draft has no saved content."));

        Plan.Rename(savedPlan.Name);
        Plan.ChangeIcon(savedPlan.Icon);
        Plan.Settings = savedPlan.Settings;
        Plan.Nodes.Clear();
        Plan.Nodes.AddRange(savedPlan.Nodes);
        Plan.Connections.Clear();
        Plan.Connections.AddRange(savedPlan.Connections);
        Plan.Groups.Clear();
        Plan.Groups.AddRange(savedPlan.Groups);

        State = PlanSessionState.Saved;
        History.Clear();
        UnsubscribeFromContentChanges();
        SelectionService = new EditorSelectionService();
        GroupService = new NodeGroupService(Plan.Groups);
        SubscribeToContentChanges();
        ContentReplaced?.Invoke();
        ContentChanged?.Invoke(PlanChangeKind.Content);
    }

    private void SubscribeToContentChanges() {
        GroupService.GroupAdded += OnGroupChanged;
        GroupService.GroupChanged += OnGroupChanged;
        GroupService.GroupRemoved += OnGroupChanged;
    }

    private void UnsubscribeFromContentChanges() {
        GroupService.GroupAdded -= OnGroupChanged;
        GroupService.GroupChanged -= OnGroupChanged;
        GroupService.GroupRemoved -= OnGroupChanged;
    }

    private void OnGroupChanged(NodeGroup _) {
        // Group membership, color and name never enter the calculation snapshot.
        MarkDirty(PlanChangeKind.Layout);
    }

    private static Plan Clone(Plan plan) {
        return PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));
    }
}
