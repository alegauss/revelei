using System.Globalization;

namespace Revelei.Cli;

/// <summary>PB97: a command's flags, every one taking a value after a space, except --json and --available.</summary>
internal sealed record Options
{
    private static readonly string[] Valued =
    [
        "--prompt", "--out", "--model", "--seed", "--steps", "--guidance", "--size", "--negative", "--models", "--engine",
        "--image", "--mask", "--reference", "--strength", "--aspect", "--anchor", "--quantisation", "--manifest",
        "--seam-band", "--seam-init", "--seam-match", "--seam-blend", "--harmonise", "--via", "--upscale",
    ];

    /// <summary>PB111: the Real-ESRGAN factor the result is upscaled by after generation, or null.</summary>
    public int? Upscale { get; private init; }

    /// <summary>PB111: the models the installer put beside the CLI, where Real-ESRGAN ships.</summary>
    public static string BundledModels => Path.Combine(AppContext.BaseDirectory, "models");

    /// <summary>PB108: reframe: how the seam is made, each choice comparable by the reframe benchmark.</summary>
    public Revelei.Generation.ReframeOptions Seam { get; private init; } = Revelei.Generation.ReframeOptions.Default;

    /// <summary>PB115: whether --via was given; without it, reframe takes the edit path when the model takes references.</summary>
    public bool ViaGiven { get; private init; }

    /// <summary>PB105: models download: which quantisation, or null for the one this PC runs best.</summary>
    public string? Quantisation { get; private init; }

    /// <summary>PB105: a catalog file to read instead of the embedded one, as the app's --manifest (PB59).</summary>
    public string? Manifest { get; private init; }

    /// <summary>PB107: reframe: go on with no prompt on a text-to-image model, which invents the margins.</summary>
    public bool NoCaption { get; private init; }

    /// <summary>PB105: models: list what the catalog offers, not what is installed.</summary>
    public bool Available { get; private init; }

    /// <summary>edit and reframe: the picture to start from.</summary>
    public string? Image { get; private init; }

    /// <summary>edit: where it may paint, white over what is redrawn.</summary>
    public string? Mask { get; private init; }

    /// <summary>edit: reference images, --reference given once for each.</summary>
    public IReadOnlyList<string> References { get; private init; } = [];

    /// <summary>edit: how much of the image is redrawn, 0 to 1.</summary>
    public float Strength { get; private init; } = 0.75f;

    /// <summary>reframe: the aspect to widen to, e.g. 16:9.</summary>
    public (int Width, int Height)? Aspect { get; private init; }

    /// <summary>reframe: where the original sits.</summary>
    public Revelei.Generation.ReframeAnchor Anchor { get; private init; } = Revelei.Generation.ReframeAnchor.Centre;

    /// <summary>Whether --size was given, so edit keeps the image's own size otherwise.</summary>
    public bool Sized { get; private init; }

    /// <summary>What to draw.</summary>
    public string? Prompt { get; private init; }

    /// <summary>The file to write; its extension picks PNG, JPEG or WebP.</summary>
    public string? Out { get; private init; }

    /// <summary>The model's folder name, or null for the default (PB114, <see cref="Revelei.Inference.GenerationModels.Default"/>).</summary>
    public string? Model { get; private init; }

    /// <summary>The seed, or null for a new one.</summary>
    public long? Seed { get; private init; }

    /// <summary>Sampling steps, or null for the model's own.</summary>
    public int? Steps { get; private init; }

    /// <summary>Guidance, or null for the model's own.</summary>
    public float? Guidance { get; private init; }

    /// <summary>Columns.</summary>
    public int Width { get; private init; } = 1024;

    /// <summary>Rows.</summary>
    public int Height { get; private init; } = 1024;

    /// <summary>What to avoid.</summary>
    public string? Negative { get; private init; }

    /// <summary>Where the models are: --models, else the app's own folder.</summary>
    public string ModelsFolder { get; private init; } = DefaultModels;

    /// <summary>--engine's folder or "fake".</summary>
    public string? Engine { get; private init; }

    /// <summary>Answer in JSON.</summary>
    public bool Json { get; private init; }

    /// <summary>%LOCALAPPDATA%\Revelei\models, the app's download folder.</summary>
    public static string DefaultModels =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Revelei", "models");

    /// <summary>The engine the installer puts beside the app, and so beside this CLI.</summary>
    public static string BundledEngine => Path.Combine(AppContext.BaseDirectory, "engine");

    /// <summary>What the host is started with, as the app does it; null with no engine.</summary>
    public IReadOnlyList<string>? EngineArguments => Engine switch
    {
        "fake" => ["--fake"],
        { } folder => ["--engine", folder],
        // PB99: the CUDA engine the app downloaded, before the bundled one.
        null when File.Exists(Path.Combine(ModelsFolder, "engine-cuda12", "stable-diffusion.dll")) => ["--engine", Path.Combine(ModelsFolder, "engine-cuda12")],
        null when File.Exists(Path.Combine(BundledEngine, "stable-diffusion.dll")) => ["--engine", BundledEngine],
        _ => null,
    };

