namespace FactoryPlanner.Calculation;

public sealed class PlanCalculationExecutor {
    public static PlanCalculationExecutor Shared { get; } = new();

    private readonly SemaphoreSlim _slot = new(1, 1);

    public async Task<PlanCalculationFeedback> ExecuteAsync(
        Func<Task<PlanCalculationFeedback>> operation, CancellationToken cancellationToken) {
        await _slot.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            cancellationToken.ThrowIfCancellationRequested();
            return await operation().ConfigureAwait(false);
        } finally {
            _slot.Release();
        }
    }
}
