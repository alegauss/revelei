using System.Text.Json;
using Revelei.Imaging;

namespace Revelei.Generation;

/// <summary>Which memory a generation ran out of (PB81).</summary>
public enum GenerationMemory
{
    /// <summary>It did not run out of memory: some other failure.</summary>
    None,

    /// <summary>The GPU's video memory.</summary>
    Video,

    /// <summary>The PC's RAM.</summary>
    System,
}

/// <summary>
/// PB81: tells the engine's out-of-memory errors apart from its other failures, and which memory
/// ran out, from ggml's own words: its CUDA and Vulkan allocators name the device, its CPU
/// allocator and the C++ runtime name the host. MemoryFailures does the same for ONNX Runtime.
/// </summary>
public static class GenerationMemoryFailures
{
    private static readonly string[] OutOfMemory =
    [
        "out of memory",
        "OutOfDeviceMemory",
        "OutOfHostMemory",
        "failed to allocate",
        "allocation failed",
        "bad_alloc",
        "bad allocation",
        "Not enough memory",

        // PB112: what stable-diffusion.cpp said on 2026-11-27 while another program held 7 of 8 GB:
        // "qwen3 ... failed during workspace capacity check" and "vae encode compute failed".
        "workspace capacity check",
        "compute failed",
    ];

    private static readonly string[] Host = ["CPU", "OutOfHostMemory", "bad_alloc", "bad allocation", "Not enough memory", "system memory"];

    /// <summary>Classifies the engine's words.</summary>
    /// <param name="message">What the engine said.</param>
    /// <returns>Which memory ran out, or none.</returns>
    public static GenerationMemory Classify(string? message)
    {
        if (message is null || !OutOfMemory.Any(text => message.Contains(text, StringComparison.OrdinalIgnoreCase)))
        {
            return GenerationMemory.None;
        }

        return Host.Any(text => message.Contains(text, StringComparison.OrdinalIgnoreCase)) ? GenerationMemory.System : GenerationMemory.Video;
    }
}

/// <summary>A generation that ran out of memory with nothing left to retry (PB81).</summary>
public sealed class GenerationOutOfMemoryException : Exception
{
    /// <summary>A failure.</summary>
    public GenerationOutOfMemoryException()
    {
    }

    /// <summary>A failure, said.</summary>
    /// <param name="message">What went wrong.</param>
    public GenerationOutOfMemoryException(string message)
        : base(message)
    {
    }

    /// <summary>A failure, said, and what caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="inner">The cause.</param>
    public GenerationOutOfMemoryException(string message, Exception inner)
        : base(message, inner)
    {
    }

    /// <summary>Which memory ran out.</summary>
    public GenerationMemory Memory { get; init; }
}

/// <summary>
/// PB81: generates through <see cref="GenerationClient"/> and, when the engine runs out of memory,
/// retries in the order that fits an 8 GB card: video memory first moves the transformer to RAM,
/// then the image is decoded in tiles; past that it says which memory ran out and offers a smaller
/// quantisation or size, never the CPU, where a 20B model takes many minutes per image. Each
/// retry is named to <c>notices</c> for the status bar, and what worked is remembered per model and
/// size in <see cref="GenerationFits"/>, so the next run starts from it.
/// </summary>
public static class FittingGeneration
{
    /// <summary>The next request to try after a memory failure, and the words naming it; null when nothing is left.</summary>
    /// <param name="request">The request that failed.</param>
    /// <param name="memory">Which memory ran out.</param>
    /// <returns>The retry, or null.</returns>
    public static (GenerationRequest Request, string Notice)? Next(GenerationRequest request, GenerationMemory memory)
    {
        ArgumentNullException.ThrowIfNull(request);
        return memory switch
        {
            GenerationMemory.Video when !request.Offload =>
                (request with { Offload = true }, "Video memory ran out, so the model is loaded again from RAM: slower, but it fits."),
            GenerationMemory.Video or GenerationMemory.System when !request.VaeTiling =>
                (request with { VaeTiling = true }, $"{Words(memory)} ran out, so the image is decoded again in tiles."),
            _ => null,
        };
    }

