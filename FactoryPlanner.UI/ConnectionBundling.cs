namespace FactoryPlanner.UI;

/// <summary>How auto-routed wires that leave the same output port are drawn.</summary>
public enum ConnectionBundling {
    /// <summary>Siblings run side by side on parallel tracks.</summary>
    Spread,
    /// <summary>Siblings share one trunk and draw on top of each other.</summary>
    Merge,
    /// <summary>Siblings are routed like unrelated wires.</summary>
    None
}
