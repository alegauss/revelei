using System.Text.Json;
using System.Text.Json.Serialization;

namespace Revelei.Generation;

/// <summary>One image to generate (PB78). The files are the catalog's, already on disk.</summary>
/// <param name="DiffusionModel">The diffusion model's GGUF or safetensors.</param>
/// <param name="TextEncoder">The text encoder (an LLM such as Qwen3 4B).</param>
/// <param name="Vae">The VAE.</param>
/// <param name="Prompt">What to draw.</param>
/// <param name="Width">Columns, a multiple of 16.</param>
/// <param name="Height">Rows, a multiple of 16.</param>
/// <param name="Steps">Sampling steps.</param>
/// <param name="Guidance">The CFG scale; 1 for distilled models that take none.</param>
/// <param name="Seed">The seed, which with the rest makes the image reproducible.</param>
/// <param name="Offload">Keep the weights in RAM and stream them, for a model larger than video memory.</param>
/// <param name="NegativePrompt">What to avoid, for a model that uses one.</param>
/// <param name="VaeTiling">Decode the image in tiles, which is where most 8 GB cards run out at 1024 px and above (PB81).</param>
/// <param name="InitImage">PB94: an image to start from (image-to-image), resized to the request's size.</param>
/// <param name="Mask">PB94: with an init image, where it may be painted: white is redrawn, black kept (inpainting).</param>
/// <param name="Strength">PB94: with an init image, how much of it is redrawn, from 0 (kept) to 1 (all).</param>
/// <param name="References">PB94: reference images a model with edit conditioning works from (FLUX Kontext, Qwen-Image-Edit).</param>
/// <param name="ClipL">PB95: a FLUX.1 model's CLIP-L encoder, with <paramref name="T5xxl"/>; its <paramref name="TextEncoder"/> is then empty.</param>
/// <param name="T5xxl">PB95: a FLUX.1 model's T5-XXL encoder.</param>
public sealed record GenerationRequest(
    string DiffusionModel,
    string TextEncoder,
    string Vae,
    string Prompt,
    int Width = 1024,
    int Height = 1024,
    int Steps = 8,
    float Guidance = 1,
    long Seed = 42,
    bool Offload = false,
    string? NegativePrompt = null,
    bool VaeTiling = false,
    string? InitImage = null,
    string? Mask = null,
    float Strength = 0.75f,
    IReadOnlyList<string>? References = null,
    string? ClipL = null,
    string? T5xxl = null);

/// <summary>
/// PB94: an input image as the engine takes it: 8-bit RGB, or one channel for a mask, row by row,
/// read with Revelei.Imaging and resized to the size asked for. The host hands these to
/// stable-diffusion.cpp; the stand-in engine reads them the same way.
/// </summary>
internal static class GenerationInputs
{
    /// <summary>The image's pixels as RGB8.</summary>
    /// <param name="path">The file.</param>
    /// <param name="width">Columns wanted, or 0 for the image's own.</param>
    /// <param name="height">Rows wanted, or 0 for the image's own.</param>
    /// <returns>The pixels and their size.</returns>
    public static (byte[] Pixels, int Width, int Height) Rgb(string path, int width = 0, int height = 0) => Channels(path, width, height, mask: false);

    /// <summary>A mask's pixels as one 8-bit channel, its luminance.</summary>
    /// <param name="path">The file.</param>
    /// <param name="width">Columns wanted.</param>
    /// <param name="height">Rows wanted.</param>
    /// <returns>The pixels and their size.</returns>
    public static (byte[] Pixels, int Width, int Height) Gray(string path, int width, int height) => Channels(path, width, height, mask: true);

    private static (byte[] Pixels, int Width, int Height) Channels(string path, int width, int height, bool mask)
    {
        Revelei.Imaging.RgbaImage image = Revelei.Imaging.ImageDecoder.Decode(path);
        if (width > 0 && height > 0 && (image.Width != width || image.Height != height))
        {
            image = Revelei.Imaging.ImageResampler.Resize(image, width, height);
        }

        int channels = mask ? 1 : 3;
        byte[] pixels = new byte[image.Width * image.Height * channels];
        ReadOnlySpan<ushort> samples = image.Samples;
        for (int p = 0, o = 0; p < samples.Length; p += 4, o += channels)
        {
            if (mask)
            {
                pixels[o] = Revelei.Imaging.RgbaImage.To8((ushort)((samples[p] * 299 + samples[p + 1] * 587 + samples[p + 2] * 114) / 1000));
            }
            else
            {
                pixels[o] = Revelei.Imaging.RgbaImage.To8(samples[p]);
                pixels[o + 1] = Revelei.Imaging.RgbaImage.To8(samples[p + 1]);
                pixels[o + 2] = Revelei.Imaging.RgbaImage.To8(samples[p + 2]);
            }
        }

        return (pixels, image.Width, image.Height);
    }
}

/// <summary>What a generation is doing.</summary>
public enum GenerationStage
{
    /// <summary>Reading the weights and placing them on the GPU or in RAM.</summary>
    Loading,

    /// <summary>Running the sampling steps.</summary>
    Sampling,

    /// <summary>Turning the latent into pixels.</summary>
    Decoding,
}

/// <summary>How far a generation is.</summary>
/// <param name="Stage">What it is doing.</param>
/// <param name="Step">The step done within the stage.</param>
/// <param name="Steps">The steps the stage takes.</param>
public readonly record struct GenerationProgress(GenerationStage Stage, int Step, int Steps);

/// <summary>A generation that failed, with the engine's own words.</summary>
public sealed class GenerationFailedException : Exception
{
    /// <summary>A failure.</summary>
    public GenerationFailedException()
    {
    }

    /// <summary>A failure, said.</summary>
    /// <param name="message">What went wrong.</param>
    public GenerationFailedException(string message)
        : base(message)
    {
    }

    /// <summary>A failure, said, and what caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="inner">The cause.</param>
    public GenerationFailedException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>
/// One line of the protocol between <see cref="GenerationClient"/> and the host, as JSON:
/// generate and cancel go to the host on its standard input; progress, done and failed come
/// back on its standard output. The pixels travel in a file, never in the pipe.
/// </summary>
/// <param name="Type">generate, cancel, progress, preview, done or failed.</param>
/// <param name="Request">With generate: what to draw.</param>
/// <param name="Output">With generate: where to write the RGBA8 pixels; with done and preview, where they are.</param>
/// <param name="Progress">With progress: how far it is.</param>
/// <param name="Width">With done and preview: the image's columns.</param>
/// <param name="Height">With done and preview: the image's rows.</param>
/// <param name="Message">With failed: the engine's words.</param>
/// <param name="Cancelled">With failed: whether a cancel ended it.</param>
internal sealed record HostMessage(
    string Type,
    GenerationRequest? Request = null,
    string? Output = null,
    GenerationProgress? Progress = null,
    int Width = 0,
    int Height = 0,
    string? Message = null,
    bool Cancelled = false)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>The line, without its end.</summary>
    /// <returns>JSON.</returns>
    public string ToLine() => JsonSerializer.Serialize(this, Options);

    /// <summary>Reads a line, or null for one that is not a message (a native library's own print).</summary>
    /// <param name="line">The line.</param>
    /// <returns>The message.</returns>
    public static HostMessage? Parse(string line)
    {
        if (!line.StartsWith('{'))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<HostMessage>(line, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
