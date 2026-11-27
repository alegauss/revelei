namespace Revelei.Inference.Tests;

/// <summary>
/// PB94: a request is refused before anything loads when its model cannot use an input it gives:
/// reference images on a model the catalog does not list them for, or a mask with no image under it.
/// </summary>
public sealed class GenerationInputsRefusalTests
{
    private static readonly string[] Edits = ["init", "mask", "references"];

    private static GenerationModel Model(IReadOnlyList<string>? inputs = null) =>
        new("z-image-turbo", "Z-Image Turbo", "q4_k", "t", "te", "vae", GenerationModels.Fallback, null, inputs);

    [Fact]
    public void AModelTheCatalogSaysNothingOfStartsFromAnImageAndInpaintsButTakesNoReferences()
    {
        Assert.Null(GenerationModels.Refusal(Model(), init: true, mask: true, references: false));
        Assert.Equal("Z-Image Turbo cannot take reference images.", GenerationModels.Refusal(Model(), init: false, mask: false, references: true));
    }

    [Fact]
    public void AModelThatListsReferencesTakesThem() =>
        Assert.Null(GenerationModels.Refusal(Model(["init", "mask", "references"]), init: false, mask: false, references: true));

    [Fact]
    public void AModelThatListsNoMaskRefusesOne() =>
        Assert.Equal("Z-Image Turbo cannot take a mask.", GenerationModels.Refusal(Model(["init"]), init: true, mask: true, references: false));

    [Fact]
    public void AMaskWithoutAStartingImageIsRefused() =>
        Assert.Equal("A mask needs a starting image to paint into.", GenerationModels.Refusal(Model(), init: false, mask: true, references: false));

    [Fact]
    public void TheCatalogCarriesAModelsInputs()
    {
        ModelManifest catalog = ModelManifest.Parse(System.Text.Json.JsonSerializer.Serialize(new
        {
            schema = 2,
            version = "c",
            sequence = 1,
            models = new[]
            {
                new
                {
                    name = "kontext",
                    version = "1",
                    kind = "diffusion",
                    quantisations = new Dictionary<string, object> { ["q4"] = new { files = new[] { new { role = "transformer", file = new { url = "https://host/q4", bytes = 1, sha256 = new string('a', 64) } } } } },
                    license = "test",
                    inputs = Edits,
                },
            },
        }));

        Assert.Equal(["init", "mask", "references"], catalog.Model("kontext")!.Inputs);
    }
}
