using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using Revelei.Generation;
using Revelei.Imaging;
using Revelei.Inference;

namespace Revelei.Bench;

/// <summary>
/// PB113: the reframe benchmark. Every input in a folder (portrait capsules and wide heroes in a
/// painted, a cartoon and a 3D style, with the prompt written beside each as name.txt when there is
/// one) is reframed by every installed generation model, under each seam preset and with and without
/// its prompt, at a fixed seed; each result is saved, timed and given <see cref="ReframeScore.Seam"/>,
/// and report.html puts them side by side with the input, the prompt and the command line, so a
/// person confirms what the score says before a default changes. Nothing here calls or stores
/// Ideogram; its outputs stay with whoever owns them.
///
///   Revelei.Bench reframe --inputs &lt;dir&gt; --engine &lt;folder&gt;|fake [--models &lt;dir&gt;] [--out &lt;dir&gt;]
///                         [--aspect 16:9] [--seed 42] [--model &lt;name&gt;]... [--preset &lt;name&gt;]... [--steps &lt;n&gt;]
/// </summary>
internal static class ReframeBench
{
    /// <summary>The seam presets compared: PB96's, today's defaults, with the harmonising pass, and through an edit model.</summary>
    public static readonly IReadOnlyList<(string Name, ReframeOptions Options)> Presets =
    [
        ("pb96", ReframeOptions.Original),
        ("default", ReframeOptions.Default),
        ("harmonise", ReframeOptions.Default with { Harmonise = 0.25 }),
        ("edit", ReframeOptions.Default with { Via = ReframeVia.Edit }),
    ];

    private static readonly string[] Pictures = [".png", ".jpg", ".jpeg", ".webp"];

