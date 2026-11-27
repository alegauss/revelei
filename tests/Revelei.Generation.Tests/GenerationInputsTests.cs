using Revelei.Imaging;

namespace Revelei.Generation.Tests;

/// <summary>
/// PB94: an init image, a mask and a strength reach the engine through the host, so a picture can be
/// redrawn in part. On the stand-in engine an init image at strength 0 comes back as itself, and an
/// all-black mask keeps it whatever the strength.
/// </summary>
public sealed class GenerationInputsTests : IDisposable
{
    private static readonly string Host = Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe");
    private readonly string folder = Path.Combine(Path.GetTempPath(), "pb94-" + Guid.NewGuid().ToString("N"));

    public GenerationInputsTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task AnInitImageAtStrengthZeroComesBackAsItself()
    {
        string init = Solid("init.png", 200, 100, 50);
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage image = await client.GenerateAsync(Request() with { InitImage = init, Strength = 0 }, null, TestContext.Current.CancellationToken);

        Assert.Equal((200, 100, 50), Pixel(image, 10, 10));
    }

    [Fact]
    public async Task AnAllBlackMaskKeepsTheInitImageAndAWhiteOneRedrawsIt()
    {
        string init = Solid("init.png", 200, 100, 50);
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage kept = await client.GenerateAsync(Request() with { InitImage = init, Mask = Solid("black.png", 0, 0, 0), Strength = 1 }, null, TestContext.Current.CancellationToken);
        RgbaImage redrawn = await client.GenerateAsync(Request() with { InitImage = init, Mask = Solid("white.png", 255, 255, 255), Strength = 1 }, null, TestContext.Current.CancellationToken);

        Assert.Equal((200, 100, 50), Pixel(kept, 10, 10));
        Assert.NotEqual((200, 100, 50), Pixel(redrawn, 10, 10));
    }

    [Fact]
    public async Task AnInitImageOfAnotherSizeIsResizedToTheRequest()
    {
        string init = Solid("small.png", 10, 20, 30, width: 16, height: 12);
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage image = await client.GenerateAsync(Request() with { InitImage = init, Strength = 0 }, null, TestContext.Current.CancellationToken);

        Assert.Equal((64, 48), (image.Width, image.Height));
        Assert.Equal((10, 20, 30), Pixel(image, 32, 24));
    }

    private static GenerationRequest Request() => new("d.gguf", "te.gguf", "vae.safetensors", "a fox", 64, 48, 2, Seed: 7);

    private static (int, int, int) Pixel(RgbaImage image, int x, int y)
    {
        ReadOnlySpan<ushort> row = image.Row(y);
        return (RgbaImage.To8(row[x * 4]), RgbaImage.To8(row[(x * 4) + 1]), RgbaImage.To8(row[(x * 4) + 2]));
    }

    private string Solid(string name, byte r, byte g, byte b, int width = 64, int height = 48)
    {
        RgbaImage image = new(width, height);
        Span<ushort> samples = image.Samples;
        for (int p = 0; p < samples.Length; p += 4)
        {
            (samples[p], samples[p + 1], samples[p + 2], samples[p + 3]) = (RgbaImage.From8(r), RgbaImage.From8(g), RgbaImage.From8(b), RgbaImage.Max);
        }

        string path = Path.Combine(folder, name);
        ImageEncoder.Save(image, path, new EncodeOptions(ImageFormat.Png));
        return path;
    }
}
