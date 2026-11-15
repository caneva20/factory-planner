using System.Net;
using System.Security.Cryptography;
using System.Text;
using FactoryPlanner.Definitions;

namespace FactoryPlanner.Tests.Definitions;

public sealed class DefinitionRepositoryClientTests : IDisposable {
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0];
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>";

    private readonly string _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly string _cacheDirectory;

    public DefinitionRepositoryClientTests() {
        _cacheDirectory = Path.Combine(_root, "cache");
        Directory.CreateDirectory(Path.Combine(_root, "repo", "icons"));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string DefinitionJson(string? icon = null) => $$"""
        {"schemaVersion":1,"revision":1,"game":{"id":"g","version":"1","variant":"v"},"rateUnit":"minute",
        "items":[{"id":"a","name":"A"{{(icon is null ? "" : $",\"icon\":\"{icon}\"")}}}],"machines":[{"id":"m","name":"M"}],
        "recipes":[{"id":"r","name":"R","machineIds":["m"],"duration":1,"inputs":[],"outputs":[{"itemId":"a","amount":1}]}]}
        """;

    private static string IndexJson(byte[] definition) => $$$"""
        {"schemaVersion":1,"id":"repo","name":"Repo","games":[{"id":"g","name":"G","versions":[{"id":"1","name":"1","variants":[
        {"id":"v","name":"V","definition":{"url":"g.json","revision":1,"sha256":"{{{Convert.ToHexStringLower(SHA256.HashData(definition))}}}"}}]}]}]}
        """;

    private string Write(string name, byte[] content) {
        var path = Path.Combine(_root, "repo", name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private string WriteRepository(string definition) {
        var bytes = Encoding.UTF8.GetBytes(definition);
        Write("g.json", bytes);
        return Write("index.json", Encoding.UTF8.GetBytes(IndexJson(bytes)));
    }

    private DefinitionRepositoryClient Client(IContentReader? reader = null) {
        var contentReader = reader ?? new ContentReader(new HttpClient());

        return new(contentReader, new FileDefinitionCache(_cacheDirectory), new IconService(contentReader));
    }

    private async Task<DefinitionBundle> LoadAsync(DefinitionRepositoryClient client, string indexPath) {
        var index = await client.LoadIndexAsync(indexPath);
        var game = index.Document.Games[0];
        var version = game.Versions[0];

        return await client.LoadDefinitionAsync(index, game, version, version.Variants[0]);
    }

    [Fact]
    public async Task LoadsDefinitionAndIconsFromLocalPath() {
        Write("icons/a.png", Png);
        var indexPath = WriteRepository(DefinitionJson("icons/a.png"));

        var bundle = await LoadAsync(Client(), indexPath);

        Assert.Equal(IconFormat.Png, bundle.Icons["icons/a.png"].Format);
        Assert.Empty(bundle.SkippedIcons);
    }

    [Fact]
    public async Task LoadsSvgIcon() {
        Write("icons/a.svg", Encoding.UTF8.GetBytes(Svg));
        var indexPath = WriteRepository(DefinitionJson("icons/a.svg"));

        Assert.Equal(IconFormat.Svg, (await LoadAsync(Client(), indexPath)).Icons["icons/a.svg"].Format);
    }

    [Fact]
    public async Task SkipsOversizedMissingAndUnrecognizedIcons() {
        Write("icons/big.png", [.. Png, .. new byte[IconSizeLimit]]);
        Write("icons/text.png", Encoding.UTF8.GetBytes("hello"));
        var indexPath = WriteRepository(DefinitionJson("icons/big.png"));
        var bundle = await LoadAsync(Client(), indexPath);
        Assert.Equal(["icons/big.png"], bundle.SkippedIcons);

        indexPath = WriteRepository(DefinitionJson("icons/missing.png"));
        Assert.Equal(["icons/missing.png"], (await LoadAsync(Client(), indexPath)).SkippedIcons);

        indexPath = WriteRepository(DefinitionJson("icons/text.png"));
        Assert.Equal(["icons/text.png"], (await LoadAsync(Client(), indexPath)).SkippedIcons);
    }

    private const int IconSizeLimit = 64 * 1024;

    [Fact]
    public async Task SkipsIconOutsideRepositoryRoot() {
        File.WriteAllBytes(Path.Combine(_root, "outside.png"), Png);
        var indexPath = WriteRepository(DefinitionJson("../outside.png"));

        Assert.Equal(["../outside.png"], (await LoadAsync(Client(), indexPath)).SkippedIcons);
    }

    [Fact]
    public async Task RejectsDefinitionWithWrongHash() {
        var indexPath = WriteRepository(DefinitionJson());
        Write("g.json", Encoding.UTF8.GetBytes(DefinitionJson() + " "));

        await Assert.ThrowsAsync<InvalidDataException>(() => LoadAsync(Client(), indexPath));
    }

    [Fact]
    public async Task ReportsMissingLocalRepositoryAsUnreachable() {
        await Assert.ThrowsAsync<RepositoryUnreachableException>(
            () => Client().LoadIndexAsync(Path.Combine(_root, "nope", "index.json")));
    }

    [Fact]
    public async Task ReportsHttpFailureAsUnreachable() {
        var client = Client(new ContentReader(new HttpClient(new StubHandler(_ => throw new HttpRequestException()))));

        await Assert.ThrowsAsync<RepositoryUnreachableException>(
            () => client.LoadIndexAsync("https://example.test/index.json"));
    }

    [Fact]
    public async Task ReportsHttpNotFoundAsUnreachable() {
        var client = Client(new ContentReader(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)))));

        await Assert.ThrowsAsync<RepositoryUnreachableException>(
            () => client.LoadIndexAsync("https://example.test/index.json"));
    }

    [Fact]
    public async Task LoadsOverHttpAndResolvesRelativeLocations() {
        var definition = Encoding.UTF8.GetBytes(DefinitionJson("icons/a.png"));
        var index = Encoding.UTF8.GetBytes(IndexJson(definition));
        var requested = new List<string>();
        var client = Client(new ContentReader(new HttpClient(new StubHandler(request => {
            requested.Add(request.RequestUri!.AbsoluteUri);

            return new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new ByteArrayContent(request.RequestUri.AbsolutePath switch {
                    "/r/index.json" => index,
                    "/r/g.json" => definition,
                    _ => Png
                })
            };
        }))));

        var bundle = await LoadAsync(client, "https://example.test/r/index.json");

        Assert.Contains("https://example.test/r/icons/a.png", requested);
        Assert.Single(bundle.Icons);
    }

    [Fact]
    public async Task ServesDefinitionFromCacheWhenOffline() {
        var indexPath = WriteRepository(DefinitionJson());
        var client = Client();
        var index = await client.LoadIndexAsync(indexPath);
        var game = index.Document.Games[0];
        var version = game.Versions[0];
        await client.LoadDefinitionAsync(index, game, version, version.Variants[0]);

        File.Delete(Path.Combine(_root, "repo", "g.json"));
        var bundle = await client.LoadDefinitionAsync(index, game, version, version.Variants[0]);

        Assert.Equal(1, bundle.Definition.Revision);
    }

    [Fact]
    public async Task IgnoresCorruptCacheEntry() {
        var indexPath = WriteRepository(DefinitionJson());
        var index = await Client().LoadIndexAsync(indexPath);
        var variant = index.Document.Games[0].Versions[0].Variants[0];
        Directory.CreateDirectory(_cacheDirectory);
        File.WriteAllText(Path.Combine(_cacheDirectory, $"{variant.Definition.Sha256}.json"), "garbage");

        var bundle = await LoadAsync(Client(), indexPath);

        Assert.Equal(1, bundle.Definition.Revision);
    }

    [Theory]
    [InlineData("../x.json")]
    [InlineData("/x.json")]
    public void RejectsRelativeLocationOutsideRoot(string location) {
        var index = new Uri("file:///repo/index.json");

        Assert.Throws<InvalidDataException>(
            () => LocationResolver.Resolve(index, location, LocationResolver.RootOf(index)));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
