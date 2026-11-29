using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Revelei.Generation;
using Revelei.Imaging;
using Revelei.Inference;
using Revelei.Inference.Pipelines;

namespace Revelei.Cli;

/// <summary>
/// PB97: generation without a window. A script asks for an image and gets the file back, the way
/// Jogarei TV's pipeline runs VoiceStudio's CLI: the answer on stdout (a line, or JSON with
/// --json), progress on stderr, and an exit code that tells a refused request from a failed run
/// from a cancelled one. A missing model is a refusal that names it, never a download: PB105's
/// models download is the one command that fetches.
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
          revelei-cli edit --image <file> --prompt <text> --out <file.png> [--mask <file>] [--reference <file>]...
                           [--strength <0..1>] [and generate's options]
          revelei-cli reframe --image <file> --aspect <W>:<H> --out <file.png> [--anchor centre|left|right|top|bottom]
                              [--prompt <text>] [--no-caption] [--seam-band <0.01..0.5>] [--seam-init mirror|noise|clamp]
                              [--seam-match on|off] [--seam-blend membrane|feather] [--harmonise <0.05..0.6>] [--via fill|edit]
          generate, edit and reframe also take [--upscale 2|4]
                              [and generate's options]
          revelei-cli models [--available] [--models <folder>] [--manifest <file>] [--json]
          revelei-cli models download <name> [--quantisation <q>] [--models <folder>] [--manifest <file>] [--json]
          revelei-cli models default [<name>] [--models <folder>] [--json]   (the model used without --model)
          revelei-cli models token [--clear]      (reads a Hugging Face read token from stdin)
        """;

    // Tests stand these in for the network, the GPUs and the package; each flows only through its own awaits.
    internal static readonly AsyncLocal<HttpMessageHandler?> Network = new();
    internal static readonly AsyncLocal<IReadOnlyList<GpuAdapter>?> Adapters = new();
    internal static readonly AsyncLocal<bool?> Packaged = new();
    internal static readonly AsyncLocal<Action<string>?> TokenStore = new();

    /// <summary>PCI vendor id of NVIDIA, the only GPUs the CUDA engine runs on (PB99).</summary>
    private const uint Nvidia = 0x10DE;

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = false };

    /// <summary>Runs one command.</summary>
    /// <param name="args">The arguments after the executable's name.</param>
    /// <param name="stdout">Where the answer goes.</param>
    /// <param name="stderr">Where progress and refusals go.</param>
    /// <param name="cancellation">Ctrl+C.</param>
    /// <param name="stdin">PB106: where models token reads the token, so it never stands on a command line.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr, CancellationToken cancellation, TextReader? stdin = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        if (args.Count == 0)
        {
            return await RefuseAsync(stderr, Usage).ConfigureAwait(false);
        }

        // PB106: models token reads a line from stdin and keeps it; --clear forgets it.
        if (args.Count >= 2 && args[0] == "models" && args[1] == "token")
        {
            return await TokenAsync([.. args.Skip(2)], stdin ?? TextReader.Null, stdout, stderr).ConfigureAwait(false);
        }

        // PB105: models download <name> takes the name before its flags.
        string[] flags = [.. args.Skip(1)];
        string? download = null;
        if (args[0] == "models" && flags is ["download", ..])
        {
            if (flags is not ["download", { } name, ..] || name.StartsWith("--", StringComparison.Ordinal))
            {
                return await RefuseAsync(stderr, $"models download needs a model's name; revelei-cli models --available lists them.\n{Usage}").ConfigureAwait(false);
            }

            download = name;
            flags = flags[2..];
        }

        // PB114: models default [<name>] reads or sets the model used when --model is left out.
        string? setDefault = null;
        bool readDefault = false;
        if (args[0] == "models" && flags is ["default", ..])
        {
            if (flags is ["default", { } chosen, ..] && !chosen.StartsWith("--", StringComparison.Ordinal))
            {
                setDefault = chosen;
                flags = flags[2..];
            }
            else
            {
                readDefault = true;
                flags = flags[1..];
            }
        }

        if (!Options.TryParse(flags, out Options? options, out string? error))
        {
            return await RefuseAsync(stderr, $"{error}\n{Usage}").ConfigureAwait(false);
        }

        return args[0] switch
        {
            "models" when setDefault is not null || readDefault => await DefaultAsync(setDefault, options!, stdout, stderr).ConfigureAwait(false),
            "models" when download is not null =>await DownloadAsync(download, options!, stdout, stderr, cancellation).ConfigureAwait(false),
            "models" when options!.Available => await AvailableAsync(options, stdout, stderr).ConfigureAwait(false),
            "models" => await ModelsAsync(options!, stdout).ConfigureAwait(false),
            "generate" or "edit" or "reframe" => await MakeAsync(args[0], options!, stdout, stderr, cancellation).ConfigureAwait(false),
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

    // PB114: models default prints the model generate, edit and reframe use without --model; with a
    // name, it makes that installed model the default, shared with the app's Create screen.
    private static async Task<int> DefaultAsync(string? name, Options options, TextWriter stdout, TextWriter stderr)
    {
        IReadOnlyList<GenerationModel> installed = GenerationModels.Installed(options.ModelsFolder, ModelDownloads.Embedded, MachineProfile.Measure(options.ModelsFolder));
        if (name is not null)
        {
            if (installed.All(m => m.Name != name))
            {
                return await RefuseAsync(stderr, $"{name} is not an installed generation model in {options.ModelsFolder}; revelei-cli models lists them.").ConfigureAwait(false);
            }

            GenerationModels.SetDefault(options.ModelsFolder, name);
        }

        if (GenerationModels.Default(installed, options.ModelsFolder, ModelDownloads.Embedded) is not { } chosen)
        {
            return await RefuseAsync(stderr, $"No generation model is installed in {options.ModelsFolder}. revelei-cli models --available lists them, and models download <name> fetches one.").ConfigureAwait(false);
        }

        await stdout.WriteLineAsync(options.Json ? JsonSerializer.Serialize(new { Model = chosen.Name }, Json) : chosen.Name).ConfigureAwait(false);
        return Ok;
    }

    private static bool IsPackaged =>Packaged.Value ?? PackageIdentity.IsPackaged;

    // PB105: --manifest's catalog or the embedded one, as listed; what this build offers of it is
    // ForBuild's (PB92). Null, with the reason written, when --manifest does not read.
    private static async Task<ModelManifest?> CatalogAsync(Options options, TextWriter stderr)
    {
        try
        {
            return options.Manifest is { } file ? ModelManifest.Parse(await File.ReadAllTextAsync(file).ConfigureAwait(false), loopback: true) : ModelDownloads.Embedded;
        }
        catch (InvalidDataException refused)
        {
            await stderr.WriteLineAsync($"--manifest {options.Manifest}: {refused.Message}").ConfigureAwait(false);
            return null;
        }
    }

    private static bool HasNvidia() => (Adapters.Value ?? GpuAdapters.Enumerate()).Any(a => a.VendorId == Nvidia);

    // What a script can download for generation: the diffusion models, the upscalers --upscale and a
    // large --size use (PB117), and an engine only where it can run.
    private static IEnumerable<ManifestModel> Offered(ModelManifest catalog) =>
        catalog.Models.Where(m => m.Kind == ModelKind.Diffusion || Upscalers.Contains(m.Name) || (m.Kind == ModelKind.Engine && HasNvidia()));

    private static readonly string[] Upscalers = [Upscale.ModelFor(2), Upscale.ModelFor(4)];

    // PB105: models --available, every quantisation with its size and how it would run here.
    private static async Task<int> AvailableAsync(Options options, TextWriter stdout, TextWriter stderr)
    {
        if (await CatalogAsync(options, stderr).ConfigureAwait(false) is not { } listed)
        {
            return Refused;
        }

        ModelManifest catalog = listed.ForBuild(IsPackaged);
        MachineProfile machine = MachineProfile.Measure(options.ModelsFolder);
        HashSet<string> offered = [.. Offered(catalog).Select(m => m.Name)];
        // PB117: an upscaler beside the CLI, where the installer puts it, reads as installed.
        ModelCard[] cards = [.. ModelCards.Build(catalog, options.ModelsFolder, Options.BundledModels, machine).Where(c => offered.Contains(c.Name))];
        if (options.Json)
        {
            await stdout.WriteLineAsync(JsonSerializer.Serialize(
                cards.Select(c => new
                {
                    c.Name,
                    c.Title,
                    Kind = catalog.Model(c.Name)!.Kind.ToString().ToLowerInvariant(),
                    c.Installed,
                    Recommended = c.Quantisation,
                    c.License,
                    c.NonCommercial,
                    Quantisations = (c.Choices ?? []).Select(q => new { q.Quantisation, Bytes = q.DownloadBytes, Fit = q.Verdict.Fit.ToString(), q.Verdict.Reason }),
                }),
                Json)).ConfigureAwait(false);
            return Ok;
        }

        foreach (ModelCard card in cards)
        {
            foreach (QuantisationChoice choice in card.Choices ?? [])
            {
                string marks = (choice.Recommended ? "\trecommended" : string.Empty) + (card.Installed && card.Quantisation == choice.Quantisation ? "\tinstalled" : string.Empty);
                await stdout.WriteLineAsync($"{card.Name}\t{choice.Quantisation}\t{HardwareFit.SizeText(choice.DownloadBytes)}\t{HardwareFit.Words(choice.Verdict.Fit)}{marks}").ConfigureAwait(false);
            }
        }

        return Ok;
    }

    // PB105: models download, through the same calls as the app's Models panel: shared files by
    // SHA-256, .part resume, retries, the free-space check and installed.json last, under the models
    // folder's lock so the app and the CLI never write one .part at once.
    private static async Task<int> DownloadAsync(string name, Options options, TextWriter stdout, TextWriter stderr, CancellationToken cancellation)
    {
        if (await CatalogAsync(options, stderr).ConfigureAwait(false) is not { } listedCatalog)
        {
            return Refused;
        }

        ModelManifest catalog = listedCatalog.ForBuild(IsPackaged);
        if (catalog.Model(name) is not { } model)
        {
            return await RefuseAsync(stderr, listedCatalog.Model(name)?.Kind == ModelKind.Engine
                ? $"{name} is code, which a Store install may not download; generation runs on the Vulkan engine it carries."
                : $"The catalog lists no {name}. revelei-cli models --available lists what it offers.").ConfigureAwait(false);
        }

        if (model.Kind == ModelKind.Engine && !HasNvidia())
        {
            return await RefuseAsync(stderr, $"{name} runs on NVIDIA GPUs, and this PC has none; generation stays on the bundled Vulkan engine.").ConfigureAwait(false);
        }

        IReadOnlyDictionary<string, ManifestQuantisation> listed = model.Quantisations ?? new Dictionary<string, ManifestQuantisation>();
        string? quantisation = options.Quantisation
            ?? (model.Kind == ModelKind.Diffusion ? HardwareFit.Recommend(model, MachineProfile.Measure(options.ModelsFolder))?.Quantisation : listed.Keys.FirstOrDefault());
        if (quantisation is null)
        {
            return await RefuseAsync(stderr, $"No quantisation of {name} fits this PC; pass --quantisation to download one anyway ({string.Join(", ", listed.Keys)}).").ConfigureAwait(false);
        }

        if (!listed.ContainsKey(quantisation))
        {
            return await RefuseAsync(stderr, $"The catalog lists no {quantisation} of {name}; it lists {string.Join(", ", listed.Keys)}.").ConfigureAwait(false);
        }

        using HttpClient http = Network.Value is { } handler ? new(handler, disposeHandler: false) : new();
        http.Timeout = Timeout.InfiniteTimeSpan;
        LineProgress progress = new(stderr);
        try
        {
            using DownloadLock folder = await DownloadLock.AcquireAsync(options.ModelsFolder, () => stderr.WriteLine(DownloadLock.Waiting), cancellation).ConfigureAwait(false);
            DownloadResult result = model.Kind switch
            {
                ModelKind.Engine => await ModelDownloads.DownloadEngineAsync(http, catalog, options.ModelsFolder, name, quantisation, progress, cancellation).ConfigureAwait(false),
                ModelKind.Diffusion => await ModelDownloads.DownloadPartsAsync(http, catalog, options.ModelsFolder, name, quantisation, progress, cancellation).ConfigureAwait(false),
                _ => await ModelDownloads.DownloadAsync(http, catalog, options.ModelsFolder, progress, cancellation, models: [name]).ConfigureAwait(false),
            };
            string where = Path.GetFullPath(Path.Combine(options.ModelsFolder, name));
            await stdout.WriteLineAsync(options.Json
                ? JsonSerializer.Serialize(new { Model = name, Quantisation = quantisation, Folder = where, result.Fetched, result.Present }, Json)
                : where).ConfigureAwait(false);
            return Ok;
        }
        catch (OperationCanceledException)
        {
            await stderr.WriteLineAsync("Cancelled. The .part files stay, and the next download goes on from there.").ConfigureAwait(false);
            return Cancelled;
        }
        catch (Exception failure) when (failure is HttpRequestException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            await stderr.WriteLineAsync(failure.Message).ConfigureAwait(false);
            return Failed;
        }
    }

    // PB106: the Hugging Face token a gated model needs, kept in the Windows credential store.
    private static async Task<int> TokenAsync(IReadOnlyList<string> flags, TextReader stdin, TextWriter stdout, TextWriter stderr)
    {
        switch (flags)
        {
            case ["--clear"]:
                await stdout.WriteLineAsync(HuggingFaceToken.Forget() ? "The stored Hugging Face token is removed." : "No Hugging Face token was stored.").ConfigureAwait(false);
                return Ok;
            case []:
                string? token = (await stdin.ReadLineAsync().ConfigureAwait(false))?.Trim();
                if (string.IsNullOrEmpty(token) || token.Any(char.IsWhiteSpace))
                {
                    return await RefuseAsync(stderr, "models token reads one Hugging Face token from stdin, e.g. type the token into: revelei-cli models token").ConfigureAwait(false);
                }

                try
                {
                    (TokenStore.Value ?? HuggingFaceToken.Save)(token);
                }
                catch (IOException failed)
                {
                    await stderr.WriteLineAsync(failed.Message).ConfigureAwait(false);
                    return Failed;
                }

                await stdout.WriteLineAsync($"The Hugging Face token is kept in the Windows credential store as {HuggingFaceToken.Target}; {HuggingFaceToken.Variable}, when set, is used instead.").ConfigureAwait(false);
                return Ok;
            default:
                return await RefuseAsync(stderr, $"models token takes the token on stdin, or --clear.\n{Usage}").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// PB105: a download's progress as lines on stderr, one per file and per whole percent, told
    /// in order on the downloading thread rather than posted as <see cref="Progress{T}"/> does.
    /// </summary>
    private sealed class LineProgress(TextWriter stderr) : IProgress<DownloadProgress>
    {
        private string? file;
        private long percent = -1;
        private DownloadStage stage;

        public void Report(DownloadProgress value)
        {
            long now = value.Total == 0 ? 100 : value.Done * 100 / value.Total;
            if (value.File == file && now == percent && value.Stage == stage)
            {
                return;
            }

            (file, percent, stage) = (value.File, now, value.Stage);
            stderr.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{value.Stage.ToString().ToLowerInvariant()} {value.File} {now}%"));
        }
    }

    // generate, edit and reframe: the same checks, the same model and engine, one request each.
    private static async Task<int> MakeAsync(string verb, Options options, TextWriter stdout, TextWriter stderr, CancellationToken cancellation)
    {
        string? missingArgs = verb switch
        {
            "generate" when options.Prompt is null || options.Out is null => "generate needs --prompt and --out.",
            "edit" when options.Prompt is null || options.Out is null || options.Image is null => "edit needs --image, --prompt and --out.",
            "reframe" when options.Image is null || options.Aspect is null || options.Out is null => "reframe needs --image, --aspect and --out.",
            _ => null,
        };
        if (missingArgs is not null)
        {
            return await RefuseAsync(stderr, $"{missingArgs}\n{Usage}").ConfigureAwait(false);
        }

        if (options.Image is { } source && !File.Exists(source))
        {
            return await RefuseAsync(stderr, $"--image {source} is not a file.").ConfigureAwait(false);
        }

        string prompt = options.Prompt ?? string.Empty;
        if (PromptSafety.Refusal(prompt) is { } unsafePrompt)
        {
            return await RefuseAsync(stderr, unsafePrompt).ConfigureAwait(false);
        }

        if (options.EngineArguments is not { } engine)
        {
            return await RefuseAsync(stderr, $"No generation engine: there is no stable-diffusion.dll in {Options.BundledEngine}. Pass --engine <folder>.").ConfigureAwait(false);
        }

        MachineProfile machine = MachineProfile.Measure(options.ModelsFolder);
        IReadOnlyList<GenerationModel> installed = GenerationModels.Installed(options.ModelsFolder, ModelDownloads.Embedded, machine);
        bool edits = verb == "edit", reframes = verb == "reframe";
        // PB110: through an edit model the prompt is built when none is given, so only outpainting is refused blind.
        bool viaEdit = reframes && options.Seam.Via == ReframeVia.Edit;
        bool init = edits || reframes, mask = (edits && options.Mask is not null) || reframes, references = (edits && options.References.Count > 0) || viaEdit;

        // PB114: with no --model, the default kept in the models folder, said on the first line.
        GenerationModel? model = options.Model is { } name
            ? installed.FirstOrDefault(m => m.Name == name)
            : GenerationModels.Default(installed, options.ModelsFolder, ModelDownloads.Embedded, m => GenerationModels.Refusal(m, init, mask, references) is null)
                ?? GenerationModels.Default(installed, options.ModelsFolder, ModelDownloads.Embedded);
        if (options.Model is null && model is not null)
        {
            await stderr.WriteLineAsync($"using {model.Name}, the default; pass --model to choose").ConfigureAwait(false);
        }

        if (model is null)
        {
            return await RefuseAsync(stderr, options.Model is { } missing
                ? $"{missing} is not installed in {options.ModelsFolder}. Download it with revelei-cli models download {missing}, or from Revelei's Models panel."
                : $"No generation model is installed in {options.ModelsFolder}. revelei-cli models --available lists them, and models download <name> fetches one.").ConfigureAwait(false);
        }

        if (model.Verdict is { Fit: Fit.DoesNotFit } refused)
        {
            return await RefuseAsync(stderr, $"{model.Title} does not fit this PC: {refused.Reason}").ConfigureAwait(false);
        }

        // PB115: without --via, a model that takes reference images reframes through the edit path,
        // which left no seam on Jogarei's key arts; one that does not falls back to outpainting.
        // ReframeOptions.Default keeps the fill path, which the bench's presets are built from.
        ReframeOptions seam = options.Seam;
        if (reframes && !options.ViaGiven)
        {
            viaEdit = GenerationModels.Refusal(model, init, mask, references: true) is null;
            references = viaEdit;
            seam = seam with { Via = viaEdit ? ReframeVia.Edit : ReframeVia.Fill };
            await stderr.WriteLineAsync(viaEdit
                ? $"reframing through the edit path: {model.Title} takes the original as a reference; --via fill outpaints instead"
                : $"reframing by outpainting (the fill path): {model.Title} takes no reference image; an edit model such as flux-2-klein-4b reframes with no seam").ConfigureAwait(false);
        }

        if (reframes && !viaEdit && GenerationModels.ReframeRefusal(model, options.Prompt, options.NoCaption) is { } blind)
        {
            return await RefuseAsync(stderr, blind).ConfigureAwait(false);
        }

        if (GenerationModels.Refusal(model, init, mask, references) is { } cannot)
        {
            return await RefuseAsync(stderr, cannot).ConfigureAwait(false);
        }

        long seed = options.Seed ?? Random.Shared.NextInt64(0, int.MaxValue);
        RgbaImage? original = options.Image is { } path ? ImageDecoder.Decode(path) : null;
        (int width, int height) = edits && !options.Sized ? (Round16(original!.Width), Round16(original.Height)) : (options.Width, options.Height);

        // PB111: a size past what the model was trained for is generated smaller and upscaled to it.
        bool mayUpscale = options.Upscale is not null || (!reframes && options.Sized && (long)width * height > AutoUpscaleAbove);
        using ModelLibrary? upscalers = mayUpscale ? new([Options.BundledModels, options.ModelsFolder], ProviderDetector.Detect(ProviderPreference.DirectML)) : null;
        int? factor = options.Upscale;
        (int Width, int Height)? final = null;
        if (factor is null && !reframes && options.Sized && (long)width * height > AutoUpscaleAbove)
        {
            int chosen = (long)width * height > 4 * AutoUpscaleAbove ? 4 : 2;
            if (UpscaleVariant(upscalers, chosen) is not null)
            {
                (factor, final) = (chosen, (width, height));
                (width, height) = (Round16(width / chosen), Round16(height / chosen));
            }
            else
            {
                // PB117: where it looked and the command that fetches it, so the miss is not a dead end.
                string upscaler = Upscale.ModelFor(chosen);
                await stderr.WriteLineAsync($"{upscaler} is in neither {Options.BundledModels} nor {options.ModelsFolder}, so {width}x{height} is generated directly, beyond the size the model was trained for. "
                    + $"revelei-cli models download {upscaler} fetches it.").ConfigureAwait(false);
            }
        }
        else if (factor is { } asked && UpscaleVariant(upscalers, asked) is null)
        {
            return await RefuseAsync(stderr, $"--upscale {asked} needs {Upscale.ModelFor(asked)}, which is in neither {Options.BundledModels} nor {options.ModelsFolder}. "
                + $"revelei-cli models download {Upscale.ModelFor(asked)} fetches it, as does Revelei's Models panel.").ConfigureAwait(false);
        }

        GenerationRequest request = new(
            model.Transformer, model.TextEncoder, model.Vae, prompt, width, height,
            options.Steps ?? model.Defaults.Steps, options.Guidance ?? model.Defaults.Guidance, seed, model.Verdict?.Fit == Fit.RunsSlower, options.Negative)
        {
            ClipL = model.ClipL,
            T5xxl = model.T5xxl,
            InitImage = edits ? options.Image : null,
            Mask = edits ? options.Mask : null,
            Strength = options.Strength,
            References = edits && options.References.Count > 0 ? options.References : null,
        };

        // PB112: another program may hold the video memory the verdict counted on; said before loading,
        // with the figures, and the model started from RAM rather than failing in seconds.
        if (!request.Offload && engine is not ["--fake"] && VideoShortfall(model) is { } shortfall)
        {
            await stderr.WriteLineAsync(shortfall).ConfigureAwait(false);
            request = request with { Offload = true };
        }

        Progress<GenerationProgress> progress = new(p => stderr.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{p.Stage.ToString().ToLowerInvariant()} {p.Step}/{p.Steps}")));
        Progress<string> notices = new(stderr.WriteLine);
        Stopwatch clock = Stopwatch.StartNew();
        try
        {
            ReframePlan? plan = reframes ? Reframe.Plan(original!.Width, original.Height, options.Aspect!.Value.Width, options.Aspect.Value.Height, options.Anchor, seam) : null;
            RgbaImage image;
            GenerationRequest used;
            await using (GenerationClient client = new(Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe"), engine))
            {
                GenerationFits fits = new(FitsPath.Value ?? GenerationFits.DefaultPath);
                (image, used) = plan is not null
                    ? await Reframe.MarginsAsync(client, request, original!, plan, cancellation, fits, notices, progress).ConfigureAwait(false)
                    : await FittingGeneration.GenerateAsync(client, request, fits, notices, progress, cancellation).ConfigureAwait(false);
            }

            // PB111: the host has exited, so its video memory is free for Real-ESRGAN.
            (int Width, int Height) generatedSize = (image.Width, image.Height);
            if (plan is not null)
            {
                // Margins drawn at the model's size and stretched to the frame are what made them soft
                // beside the original; they are upscaled first when the frame is larger than the canvas.
                if (factor is not null && plan.Width > plan.ModelWidth * 1.1)
                {
                    int sharpen = plan.Width > plan.ModelWidth * 2 ? 4 : 2;
                    if (UpscaleVariant(upscalers, sharpen) is { } margin)
                    {
                        image = RunUpscale(upscalers, image, sharpen, margin, stderr);
                    }
                }

                image = Reframe.Compose(original!, image, plan);
            }

            if (factor is { } by)
            {
                image = RunUpscale(upscalers, image, by, UpscaleVariant(upscalers, by)!, stderr);
                if (final is { } exact && (image.Width, image.Height) != exact)
                {
                    image = ImageResampler.Resize(image, exact.Width, exact.Height);
                }
            }

            string file = Path.GetFullPath(options.Out!);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            GenerationParameters made = new(prompt, options.Negative, model.Name, model.Quantisation, image.Width, image.Height, used.Steps, used.Guidance, seed);
            ImageEncoder.Save(image, file, new EncodeOptions(ImageEncoder.FormatFor(file) ?? ImageFormat.Png, Parameters: made));
            double seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
            await stdout.WriteLineAsync(options.Json
                ? JsonSerializer.Serialize(new { File = file, Seed = seed, Model = model.Name, Width = image.Width, Height = image.Height, Seconds = seconds, ModelInRam = used.Offload, VaeTiling = used.VaeTiling, Passes = verb == "reframe" && seam.Harmonise is not null ? 2 : 1, Via = reframes ? (viaEdit ? "edit" : "fill") : null, ModelWidth = generatedSize.Width, ModelHeight = generatedSize.Height, Upscaler = factor is { } u ? Upscale.ModelFor(u) : null, Engine = EngineName(engine) }, Json)
                : file).ConfigureAwait(false);
            return Ok;
        }
        catch (OperationCanceledException)
        {
            await stderr.WriteLineAsync("Cancelled.").ConfigureAwait(false);
            return Cancelled;
        }
        catch (GenerationOutOfMemoryException outOfMemory)
        {
            // PB112: the figures, so a person can tell a model too large from a card someone else holds.
            await stderr.WriteLineAsync(outOfMemory.Memory == GenerationMemory.Video && FreeVideo() is { } free
                ? $"{outOfMemory.Message} {free}"
                : outOfMemory.Message).ConfigureAwait(false);
            return Failed;
        }
        catch (Exception failure) when (failure is GenerationFailedException or IOException or InvalidDataException)
        {
            await stderr.WriteLineAsync(failure.Message).ConfigureAwait(false);
            return Failed;
        }
    }

    // PB112: the engine that ran, as the Models card names it: its folder (engine-cuda12, engine), or fake.
    private static string EngineName(IReadOnlyList<string> engine) => engine is ["--engine", { } folder] ? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) : "fake";

    // Tests keep what fitted in their own file, never the person's %LOCALAPPDATA%.
    internal static readonly AsyncLocal<string?> FitsPath = new();

    // Tests stand in the free video memory here; null reads it from DXGI.
    internal static readonly AsyncLocal<Func<(string Adapter, long Free, long Total)?>?> VideoMemory = new();

    private static (string Adapter, long Free, long Total)? ReadVideoMemory() => VideoMemory.Value is { } standIn ? standIn() : GpuAdapters.FreeVideoMemory();

    // How much video memory is free now, said as a person reads it.
    private static string? FreeVideo() => ReadVideoMemory() is { } read
        ? $"{HardwareFit.SizeText(read.Free)} of the {read.Adapter}'s {HardwareFit.SizeText(read.Total)} of video memory is free; another program may be holding the rest."
        : null;

    // PB112: the catalog's video memory for the installed quantisation against what is free now.
    internal static string? VideoShortfall(GenerationModel model)
    {
        if (ModelDownloads.Embedded.Model(model.Name)?.Quantisations?.GetValueOrDefault(model.Quantisation)?.Memory is not { } memory
            || ReadVideoMemory() is not { } read
            || read.Free >= memory.VideoBytes)
        {
            return null;
        }

        return $"{model.Title} {model.Quantisation} needs {HardwareFit.SizeText(memory.VideoBytes)} of video memory and {HardwareFit.SizeText(read.Free)} of the {read.Adapter}'s {HardwareFit.SizeText(read.Total)} is free; "
            + "another program is holding the rest, so the model is loaded from RAM: slower. Close it for full speed.";
    }

    /// <summary>PB111: past this many pixels, a --size without --upscale is generated smaller and upscaled to it.</summary>
    internal const long AutoUpscaleAbove = 1536L * 1024;

    // The best variant of the upscaler on disk: FP32 downloaded, else the installer's FP16.
    private static string? UpscaleVariant(ModelLibrary? library, int factor) =>
        library is null ? null : UpscaleVariants.FirstOrDefault(v => library.Has(Upscale.ModelFor(factor), v));

    private static readonly string[] UpscaleVariants = ["fp32", "fp16", "int8"];

    private static RgbaImage RunUpscale(ModelLibrary? library, RgbaImage image, int factor, string variant, TextWriter stderr)
    {
        stderr.WriteLine(string.Create(CultureInfo.InvariantCulture, $"upscaling {image.Width}x{image.Height} by {factor} with {Upscale.ModelFor(factor)} {variant}"));
        return Upscale.Run(library!, image, factor, variant);
    }

    // The engine takes sizes in multiples of 16.
    private static int Round16(int pixels) => Math.Clamp((int)Math.Round(pixels / 16.0) * 16, 64, 4096);

    private static async Task<int> RefuseAsync(TextWriter stderr, string message)
    {
        await stderr.WriteLineAsync(message).ConfigureAwait(false);
        return Refused;
    }
}
