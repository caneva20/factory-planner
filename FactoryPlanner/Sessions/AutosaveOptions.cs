namespace FactoryPlanner.Sessions;

public sealed record AutosaveOptions {
    public const int DefaultIntervalMinutes = 2;

    public bool Enabled { get; }
    public int IntervalMinutes { get; }

    public AutosaveOptions(bool enabled = true, int intervalMinutes = DefaultIntervalMinutes) {
        if (intervalMinutes <= 0) {
            throw new ArgumentOutOfRangeException(nameof(intervalMinutes),
                "The autosave interval must be a positive whole number of minutes.");
        }

        Enabled = enabled;
        IntervalMinutes = intervalMinutes;
    }
}
