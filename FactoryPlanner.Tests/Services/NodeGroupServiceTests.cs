using FactoryPlanner.Models;
using FactoryPlanner.Services;

namespace FactoryPlanner.Tests.Services;

public sealed class NodeGroupServiceTests {
    [Fact]
    public void ConsecutiveGroupsReceiveDifferentRandomColors() {
        var service = new NodeGroupService();

        var first = service.CreateGroup([new Node("First", default)]);
        var second = service.CreateGroup([new Node("Second", default)]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotEqual(first.Color, second.Color);
    }
}
