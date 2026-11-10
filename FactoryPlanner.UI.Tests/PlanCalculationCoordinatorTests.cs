using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using FactoryPlanner.Calculation;
using FactoryPlanner.Models;
using FactoryPlanner.Persistence;
using FactoryPlanner.Sessions;
using FactoryPlanner.Tests.Support;
using FactoryPlanner.UI.Services;

namespace FactoryPlanner.UI.Tests;

public sealed class PlanCalculationCoordinatorTests : IDisposable {
    private readonly string _path = Path.Combine(Path.GetTempPath(), "fp-calculation-" + Guid.NewGuid());

    [AvaloniaFact]
    public async Task RepeatedEditsCoalesceToLatestSettingsAndKeepFeedback() {
        var workspace = CreateWorkspace();
        var session = workspace.CreateDraft("Production");
        using var release = new ManualResetEventSlim();
        var entered = Signal();
        var calls = 0;
        var service = new TestService(input => {
            if (Interlocked.Increment(ref calls) == 1) {
                entered.SetResult();
                Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            }
            return Result(input.Mode == PlanningMode.TargetDriven
                ? PlanCalculationStatus.Optimal : PlanCalculationStatus.Feasible);
        });
        using var coordinator = new PlanCalculationCoordinator(session, service, new PlanCalculationExecutor());
        var published = new List<PlanCalculationFeedback?>();
        var completed = new TaskCompletionSource<PlanCalculationFeedback>();
        coordinator.FeedbackChanged += feedback => {
            published.Add(feedback);
            if (feedback != null) completed.TrySetResult(feedback);
        };
        try {
            coordinator.Invalidate();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            workspace.UpdatePlanSettings(session.Plan.Id, new PlanSettings {
                Mode = PlanningMode.CapacityDriven, Objective = PlanningObjective.MaximizeTargetOutput
            });
            session.MarkDirty();
            session.MarkDirty();
            release.Set();

            var feedback = await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(PlanCalculationStatus.Feasible, feedback.Status);
            Assert.Equal(2, calls);
            Assert.Equal(2, service.Captures);
            Assert.Equal(1, published.Count);
            Assert.Same(feedback, Assert.Single(published));
        } finally {
            release.Set();
        }
    }

    [AvaloniaFact]
    public async Task QueuedInvalidationsCaptureOnlyOnce() {
        var session = CreateWorkspace().CreateDraft("Production");
        var service = new TestService(_ => Result());
        using var coordinator = new PlanCalculationCoordinator(session, service, new PlanCalculationExecutor());
        var completed = Signal();
        coordinator.FeedbackChanged += feedback => { if (feedback != null) completed.TrySetResult(); };

        coordinator.Invalidate();
        session.MarkDirty();
        session.MarkDirty();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, service.Captures);
    }

    [AvaloniaFact]
    public async Task LayoutChangesDoNotRecalculate() {
        var session = CreateWorkspace().CreateDraft("Production");
        var service = new TestService(_ => Result());
        using var coordinator = new PlanCalculationCoordinator(session, service, new PlanCalculationExecutor());
        var completed = Signal();
        coordinator.FeedbackChanged += feedback => { if (feedback != null) completed.TrySetResult(); };

        coordinator.Invalidate();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(1, service.Captures);

        for (var index = 0; index < 5; index++) session.MarkDirty(PlanChangeKind.Layout);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, service.Captures);

        completed = Signal();
        session.MarkDirty();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(2, service.Captures);
    }

    [AvaloniaFact]
    public async Task DisposedEditorRetainsExecutionSlotUntilItsSolveReturns() {
        var workspace = CreateWorkspace();
        using var release = new ManualResetEventSlim();
        var entered = Signal();
        var firstService = new TestService(_ => {
            entered.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            return Result();
        });
        var executor = new PlanCalculationExecutor();
        using var first = new PlanCalculationCoordinator(workspace.CreateDraft("First"), firstService, executor);
        var obsoleteResults = 0;
        first.FeedbackChanged += feedback => { if (feedback != null) obsoleteResults++; };
        var secondService = new TestService(_ => Result());
        using var second = new PlanCalculationCoordinator(workspace.CreateDraft("Second"), secondService, executor);
        var completed = Signal();
        second.FeedbackChanged += feedback => { if (feedback != null) completed.TrySetResult(); };
        try {
            first.Invalidate();
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            first.Dispose();
            second.Invalidate();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, secondService.Captures);
            release.Set();
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Equal(0, obsoleteResults);
            Assert.Equal(1, secondService.Captures);
        } finally {
            release.Set();
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExceptionsPublishFailureAndAllowTheNextCalculation(bool failCapture) {
        var session = CreateWorkspace().CreateDraft("Production");
        var fail = true;
        var service = new TestService(_ => {
            if (fail) throw new InvalidOperationException("Solver failed");
            return Result();
        }) { FailCapture = failCapture };
        using var coordinator = new PlanCalculationCoordinator(session, service, new PlanCalculationExecutor());
        var completed = new TaskCompletionSource<PlanCalculationFeedback>();
        coordinator.FeedbackChanged += feedback => { if (feedback != null) completed.TrySetResult(feedback); };

        coordinator.Invalidate();
        var failed = await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(PlanCalculationStatus.Failed, failed.Status);
        Assert.Equal(PlanDiagnosticCodes.CalculationFailed, Assert.Single(failed.Diagnostics).Code);

        fail = false;
        service.FailCapture = false;
        completed = new TaskCompletionSource<PlanCalculationFeedback>();
        session.MarkDirty();
        var recovered = await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(PlanCalculationStatus.Optimal, recovered.Status);
    }

    [AvaloniaFact]
    public void DisposingBeforeScheduledStartPreventsCapture() {
        var session = CreateWorkspace().CreateDraft("Production");
        var service = new TestService(_ => Result());
        using var coordinator = new PlanCalculationCoordinator(session, service, new PlanCalculationExecutor());
        coordinator.Invalidate();
        coordinator.Dispose();
        session.MarkDirty();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, service.Captures);
    }

    private WorkspaceSession CreateWorkspace() {
        var game = new GameReference("sample-game", "1.0", "standard");
        var workspace = new FactoryWorkspace(Guid.NewGuid(), "Factory", game);
        var repository = new WorkspaceRepository(_path);
        repository.SaveTestManifest(workspace, null, []);
        return WorkspaceSession.Open(repository);
    }

    private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static PlanCalculationFeedback Result(PlanCalculationStatus status = PlanCalculationStatus.Optimal) =>
        new(status, new Dictionary<Guid, decimal>(), []);

    private sealed record Input(PlanningMode Mode) : IPlanCalculationInput;

    private sealed class TestService(Func<Input, PlanCalculationFeedback> calculate) : IPlanCalculationService {
        public int Captures { get; private set; }
        public bool FailCapture { get; set; }

        public IPlanCalculationInput Capture(Plan plan) {
            Dispatcher.UIThread.VerifyAccess();
            Captures++;
            if (FailCapture) throw new InvalidOperationException("Capture failed");
            return new Input(plan.Settings.Mode);
        }

        public PlanCalculationFeedback Calculate(IPlanCalculationInput input) {
            Assert.False(Dispatcher.UIThread.CheckAccess());
            return calculate((Input)input);
        }
    }

    public void Dispose() {
        if (Directory.Exists(_path)) Directory.Delete(_path, true);
    }
}
