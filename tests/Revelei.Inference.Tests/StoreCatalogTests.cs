using System.Text.Json;

namespace Revelei.Inference.Tests;

/// <summary>
/// PB92: an engine is code, which the Store forbids a product from fetching after certification, so
/// the catalog a Store build reads has none in it; the installer's keeps them for PB99.
/// </summary>
public sealed class StoreCatalogTests
{
    private static readonly string Sha = new('a', 64);

    private static ModelManifest Catalog() => ModelManifest.Parse(JsonSerializer.Serialize(new
    {
        schema = 2,
        version = "c",
        sequence = 1,
        models = new object[]
        {
            new
            {
                name = "tiny-diffusion",
                version = "1",
                kind = "diffusion",
                quantisations = new Dictionary<string, object> { ["q4"] = new { files = new[] { new { role = "transformer", file = new { url = "https://host/q4", bytes = 1, sha256 = Sha } } } } },
                license = "Apache-2.0",
            },
            new
            {
                name = "engine-cuda12",
                version = "1",
                kind = "engine",
                quantisations = new Dictionary<string, object> { ["cuda12"] = new { files = new[] { new { role = "archive", file = new { url = "https://host/cuda.zip", bytes = 1, sha256 = Sha } } } } },
                license = "MIT",
            },
        },
    }));

    [Fact]
    public void AStoreBuildsCatalogListsNoEngineAndTheInstallersKeepsIt()
    {
        ModelManifest catalog = Catalog();

        Assert.Equal(ModelKind.Engine, catalog.Model("engine-cuda12")!.Kind);
        Assert.Equal(["tiny-diffusion"], catalog.ForBuild(packaged: true).Models.Select(m => m.Name));
        Assert.Equal(["tiny-diffusion", "engine-cuda12"], catalog.ForBuild(packaged: false).Models.Select(m => m.Name));
    }

    [Fact]
    public void AStoreBuildHasNoCardToDownloadAnEngineFrom()
    {
        string root = Path.Combine(Path.GetTempPath(), "pb92-" + Guid.NewGuid().ToString("N"));

        IReadOnlyList<ModelCard> cards = ModelCards.Build(Catalog().ForBuild(packaged: true), root, null, new MachineProfile(8L << 30, 64L << 30, 500L << 30));

        Assert.DoesNotContain(cards, c => c.Name == "engine-cuda12");
    }
}