    /// <summary>Reads the flags; a flag it does not know, or a value that does not read, is refused by name.</summary>
    /// <param name="args">The flags after the command.</param>
    /// <param name="options">The options.</param>
    /// <param name="error">Why it was refused.</param>
    /// <returns>Whether it read.</returns>
    public static bool TryParse(IReadOnlyList<string> args, out Options? options, out string? error)
    {
        Options read = new();
        options = null;
        for (int i = 0; i < args.Count; i++)
        {
            string flag = args[i];
            if (flag == "--json")
            {
                read = read with { Json = true };
                continue;
            }

            if (flag == "--available")
            {
                read = read with { Available = true };
                continue;
            }

            if (flag == "--no-caption")
            {
                read = read with { NoCaption = true };
                continue;
            }

            if (!Valued.Contains(flag, StringComparer.Ordinal))
            {
                error = $"Unknown option {flag}.";
                return false;
            }

            if (i + 1 >= args.Count)
            {
                error = $"{flag} needs a value.";
                return false;
            }

            string value = args[++i];
            Options? next = flag switch
            {
                "--prompt" => read with { Prompt = value },
                "--out" => read with { Out = value },
                "--model" => read with { Model = value },
                "--negative" => read with { Negative = value },
                "--models" => read with { ModelsFolder = value },
                "--engine" => read with { Engine = value },
                "--quantisation" => read with { Quantisation = value },
                "--seam-band" => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double band) && band is >= 0.01 and <= 0.5
                    ? read with { Seam = read.Seam with { Band = band } } : null,
                "--seam-init" => Enum.TryParse(value, ignoreCase: true, out Revelei.Generation.ReframeInit init) && Enum.IsDefined(init)
                    ? read with { Seam = read.Seam with { Init = init } } : null,
                "--harmonise" => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double harmonise)
                    && harmonise is >= Revelei.Generation.ReframeOptions.HarmoniseMin and <= Revelei.Generation.ReframeOptions.HarmoniseMax
                    ? read with { Seam = read.Seam with { Harmonise = harmonise } } : null,
                "--upscale" => value switch
                {
                    "2" => read with { Upscale = 2 },
                    "4" => read with { Upscale = 4 },
                    _ => null,
                },
                "--via" => value switch
                {
                    "fill" => read with { Seam = read.Seam with { Via = Revelei.Generation.ReframeVia.Fill }, ViaGiven = true },
                    "edit" => read with { Seam = read.Seam with { Via = Revelei.Generation.ReframeVia.Edit }, ViaGiven = true },
                    _ => null,
                },
                "--seam-match" => value switch
                {
                    "on" => read with { Seam = read.Seam with { MatchColour = true } },
                    "off" => read with { Seam = read.Seam with { MatchColour = false } },
                    _ => null,
                },
                "--seam-blend" => Enum.TryParse(value, ignoreCase: true, out Revelei.Generation.ReframeBlend blend) && Enum.IsDefined(blend)
                    ? read with { Seam = read.Seam with { Blend = blend } } : null,
                "--manifest" => File.Exists(value) ? read with { Manifest = value } : null,
                "--seed" => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seed) ? read with { Seed = seed } : null,
                "--steps" => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int steps) && steps is >= 1 and <= 200 ? read with { Steps = steps } : null,
                "--guidance" => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float guidance) && guidance is >= 0 and <= 30 ? read with { Guidance = guidance } : null,
                "--size" => Size(value) is { } size ? read with { Width = size.Width, Height = size.Height, Sized = true } : null,
                "--image" => read with { Image = value },
                "--mask" => read with { Mask = value },
                "--reference" => read with { References = [.. read.References, value] },
                "--strength" => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float strength) && strength is >= 0 and <= 1 ? read with { Strength = strength } : null,
                "--aspect" => Ratio(value) is { } ratio ? read with { Aspect = ratio } : null,
                "--anchor" => value switch
                {
                    "centre" or "center" => read with { Anchor = Revelei.Generation.ReframeAnchor.Centre },
                    "left" or "top" or "start" => read with { Anchor = Revelei.Generation.ReframeAnchor.Start },
                    "right" or "bottom" or "end" => read with { Anchor = Revelei.Generation.ReframeAnchor.End },
                    _ => null,
                },
                _ => null,
            };
            if (next is null)
            {
                error = $"{flag} {value} does not read.";
                return false;
            }

            read = next;
        }

        if (read.Engine is { } engine && engine != "fake" && !Directory.Exists(engine))
        {
            error = $"--engine {engine} is not a folder, nor fake.";
            return false;
        }

        options = read;
        error = null;
        return true;
    }

    // W:H, e.g. 16:9.
    private static (int Width, int Height)? Ratio(string value) =>
        value.Split(':') is [{ } w, { } h]
            && int.TryParse(w, NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
            && int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out int height)
            && width is >= 1 and <= 100 && height is >= 1 and <= 100
            ? (width, height)
            : null;

    // WxH in multiples of 16, as the engine takes.
    private static (int Width, int Height)? Size(string value) =>
        value.Split('x') is [{ } w, { } h]
            && int.TryParse(w, NumberStyles.Integer, CultureInfo.InvariantCulture, out int width)
            && int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out int height)
            && width is >= 64 and <= 4096 && height is >= 64 and <= 4096 && width % 16 == 0 && height % 16 == 0
            ? (width, height)
            : null;
}
