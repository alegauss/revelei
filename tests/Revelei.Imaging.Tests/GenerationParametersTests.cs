namespace Revelei.Imaging.Tests;

/// <summary>
/// PB82: what made a generated image travels in the files it is exported as, in the text other
/// generators write, and comes back intact: Unicode, a negative prompt and several lines included.
/// </summary>
public sealed class GenerationParametersTests : IDisposable
{
    private static readonly GenerationParameters Made = new(
        "A red fox in the snow, \"golden\" light\nsecond line · ünïcødé", "blurry, text", "z-image-turbo", "q4_k", 1216, 832, 8, 3.5f, 42);

    private readonly string folder = Path.Combine(Path.GetTempPath(), "pb82-params-" + Guid.NewGuid().ToString("N"));

    public GenerationParametersTests() => Directory.CreateDirectory(folder);

    private static RgbaImage Opaque(int width, int height)
    {
        RgbaImage image = new(width, height);
        Span<ushort> samples = image.Samples;
        for (int i = 3; i < samples.Length; i += 4)
        {
            samples[i] = RgbaImage.Max;
        }

        return image;
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void TheTextIsTheOneOtherGeneratorsWriteAndReadsBack()
    {
        string text = Made.ToText();

        Assert.EndsWith("\nNegative prompt: blurry, text\nSteps: 8, CFG scale: 3.5, Seed: 42, Size: 1216x832, Model: z-image-turbo, Quantisation: q4_k", text, StringComparison.Ordinal);
        Assert.Equal(Made, GenerationParameters.Parse(text));
        Assert.Equal(Made with { NegativePrompt = null }, GenerationParameters.Parse((Made with { NegativePrompt = null }).ToText()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("just a caption")]
    [InlineData("a prompt\nSteps: eight, Seed: 1, Size: 1x1, CFG scale: 1")]
    public void TextThatIsNotParametersReadsAsNone(string? text) => Assert.Null(GenerationParameters.Parse(text));

    [Theory]
    [InlineData(ImageFormat.Png, "out.png", false)]
    [InlineData(ImageFormat.Jpeg, "out.jpg", false)]
    [InlineData(ImageFormat.Webp, "out.webp", false)]
    [InlineData(ImageFormat.Webp, "lossless.webp", true)]
    public void APngJpegOrWebpCarriesThemAndStillDecodes(ImageFormat format, string name, bool lossless)
    {
        string path = Path.Combine(folder, name);
        RgbaImage image = Opaque(8, 4);

        ImageEncoder.Save(image, path, new EncodeOptions(format, Lossless: lossless, Parameters: Made));

        Assert.Equal(Made, GenerationParameters.Parse(EmbeddedParameters.Read(path)));
        RgbaImage read = ImageDecoder.Decode(path);
        Assert.Equal((8, 4), (read.Width, read.Height));
    }

    [Fact]
    public void AWebpWithTransparencyKeepsItsAlphaAndDecodesInSkiaAndWic()
    {
        // PB98: SkiaSharp writes VP8X with ALPH for an image with alpha; the XMP flag joins it.
        string path = Path.Combine(folder, "alpha.webp");
        RgbaImage image = Opaque(8, 4);
        image.Samples[3] = 0;

        ImageEncoder.Save(image, path, new EncodeOptions(ImageFormat.Webp, Lossless: true, Parameters: Made));

        Assert.Equal(Made, GenerationParameters.Parse(EmbeddedParameters.Read(path)));
        using SkiaSharp.SKBitmap skia = SkiaSharp.SKBitmap.Decode(path);
        Assert.Equal((8, 4, (byte)0), (skia.Width, skia.Height, skia.GetPixel(0, 0).Alpha));
        Assert.Equal((8, 4), (ImageDecoder.Decode(path).Width, ImageDecoder.Decode(path).Height));
    }

    [Fact]
    public void AFileWithoutThemReadsAsNone()
    {
        string path = Path.Combine(folder, "plain.png");
        ImageEncoder.Save(new RgbaImage(2, 2), path, new EncodeOptions(ImageFormat.Png));

        Assert.Null(EmbeddedParameters.Read(path));
        Assert.Null(EmbeddedParameters.Read(Path.Combine(folder, "missing.png")));
    }
}
