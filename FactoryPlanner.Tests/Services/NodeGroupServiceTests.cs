using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Tests.Services;

public sealed class NodeGroupServiceTests {
    [Fact]
    public void ConsecutiveGroupsReceiveDifferentRandomColors() {
        var service = new NodeGroupService();

        var first = service.CreateGroup([new RecipeNode("test-machine", "test-recipe", default) { Label = "First" }]);
        var second = service.CreateGroup([new RecipeNode("test-machine", "test-recipe", default) { Label = "Second" }]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first.Color, second.Color);
    }
}
