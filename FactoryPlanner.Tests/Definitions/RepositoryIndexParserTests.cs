using System.Security.Cryptography;
using System.Text;
using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class RepositoryIndexParserTests {
    private const string DefinitionJson = """
        {"schemaVersion":1,"revision":3,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"second",
        "items":[{"id":"a","name":"A"}],"machines":[{"id":"m","name":"M"}],
        "recipes":[{"id":"r","name":"R","machineIds":["m"],"duration":1,"inputs":[],"outputs":[{"itemId":"a","amount":1}]}]}
        """;

    private static string Index(string sha, string min = "", int revision = 3, string gameId = "g") {
        var minimum = min.Length > 0 ? $",\"minAppVersion\":\"{min}\"" : "";

        return $$$"""
            {"schemaVersion":1,"id":"repo","name":"Repo","games":[{"id":"{{{gameId}}}","name":"G","versions":[{"id":"1","name":"1","variants":[
            {"id":"v","name":"V","definition":{"url":"g.json","revision":{{{revision}}},"sha256":"{{{sha}}}"{{{minimum}}}}}]}]}]}
            """;
    }

    private static string Hash(string content) {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static GameDefinitionDocument Load(string index) {
        var document = RepositoryIndexParser.Parse(index);
        var game = document.Games[0];
        var version = game.Versions[0];

        return RepositoryIndexParser.ParseDefinition(
            game, version, version.Variants[0], Encoding.UTF8.GetBytes(DefinitionJson));
    }

    [Fact]
    public void ParsesValidFixture() {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (!Directory.Exists(Path.Combine(directory.FullName, "docs", "schemas"))) {
            directory = directory.Parent!;
        }

        var json = File.ReadAllText(Path.Combine(directory.FullName, "docs", "schemas", "fixtures", "valid", "index.json"));

        Assert.Equal("official", RepositoryIndexParser.Parse(json).Id);
    }

    [Fact]
    public void RejectsMalformedHash() {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index("ABC")));
    }

    [Fact]
    public void RejectsDuplicateGameIds() {
        var index = Index(Hash(DefinitionJson));
        var game = index[(index.IndexOf("{\"id\":\"g\"", StringComparison.Ordinal))..index.LastIndexOf(']')];
        var duplicated = index.Replace(game, game + "," + game);

        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(duplicated));
    }

    [Fact]
    public void RejectsInvalidMinAppVersion() {
        Assert.Throws<InvalidDataException>(() => RepositoryIndexParser.Parse(Index(Hash(DefinitionJson), min: "x")));
    }

    [Fact]
    public void ReportsVariantSupportAgainstAppVersion() {
        var variant = RepositoryIndexParser.Parse(Index(Hash(DefinitionJson), min: "1.2.0"))
            .Games[0].Versions[0].Variants[0];

        Assert.False(RepositoryIndexParser.IsSupportedBy(variant, new Version(1, 1, 9)));
        Assert.True(RepositoryIndexParser.IsSupportedBy(variant, new Version(1, 2, 0)));
    }

    [Fact]
    public void AcceptsMatchingDefinition() {
        Assert.Equal(3, Load(Index(Hash(DefinitionJson))).Revision);
    }

    [Fact]
    public void RejectsHashMismatch() {
        Assert.Throws<InvalidDataException>(() => Load(Index(new string('0', 64))));
    }

    [Fact]
    public void RejectsRevisionMismatch() {
        Assert.Throws<InvalidDataException>(() => Load(Index(Hash(DefinitionJson), revision: 4)));
    }

    [Fact]
    public void RejectsGameIdentityMismatch() {
        Assert.Throws<InvalidDataException>(() => Load(Index(Hash(DefinitionJson), gameId: "other")));
    }
}
