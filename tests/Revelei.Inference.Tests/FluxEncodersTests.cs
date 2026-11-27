namespace Revelei.Inference.Tests;

/// <summary>
/// PB95: a generation model names its text encoders by role, so a FLUX.1 model (CLIP-L and T5-XXL)
/// is offered like one with a single LLM encoder, and a role this build does not know keeps the
/// model from being offered instead of running without it.
/// </summary>
public sealed class FluxEncodersTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pb95-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AFluxModelIsOfferedWithItsTwoEncoders()
    {
        Install("flux-1-schnell", new() { ["transformer"] = "t", ["clip-l"] = "c", ["t5xxl"] = "x", ["vae"] = "v" });

        GenerationModel flux = Assert.Single(Installed());

        string shared = Path.Combine(root, ModelDownloads.SharedFolder);
        Assert.Equal((Path.Combine(shared, "c"), Path.Combine(shared, "x"), string.Empty), (flux.ClipL, flux.T5xxl, flux.TextEncoder));
    }

    [Fact]
    public void AModelWithOneEncoderOfTheTwoIsNotOffered()
    {
        Install("flux-1-schnell", new() { ["transformer"] = "t", ["clip-l"] = "c", ["vae"] = "v" });

        Assert.Empty(Installed());
    }

    [Fact]
    public void AModelWithARoleThisBuildDoesNotKnowIsNotOffered()
    {
        Install("future-model", new() { ["transformer"] = "t", ["text-encoder"] = "e", ["vae"] = "v", ["vision-tower"] = "w" });

        Assert.Empty(Installed());
    }

    private IReadOnlyList<GenerationModel> Installed() =>
        GenerationModels.Installed(root, ModelDownloads.Embedded, new MachineProfile(8L << 30, 64L << 30, 500L << 30));

    private void Install(string model, Dictionary<string, string> files)
    {
        string shared = Path.Combine(root, ModelDownloads.SharedFolder);
        Directory.CreateDirectory(shared);
        foreach (string file in files.Values)
        {
            File.WriteAllText(Path.Combine(shared, file), "x");
        }

        Directory.CreateDirectory(Path.Combine(root, model));
        new InstalledRecord("1", "q4_0", DateTimeOffset.Now, files).Write(Path.Combine(root, model));
    }
}
