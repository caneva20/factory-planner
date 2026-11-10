using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Services;

namespace FactoryPlanner.Sessions;

public enum PlanSessionState {
    Saved,
    Dirty,
    Draft
}

public sealed class PlanSession {
    private Plan? _lastSavedPlan;

    public event Action? ContentChanged;
    public event Action? ContentReplaced;

    public Plan Plan { get; }
    public PlanSessionState State { get; private set; }
    public PlanViewportState Viewport { get; internal set; }
    public EditorSelectionService SelectionService { get; private set; }
    public NodeGroupService GroupService { get; private set; }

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

    public void MarkDirty() {
        MarkDirtyStateOnly();
        ContentChanged?.Invoke();
    }

    /// <summary>Lands the dirty state without broadcasting <see cref="ContentChanged"/>. Callers that
    /// coalesce many changes deliver one broadcast themselves when the batching ends.</summary>
    public void MarkDirtyStateOnly() {
        if (!IsDraft) {
            State = PlanSessionState.Dirty;
        }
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
    }

    internal void DiscardChanges() {
        var savedPlan = Clone(_lastSavedPlan ?? throw new InvalidOperationException("A draft has no saved content."));

        Plan.Rename(savedPlan.Name);
        Plan.Settings = savedPlan.Settings;
        Plan.Nodes.Clear();
        Plan.Nodes.AddRange(savedPlan.Nodes);
        Plan.Connections.Clear();
        Plan.Connections.AddRange(savedPlan.Connections);
        Plan.Groups.Clear();
        Plan.Groups.AddRange(savedPlan.Groups);

        State = PlanSessionState.Saved;
        UnsubscribeFromContentChanges();
        SelectionService = new EditorSelectionService();
        GroupService = new NodeGroupService(Plan.Groups);
        SubscribeToContentChanges();
        ContentReplaced?.Invoke();
        ContentChanged?.Invoke();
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
        MarkDirty();
    }

    private static Plan Clone(Plan plan) {
        return PlanDocumentSerializer.Deserialize(PlanDocumentSerializer.Serialize(plan));
    }
}