    /// <summary>Generates one image, retrying what runs out of memory.</summary>
    /// <param name="client">The client.</param>
    /// <param name="request">What to draw.</param>
    /// <param name="fits">What worked before, read first and written when a retry worked.</param>
    /// <param name="notices">Told each retry, in words.</param>
    /// <param name="progress">Told each stage and step.</param>
    /// <param name="cancellation">Stops it.</param>
    /// <param name="preview">Given the image as it forms.</param>
    /// <returns>The image and the request that made it.</returns>
    /// <exception cref="GenerationOutOfMemoryException">Memory ran out with nothing left to retry.</exception>
    /// <exception cref="GenerationFailedException">The engine failed in another way.</exception>
    public static async Task<(RgbaImage Image, GenerationRequest Used)> GenerateAsync(
        GenerationClient client,
        GenerationRequest request,
        GenerationFits? fits,
        IProgress<string>? notices,
        IProgress<GenerationProgress>? progress,
        CancellationToken cancellation,
        IProgress<RgbaImage>? preview = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(request);
        GenerationRequest trying = fits?.Apply(request) ?? request;
        if (trying != request)
        {
            notices?.Report(Remembered(trying));
        }

        while (true)
        {
            try
            {
                RgbaImage image = await client.GenerateAsync(trying, progress, cancellation, preview).ConfigureAwait(false);
                if (trying.Offload != request.Offload || trying.VaeTiling != request.VaeTiling)
                {
                    fits?.Remember(trying);
                }

                return (image, trying);
            }
            catch (GenerationFailedException failure) when (GenerationMemoryFailures.Classify(failure.Message) is not GenerationMemory.None and var memory)
            {
                if (Next(trying, memory) is not { } retry)
                {
                    throw new GenerationOutOfMemoryException(
                        $"{Words(memory)} ran out{(trying.Offload || trying.VaeTiling ? $" even {Tried(trying)}" : string.Empty)}. Try the next quantisation down, or a smaller size.",
                        failure)
                    {
                        Memory = memory,
                    };
                }

                notices?.Report(retry.Notice);
                trying = retry.Request;
            }
        }
    }

    private static string Words(GenerationMemory memory) => memory == GenerationMemory.System ? "System memory" : "Video memory";

    private static string Tried(GenerationRequest request) => (request.Offload, request.VaeTiling) switch
    {
        (true, true) => "with the model in RAM and the image decoded in tiles",
        (true, false) => "with the model in RAM",
        _ => "with the image decoded in tiles",
    };

    private static string Remembered(GenerationRequest request) => $"Starting {Tried(request)}, which is what fitted last time at this size.";
}

/// <summary>
/// PB81: what a generation needed to fit, per model file and size, kept in a JSON file so a run
/// that had to retry starts from what worked instead of running out again.
/// </summary>
/// <param name="path">The file, %LOCALAPPDATA%\Revelei\generation-fits.json in the app.</param>
public sealed class GenerationFits(string path)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true };
    private readonly Lock gate = new();

    /// <summary>%LOCALAPPDATA%\Revelei\generation-fits.json.</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Revelei", "generation-fits.json");

    /// <summary>The request with what it needed last time at this size.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The request, offloaded or tiled as remembered.</returns>
    public GenerationRequest Apply(GenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Read().GetValueOrDefault(Key(request)) is { } fit
            ? request with { Offload = request.Offload || fit.Offload, VaeTiling = request.VaeTiling || fit.VaeTiling }
            : request;
    }

    /// <summary>Keeps what a request that worked needed.</summary>
    /// <param name="request">The request that worked.</param>
    public void Remember(GenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (gate)
        {
            Dictionary<string, Fit> all = Read();
            all[Key(request)] = new Fit(request.Offload, request.VaeTiling);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, JsonSerializer.Serialize(all, Json));
        }
    }

    private static string Key(GenerationRequest request) => $"{Path.GetFileName(request.DiffusionModel)} {request.Width}x{request.Height}";

    private Dictionary<string, Fit> Read()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, Fit>>(File.ReadAllText(path), Json) ?? [] : [];
        }
        catch (Exception unreadable) when (unreadable is JsonException or IOException)
        {
            return []; // A damaged file costs one retry, never a generation.
        }
    }

    private sealed record Fit(bool Offload, bool VaeTiling);
}
