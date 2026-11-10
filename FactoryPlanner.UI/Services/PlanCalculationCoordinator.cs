using Avalonia.Threading;
using FactoryPlanner.Calculation;
using FactoryPlanner.Sessions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace FactoryPlanner.UI.Services;

public sealed class PlanCalculationCoordinator : IDisposable {
    private readonly PlanSession _session;
    private readonly IPlanCalculationService _service;
    private readonly PlanCalculationExecutor _executor;
    private readonly CancellationTokenSource _lifetime = new();
    private long _revision;
    private bool _running;
    private bool _scheduled;
    private bool _disposed;

    public event Action<PlanCalculationFeedback?>? FeedbackChanged;

    public PlanCalculationCoordinator(PlanSession session, IPlanCalculationService service,
        PlanCalculationExecutor executor) {
        _session = session;
        _service = service;
        _executor = executor;
        _session.ContentChanged += OnSessionContentChanged;
    }

    private void OnSessionContentChanged(PlanChangeKind change) {
        // Layout changes (positions, orientation, groups) cannot alter the solve, so they keep the
        // displayed feedback and the running calculation untouched.
        if (change == PlanChangeKind.Layout) return;
        Invalidate();
    }

    public void Invalidate() {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed) return;
        _revision++;
        if (_running || _scheduled) return;
        _scheduled = true;
        Dispatcher.UIThread.Post(() => {
            _scheduled = false;
            if (!_disposed) Start();
        });
    }

    private void Start() {
        _running = true;
        _ = CalculateAsync();
    }

    private async Task CalculateAsync() {
        var revision = _revision;
        PlanCalculationFeedback? feedback = null;
        try {
            feedback = await _executor.ExecuteAsync(async () => {
                var input = await Dispatcher.UIThread.InvokeAsync(() => {
                    _lifetime.Token.ThrowIfCancellationRequested();
                    revision = _revision;
                    return _service.Capture(_session.Plan);
                });
                return await Task.Run(() => _service.Calculate(input)).ConfigureAwait(false);
            }, _lifetime.Token).ConfigureAwait(false);
        } catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) {
            // Synchronous solver work retains the shared slot until it returns.
        } catch (Exception) {
            feedback = PlanCalculationFeedback.Failure();
        }

        await Dispatcher.UIThread.InvokeAsync(() => {
            _running = false;
            if (_disposed) return;
            if (revision == _revision) FeedbackChanged?.Invoke(feedback);
            else Start();
        });
    }

    public void Dispose() {
        Dispatcher.UIThread.VerifyAccess();
        if (_disposed) return;
        _disposed = true;
        _revision++;
        _session.ContentChanged -= OnSessionContentChanged;
        _lifetime.Cancel();
        FeedbackChanged = null;
    }
}
