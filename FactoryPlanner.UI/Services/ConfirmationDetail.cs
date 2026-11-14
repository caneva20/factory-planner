using System.Collections.Generic;

namespace FactoryPlanner.UI.Services;

/// <param name="Caution">Shown after <paramref name="Value"/> in the warning color.</param>
public sealed record ConfirmationFact(string Label, string Value, string Caution = "", bool IsMuted = false) {
    public string CautionText => Value.Length > 0 && Caution.Length > 0 ? $" · {Caution}" : Caution;
}

public sealed record ConfirmationDetail {
    public string Note { get; init; } = "";
    public bool IsCaution { get; init; }
    public IReadOnlyList<ConfirmationFact> Facts { get; init; } = [];
}
