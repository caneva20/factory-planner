using FactoryPlanner.Persistence;

namespace FactoryPlanner.Sessions;

public abstract class WorkspacePlanEntry {
    public Guid PlanId { get; }
    public abstract PlanViewportState Viewport { get; }

    protected WorkspacePlanEntry(Guid planId) {
        PlanId = planId;
    }
}

public sealed class AvailablePlanEntry : WorkspacePlanEntry {
    public PlanSession Session { get; }
    public override PlanViewportState Viewport => Session.Viewport;

    public AvailablePlanEntry(PlanSession session) : base(session.Plan.Id) {
        Session = session;
    }
}

public sealed class UnavailablePlanEntry : WorkspacePlanEntry {
    public string Reason { get; internal set; }
    public override PlanViewportState Viewport { get; }

    public UnavailablePlanEntry(Guid planId, string reason, PlanViewportState viewport) : base(planId) {
        Reason = reason;
        Viewport = viewport;
    }
}
