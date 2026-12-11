using Monitor.Checker;
using Xunit;

namespace Monitor.Tests.Integration;

[Collection("timescale")]
[Trait("Category", "Integration")]
public class MonitorRepositoryTests(TimescaleFixture db)
{
    private readonly MonitorRepository repository = new(db.DataSource);

    private async Task ClearAsync()
    {
        await using var cmd = db.DataSource.CreateCommand("DELETE FROM monitors");
        await cmd.ExecuteNonQueryAsync();
    }

    private static MonitorDefinition Def(string name, int interval = 30) =>
        new() { Name = name, Url = $"https://{name}.example.com", IntervalSeconds = interval };

    [Fact]
    public async Task SeedIfEmpty_InsertsDefinitionsAndListReturnsThem()
    {
        await repository.EnsureSchemaAsync(CancellationToken.None);
        await ClearAsync();

        await repository.SeedIfEmptyAsync(new[] { Def("a", 15), Def("b", 60) }, CancellationToken.None);
        var list = await repository.ListAsync(CancellationToken.None);

        Assert.Equal(2, list.Count);
        Assert.Contains(Def("a", 15), list);
        Assert.Contains(Def("b", 60), list);
    }

    [Fact]
    public async Task SeedIfEmpty_DoesNothing_WhenTableAlreadyHasMonitors()
    {
        await repository.EnsureSchemaAsync(CancellationToken.None);
        await ClearAsync();
        await repository.SeedIfEmptyAsync(new[] { Def("first") }, CancellationToken.None);

        await repository.SeedIfEmptyAsync(new[] { Def("second") }, CancellationToken.None);
        var list = await repository.ListAsync(CancellationToken.None);

        var only = Assert.Single(list);
        Assert.Equal("first", only.Name);
    }

    [Fact]
    public async Task ListAsync_ReturnsEmpty_WhenNoMonitors()
    {
        await repository.EnsureSchemaAsync(CancellationToken.None);
        await ClearAsync();

        Assert.Empty(await repository.ListAsync(CancellationToken.None));
    }
}
