namespace FactoryPlanner.UI;

internal static class DefaultRepository {
    /// <summary>The index every install reads. The reserved <c>.invalid</c> domain never resolves until a real repository is published.</summary>
    public const string IndexLocation = "https://definitions.factory-planner.invalid/index.json";
}
