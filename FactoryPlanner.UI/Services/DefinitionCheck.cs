namespace FactoryPlanner.UI.Services;

public enum DefinitionCheckState {
    Unchecked,
    Checking,
    Current,
    Available,
    Offline
}

public readonly record struct DefinitionCheck(DefinitionCheckState State, int? LatestRevision = null);