    /// <summary>Runs the matrix and writes the report.</summary>
    /// <param name="args">The arguments after "reframe".</param>
    /// <param name="root">The repository, for the default folders.</param>
    /// <returns>0 when every result was made, 1 when some failed, 2 when the request does not read.</returns>
    public static async Task<int> RunAsync(string[] args, string root)
    {
        string? inputs = Arg(args, "--inputs");
        string? engine = Arg(args, "--engine");
        if (inputs is null || !Directory.Exists(inputs) || engine is null || (engine != "fake" && !Directory.Exists(engine)))
        {
            await Console.Error.WriteLineAsync("reframe needs --inputs <folder of images> and --engine <stable-diffusion.cpp folder>|fake.").ConfigureAwait(false);
            return 2;
        }

        string models = Arg(args, "--models") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Revelei", "models");
        string output = Arg(args, "--out") ?? Path.Combine(root, ".cache", "bench-reframe", DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        (int aw, int ah) = Arg(args, "--aspect") is { } aspect && aspect.Split(':') is [{ } w, { } h] ? (int.Parse(w, CultureInfo.InvariantCulture), int.Parse(h, CultureInfo.InvariantCulture)) : (16, 9);
        long seed = Arg(args, "--seed") is { } s ? long.Parse(s, CultureInfo.InvariantCulture) : 42;
        int? steps = Arg(args, "--steps") is { } st ? int.Parse(st, CultureInfo.InvariantCulture) : null;
        string[] onlyModels = All(args, "--model"), onlyPresets = All(args, "--preset");

        IReadOnlyList<GenerationModel> installed = [.. GenerationModels.Installed(models, ModelDownloads.Embedded, MachineProfile.Measure(models))
            .Where(m => onlyModels.Length == 0 || onlyModels.Contains(m.Name))];
        if (installed.Count == 0)
        {
            await Console.Error.WriteLineAsync($"No generation model is installed in {models}.").ConfigureAwait(false);
            return 2;
        }

        string[] files = [.. Directory.GetFiles(inputs).Where(f => Pictures.Contains(Path.GetExtension(f).ToLowerInvariant())).Order(StringComparer.Ordinal)];
        Directory.CreateDirectory(output);
        IReadOnlyList<string> arguments = engine == "fake" ? ["--fake"] : ["--engine", engine];
        List<Row> rows = [];
        await using (GenerationClient client = new(Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe"), arguments))
        {
            foreach (string file in files)
            {
                RgbaImage original = ImageDecoder.Decode(file);
                string name = Path.GetFileNameWithoutExtension(file);
                string sidecar = Path.ChangeExtension(file, ".txt");
                string? written = File.Exists(sidecar) ? (await File.ReadAllTextAsync(sidecar).ConfigureAwait(false)).Trim() : null;
                string[] prompts = written is null ? [string.Empty] : [written, string.Empty];
                foreach (GenerationModel model in installed)
                {
                    foreach ((string preset, ReframeOptions options) in Presets.Where(p => onlyPresets.Length == 0 || onlyPresets.Contains(p.Name)))
                    {
                        if (options.Via == ReframeVia.Edit && GenerationModels.Refusal(model, init: true, mask: true, references: true) is not null)
                        {
                            continue; // This model takes no reference image.
                        }

                        foreach (string prompt in prompts)
                        {
                            rows.Add(await RunOneAsync(client, file, name, original, model, preset, options, prompt, (aw, ah), seed, steps, output, engine).ConfigureAwait(false));
                        }
                    }
                }
            }
        }

        string report = Path.Combine(output, "report.html");
        await File.WriteAllTextAsync(report, Report(rows, aw, ah, seed), Encoding.UTF8).ConfigureAwait(false);
        Console.WriteLine(report);
        return rows.Any(r => r.Failure is not null) ? 1 : 0;
    }

    private static async Task<Row> RunOneAsync(
        GenerationClient client, string file, string name, RgbaImage original, GenerationModel model, string preset, ReframeOptions options,
        string prompt, (int W, int H) aspect, long seed, int? steps, string output, string engine)
    {
        ReframePlan plan = Reframe.Plan(original.Width, original.Height, aspect.W, aspect.H, options: options);
        GenerationRequest request = new(model.Transformer, model.TextEncoder, model.Vae, prompt, Steps: steps ?? model.Defaults.Steps, Guidance: model.Defaults.Guidance, Seed: seed)
        {
            ClipL = model.ClipL,
            T5xxl = model.T5xxl,
        };
        string label = $"{name}-{model.Name}-{model.Quantisation}-{preset}-{(prompt.Length == 0 ? "noprompt" : "prompt")}";
        string command = string.Create(CultureInfo.InvariantCulture,
            $"revelei-cli reframe --image \"{file}\" --aspect {aspect.W}:{aspect.H} --model {model.Name} --seed {seed}{(prompt.Length == 0 ? " --no-caption" : $" --prompt \"{prompt}\"")}{Flags(options)} --out {label}.png");
        await Console.Error.WriteLineAsync(label).ConfigureAwait(false);
        Stopwatch clock = Stopwatch.StartNew();
        try
        {
            (RgbaImage margins, GenerationRequest used) = await Reframe.MarginsAsync(client, request, original, plan, CancellationToken.None).ConfigureAwait(false);
            RgbaImage widened = Reframe.Compose(original, margins, plan);
            ImageEncoder.Save(widened, Path.Combine(output, label + ".png"), new EncodeOptions(ImageFormat.Png));
            return new Row(name, Path.GetFileName(file), model.Name, model.Quantisation, preset, prompt, label + ".png", ReframeScore.Seam(widened, plan), clock.Elapsed, used.Offload, EngineName(engine), command, null);
        }
        catch (Exception failure) when (failure is GenerationFailedException or GenerationOutOfMemoryException or IOException)
        {
            return new Row(name, Path.GetFileName(file), model.Name, model.Quantisation, preset, prompt, null, double.NaN, clock.Elapsed, false, EngineName(engine), command, failure.Message);
        }
    }

    // The CLI flags that reproduce a preset.
    private static string Flags(ReframeOptions options)
    {
        StringBuilder flags = new();
        ReframeOptions d = ReframeOptions.Default;
        if (options.Band != d.Band)
        {
            flags.Append(CultureInfo.InvariantCulture, $" --seam-band {options.Band}");
        }

        if (options.Init != d.Init)
        {
            flags.Append(CultureInfo.InvariantCulture, $" --seam-init {options.Init.ToString().ToLowerInvariant()}");
        }

        if (options.MatchColour != d.MatchColour)
        {
            flags.Append(options.MatchColour ? " --seam-match on" : " --seam-match off");
        }

        if (options.Blend != d.Blend)
        {
            flags.Append(CultureInfo.InvariantCulture, $" --seam-blend {options.Blend.ToString().ToLowerInvariant()}");
        }

        if (options.Harmonise is { } h)
        {
            flags.Append(CultureInfo.InvariantCulture, $" --harmonise {h}");
        }

        if (options.Via == ReframeVia.Edit)
        {
            flags.Append(" --via edit");
        }

        return flags.ToString();
    }

    /// <summary>The report: each input, then every result for it, best seam first, with what made it.</summary>
    /// <param name="rows">The results.</param>
    /// <param name="aw">The aspect's width.</param>
    /// <param name="ah">The aspect's height.</param>
    /// <param name="seed">The seed.</param>
    /// <returns>The HTML.</returns>
    internal static string Report(IReadOnlyList<Row> rows, int aw, int ah, long seed)
    {
        StringBuilder html = new();
        html.AppendLine("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Reframe benchmark</title><style>");
        html.AppendLine("body{font:14px system-ui,sans-serif;margin:16px;background:#fff;color:#111}table{border-collapse:collapse;width:100%}td,th{border:1px solid #ccc;padding:6px;vertical-align:top;text-align:left}img{max-width:420px;height:auto;display:block}code{font-size:12px;word-break:break-all}.fail{color:#a00}");
        html.AppendLine("</style></head><body>");
        html.AppendLine(CultureInfo.InvariantCulture, $"<h1>Reframe benchmark</h1><p>{DateTime.Now:yyyy-MM-dd HH:mm}, {aw}:{ah}, seed {seed}. Seam score: 0 is a seam that cannot be told from the picture; above 1 the margins differ in light or texture. Confirm it by eye.</p>");
        foreach (IGrouping<string, Row> input in rows.GroupBy(r => r.Input))
        {
            html.AppendLine(CultureInfo.InvariantCulture, $"<h2>{Escape(input.Key)}</h2><table><tr><th>Result</th><th>Model</th><th>Preset</th><th>Prompt</th><th>Seam</th><th>Time</th><th>Model in RAM</th><th>Engine</th><th>Command</th></tr>");
            foreach (Row row in input.OrderBy(r => double.IsNaN(r.Seam) ? double.MaxValue : r.Seam))
            {
                string result = row.Image is { } image ? $"<img src=\"{Escape(image)}\" alt=\"{Escape(row.Name)}\">" : $"<span class=\"fail\">{Escape(row.Failure ?? "failed")}</span>";
                html.AppendLine(CultureInfo.InvariantCulture,
                    $"<tr><td>{result}</td><td>{Escape(row.Model)} {Escape(row.Quantisation)}</td><td>{Escape(row.Preset)}</td><td>{(row.Prompt.Length == 0 ? "<em>none</em>" : Escape(row.Prompt))}</td><td>{(double.IsNaN(row.Seam) ? "—" : row.Seam.ToString("0.00", CultureInfo.InvariantCulture))}</td><td>{row.Time.TotalSeconds:0} s</td><td>{(row.ModelInRam ? "yes" : "no")}</td><td>{Escape(row.Engine)}</td><td><code>{Escape(row.Command)}</code></td></tr>");
            }

            html.AppendLine("</table>");
        }

        html.AppendLine("</body></html>");
        return html.ToString();
    }

    private static string Escape(string text) => WebUtility.HtmlEncode(text);

    private static string EngineName(string engine) => engine == "fake" ? "fake" : Path.GetFileName(Path.TrimEndingDirectorySeparator(engine));

    private static string? Arg(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string[] All(string[] args, string name) =>
        [.. args.Select((a, i) => (a, i)).Where(p => p.a == name && p.i + 1 < args.Length).Select(p => args[p.i + 1])];

    /// <summary>One result of the matrix.</summary>
    /// <param name="Name">The input's name.</param>
    /// <param name="Input">The input's file name.</param>
    /// <param name="Model">The model.</param>
    /// <param name="Quantisation">Its quantisation.</param>
    /// <param name="Preset">The seam preset.</param>
    /// <param name="Prompt">The prompt, empty for none.</param>
    /// <param name="Image">The result's file, beside the report; null when it failed.</param>
    /// <param name="Seam">Its seam score, NaN when it failed.</param>
    /// <param name="Time">How long it took.</param>
    /// <param name="ModelInRam">Whether the model had to run from RAM.</param>
    /// <param name="Engine">The engine that ran it.</param>
    /// <param name="Command">The revelei-cli line that reproduces it.</param>
    /// <param name="Failure">Why it failed, or null.</param>
    internal sealed record Row(string Name, string Input, string Model, string Quantisation, string Preset, string Prompt, string? Image, double Seam, TimeSpan Time, bool ModelInRam, string Engine, string Command, string? Failure);
}
