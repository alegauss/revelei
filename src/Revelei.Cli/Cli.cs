using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Revelei.Generation;
using Revelei.Imaging;
using Revelei.Inference;

namespace Revelei.Cli;

/// <summary>
/// PB97: generation without a window. A script asks for an image and gets the file back, the way
/// Jogarei TV's pipeline runs VoiceStudio's CLI: the answer on stdout (a line, or JSON with
/// --json), progress on stderr, and an exit code that tells a refused request from a failed run
/// from a cancelled one. A missing model is a refusal that names it, never a download.
/// docs/COMMAND-LINE.md describes it beside the app's flags.
/// </summary>
internal static class Cli
{
    /// <summary>The file was written, or the listing printed.</summary>
    public const int Ok = 0;

    /// <summary>The request was refused before anything ran: bad arguments, a missing model, an input it cannot take.</summary>
    public const int Refused = 2;

    /// <summary>The engine ran and failed.</summary>
    public const int Failed = 3;

    /// <summary>Ctrl+C stopped it.</summary>
    public const int Cancelled = 4;

    private const string Usage = """
        Usage:
          revelei-cli generate --prompt <text> --out <file.png> [--model <name>] [--seed <n>] [--steps <n>]
                               [--guidance <g>] [--size <W>x<H>] [--negative <text>] [--models <folder>]
                               [--engine <folder>|fake] [--json]
          revelei-cli models [--models <folder>] [--json]
        """;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = false };

    /// <summary>Runs one command.</summary>
    /// <param name="args">The arguments after the executable's name.</param>
    /// <param name="stdout">Where the answer goes.</param>
    /// <param name="stderr">Where progress and refusals go.</param>
    /// <param name="cancellation">Ctrl+C.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        if (args.Count == 0)
        {
            return await RefuseAsync(stderr, Usage).ConfigureAwait(false);
        }

        if (!Options.TryParse(args.Skip(1).ToArray(), out Options? options, out string? error))
        {
            return await RefuseAsync(stderr, $"{error}\n{Usage}").ConfigureAwait(false);
        }

        return args[0] switch
        {
            "models" => await ModelsAsync(options!, stdout).ConfigureAwait(false),
            "generate" => await GenerateAsync(options!, stdout, stderr, cancellation).ConfigureAwait(false),
            _ => await RefuseAsync(stderr, $"Unknown command {args[0]}.\n{Usage}").ConfigureAwait(false),
        };
    }

    private static async Task<int> ModelsAsync(Options options, TextWriter stdout)
    {
        MachineProfile machine = MachineProfile.Measure(options.ModelsFolder);
        IReadOnlyList<GenerationModel> models = GenerationModels.Installed(options.ModelsFolder, ModelDownloads.Embedded, machine);
        if (options.Json)
        {
            await stdout.WriteLineAsync(JsonSerializer.Serialize(models.Select(m => new { m.Name, m.Title, m.Quantisation, Fit = m.Verdict?.Fit.ToString(), Reason = m.Verdict?.Reason }), Json)).ConfigureAwait(false);
        }
        else
        {
            foreach (GenerationModel model in models)
            {
                await stdout.WriteLineAsync($"{model.Name}\t{model.Quantisation}\t{(model.Verdict is { } v ? HardwareFit.Words(v.Fit) : "not in the catalog")}").ConfigureAwait(false);
            }
        }

        return Ok;
    }

    private static async Task<int> GenerateAsync(Options options, TextWriter stdout, TextWriter stderr, CancellationToken cancellation)
    {
        if (options.Prompt is null || options.Out is null)
        {
            return await RefuseAsync(stderr, $"generate needs --prompt and --out.\n{Usage}").ConfigureAwait(false);
        }

        if (PromptSafety.Refusal(options.Prompt) is { } unsafePrompt)
        {
            return await RefuseAsync(stderr, unsafePrompt).ConfigureAwait(false);
        }

        if (options.EngineArguments is not { } engine)
        {
            return await RefuseAsync(stderr, $"No generation engine: there is no stable-diffusion.dll in {Options.BundledEngine}. Pass --engine <folder>.").ConfigureAwait(false);
        }

        MachineProfile machine = MachineProfile.Measure(options.ModelsFolder);
        IReadOnlyList<GenerationModel> installed = GenerationModels.Installed(options.ModelsFolder, ModelDownloads.Embedded, machine);
        GenerationModel? model = options.Model is { } name ? installed.FirstOrDefault(m => m.Name == name) : installed.Count > 0 ? installed[0] : null;
        if (model is null)
        {
            return await RefuseAsync(stderr, options.Model is { } missing
                ? $"{missing} is not installed in {options.ModelsFolder}. Download it from Revelei's Models panel."
                : $"No generation model is installed in {options.ModelsFolder}. Download one from Revelei's Models panel.").ConfigureAwait(false);
        }

        if (model.Verdict is { Fit: Fit.DoesNotFit } refused)
        {
            return await RefuseAsync(stderr, $"{model.Title} does not fit this PC: {refused.Reason}").ConfigureAwait(false);
        }

        long seed = options.Seed ?? Random.Shared.NextInt64(0, int.MaxValue);
        GenerationRequest request = new(
            model.Transformer, model.TextEncoder, model.Vae, options.Prompt, options.Width, options.Height,
            options.Steps ?? model.Defaults.Steps, options.Guidance ?? model.Defaults.Guidance, seed, model.Verdict?.Fit == Fit.RunsSlower, options.Negative)
        {
            ClipL = model.ClipL,
            T5xxl = model.T5xxl,
        };

        await using GenerationClient client = new(Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe"), engine);
        Progress<GenerationProgress> progress = new(p => stderr.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{p.Stage.ToString().ToLowerInvariant()} {p.Step}/{p.Steps}")));
        Progress<string> notices = new(stderr.WriteLine);
        Stopwatch clock = Stopwatch.StartNew();
        try
        {
            (RgbaImage image, GenerationRequest used) = await FittingGeneration.GenerateAsync(client, request, new GenerationFits(GenerationFits.DefaultPath), notices, progress, cancellation).ConfigureAwait(false);
            string file = Path.GetFullPath(options.Out);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            GenerationParameters made = new(options.Prompt, options.Negative, model.Name, model.Quantisation, image.Width, image.Height, used.Steps, used.Guidance, seed);
            ImageEncoder.Save(image, file, new EncodeOptions(ImageEncoder.FormatFor(file) ?? ImageFormat.Png, Parameters: made));
            double seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
            await stdout.WriteLineAsync(options.Json
                ? JsonSerializer.Serialize(new { File = file, Seed = seed, Model = model.Name, Width = image.Width, Height = image.Height, Seconds = seconds, ModelInRam = used.Offload, VaeTiling = used.VaeTiling }, Json)
                : file).ConfigureAwait(false);
            return Ok;
        }
        catch (OperationCanceledException)
        {
            await stderr.WriteLineAsync("Cancelled.").ConfigureAwait(false);
            return Cancelled;
        }
        catch (Exception failure) when (failure is GenerationFailedException or GenerationOutOfMemoryException or IOException)
        {
            await stderr.WriteLineAsync(failure.Message).ConfigureAwait(false);
            return Failed;
        }
    }

    private static async Task<int> RefuseAsync(TextWriter stderr, string message)
    {
        await stderr.WriteLineAsync(message).ConfigureAwait(false);
        return Refused;
    }
}
