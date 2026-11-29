namespace Revelei.Inference;

/// <summary>A text-to-image model on this PC, with the files the engine loads (PB80).</summary>
/// <param name="Name">Its folder name, e.g. z-image-turbo.</param>
/// <param name="Title">The name a person reads.</param>
/// <param name="Quantisation">The quantisation installed.</param>
/// <param name="Transformer">The diffusion model's file.</param>
/// <param name="TextEncoder">The text encoder's file.</param>
/// <param name="Vae">The VAE's file.</param>
/// <param name="Defaults">The steps and guidance it was made for.</param>
/// <param name="Verdict">How it runs here (PB72), or null where the catalog no longer lists it.</param>
/// <param name="Inputs">PB94: what it takes besides a prompt (init, mask, references); null for <see cref="GenerationModels.DefaultInputs"/>.</param>
/// <param name="ClipL">PB95: the CLIP-L encoder of a FLUX.1 model, whose <paramref name="TextEncoder"/> is then empty.</param>
/// <param name="T5xxl">PB95: the T5-XXL encoder of a FLUX.1 model.</param>
/// <param name="Task">PB107: the catalog's task, text-to-image or <see cref="GenerationModels.FillTask"/>; null where it does not say.</param>
public sealed record GenerationModel(
    string Name,
    string Title,
    string Quantisation,
    string Transformer,
    string TextEncoder,
    string Vae,
    ModelDefaults Defaults,
    FitVerdict? Verdict,
    IReadOnlyList<string>? Inputs = null,
    string? ClipL = null,
    string? T5xxl = null,
    string? Task = null)
{
    /// <summary>PB107: whether it was trained to paint margins and holes (FLUX.1 Fill), so it continues an image with no prompt.</summary>
    public bool Fills => Task == GenerationModels.FillTask;
}

/// <summary>
/// PB80: the generation models the Create screen offers: every downloaded model whose
/// installed.json names a transformer, a text encoder and a VAE, each present in the shared
/// folder (PB73). The catalog adds the title, the defaults and the verdict; a model it no longer
/// lists still generates, with the defaults most distilled models take.
/// </summary>
public static class GenerationModels
{
    /// <summary>The defaults for a model the catalog does not describe.</summary>
    public static readonly ModelDefaults Fallback = new(8, 1);

    /// <summary>PB107: the catalog task of a model trained to inpaint and outpaint.</summary>
    public const string FillTask = "fill";

    /// <summary>
    /// PB107: why a reframe with no prompt is refused, or null. A text-to-image model given an empty
    /// prompt invents a scene around the image (a street of parked cars around a painted key art, on
    /// 2026-11-27); only a fill model continues what is there. Until a captioner writes the
    /// description itself, the person writes it, or says with <paramref name="uncaptioned"/> that
    /// they want the model's own guess.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="prompt">The prompt given.</param>
    /// <param name="uncaptioned">Whether --no-caption asked for a reframe with no description.</param>
    /// <returns>The refusal, or null.</returns>
    public static string? ReframeRefusal(GenerationModel model, string? prompt, bool uncaptioned)
    {
        ArgumentNullException.ThrowIfNull(model);
        return string.IsNullOrWhiteSpace(prompt) && !uncaptioned && !model.Fills
            ? $"Reframe with no --prompt on {model.Title}, a text-to-image model, invents a scene around the image. "
                + "Describe the image in --prompt (its style, palette, setting and what lies at each edge being extended), "
                + "or pass --no-caption to reframe without one."
            : null;
    }

    /// <summary>
    /// PB94: what a model takes when the catalog does not say: stable-diffusion.cpp starts from an
    /// image and inpaints under a mask with any model; reference images need edit conditioning.
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultInputs = ["init", "mask"];

    // PB95: the file roles an installed.json may name that this build knows how to load.
    private static readonly HashSet<string> KnownRoles = ["transformer", "text-encoder", "clip-l", "t5xxl", "vae", "meta.json"];

    /// <summary>PB94: why a model cannot take what a request gives it, or null when it can.</summary>
    /// <param name="model">The model.</param>
    /// <param name="init">Whether the request starts from an image.</param>
    /// <param name="mask">Whether it gives a mask.</param>
    /// <param name="references">Whether it gives reference images.</param>
    /// <returns>The refusal, said before anything loads, or null.</returns>
    public static string? Refusal(GenerationModel model, bool init, bool mask, bool references)
    {
        ArgumentNullException.ThrowIfNull(model);
        IReadOnlyList<string> takes = model.Inputs ?? DefaultInputs;
        string? missing = (init && !takes.Contains("init")) ? "a starting image"
            : (mask && !takes.Contains("mask")) ? "a mask"
            : (references && !takes.Contains("references")) ? "reference images"
            : null;
        return mask && !init ? "A mask needs a starting image to paint into."
            : missing is null ? null
            : $"{model.Title} cannot take {missing}.";
    }

    /// <summary>
    /// The generation model to offer a PC that has none: the first in the catalog that runs well
    /// here, else the first that runs at all, each in its recommended quantisation (PB72).
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="machine">This PC.</param>
    /// <returns>The model, its quantisation and verdict, or null when none fits.</returns>
    public static (ManifestModel Model, string Quantisation, FitVerdict Verdict)? Recommend(ModelManifest catalog, MachineProfile machine)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        (ManifestModel Model, string Quantisation, FitVerdict Verdict)[] fits = [.. catalog.Models
            .Where(m => m.Kind == ModelKind.Diffusion)
            .Select(m => (Model: m, Fit: HardwareFit.Recommend(m, machine)))
            .Where(m => m.Fit is not null)
            .Select(m => (m.Model, m.Fit!.Value.Quantisation, m.Fit.Value.Verdict))];
        return fits.Length == 0 ? null : fits.FirstOrDefault(f => f.Verdict.Fit == Fit.RunsWell) is { Model: not null } well ? well : fits[0];
    }

    /// <summary>PB114: the file in the models folder naming the default model, shared by the CLI and Create.</summary>
    public const string DefaultFile = "default-model.txt";

    /// <summary>PB114: the default model named in the models folder, or null when none is.</summary>
    /// <param name="root">The models folder.</param>
    /// <returns>The model's folder name, or null.</returns>
    public static string? StoredDefault(string root)
    {
        try
        {
            string file = Path.Combine(root, DefaultFile);
            return File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 } name ? name : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>PB114: names the default model, for `models default` and a pick in Create.</summary>
    /// <param name="root">The models folder.</param>
    /// <param name="name">The model's folder name.</param>
    public static void SetDefault(string root, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Directory.CreateDirectory(root);
        string file = Path.Combine(root, DefaultFile);
        string temporary = file + ".tmp";
        File.WriteAllText(temporary, name.Trim());
        File.Move(temporary, file, overwrite: true);
    }

    /// <summary>
    /// PB114: the model used when none is named. Folder order made the default move whenever a model
    /// was installed, so a batch switched model mid-run. The named default wins; with none, or one no
    /// longer installed, the catalog's order picks as <see cref="Recommend"/> does (the first that runs
    /// well, else the first that runs) and that pick is written down, so a later install cannot move
    /// it. When the default cannot do the operation (<paramref name="can"/>), the same order picks
    /// among those that can, without writing it down.
    /// </summary>
    /// <param name="installed">The installed models.</param>
    /// <param name="root">The models folder the default is kept in.</param>
    /// <param name="catalog">The catalog, whose order ranks the models.</param>
    /// <param name="can">Whether a model can do the operation; null for any.</param>
    /// <returns>The model, or null when none is installed or none can.</returns>
    public static GenerationModel? Default(IReadOnlyList<GenerationModel> installed, string root, ModelManifest catalog, Func<GenerationModel, bool>? can = null)
    {
        ArgumentNullException.ThrowIfNull(installed);
        ArgumentNullException.ThrowIfNull(catalog);
        if (installed.Count == 0)
        {
            return null;
        }

        can ??= _ => true;
        GenerationModel? chosen = StoredDefault(root) is { } stored ? installed.FirstOrDefault(m => m.Name == stored) : null;
        if (chosen is null)
        {
            chosen = Ranked(installed, catalog).First();
            try
            {
                SetDefault(root, chosen.Name);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A read-only models folder still generates; the default is then re-derived each run.
            }
        }

        return can(chosen) ? chosen : Ranked(installed.Where(can), catalog).FirstOrDefault();
    }

    // Recommend's order over what is installed: runs well, then runs at all, then does not fit; each in catalog order.
    private static IEnumerable<GenerationModel> Ranked(IEnumerable<GenerationModel> models, ModelManifest catalog)
    {
        List<string> order = [.. catalog.Models.Select(m => m.Name)];
        return models
            .OrderBy(m => m.Verdict?.Fit switch { Fit.RunsWell => 0, Fit.DoesNotFit => 2, _ => 1 })
            .ThenBy(m => order.IndexOf(m.Name) is >= 0 and var at ? at : int.MaxValue)
            .ThenBy(m => m.Name, StringComparer.Ordinal);
    }

    /// <summary>The installed generation models, by name.</summary>
    /// <param name="root">The folder downloads go to.</param>
    /// <param name="catalog">The catalog.</param>
    /// <param name="machine">This PC, for the verdict.</param>
    /// <returns>The models.</returns>
    public static IReadOnlyList<GenerationModel> Installed(string root, ModelManifest catalog, MachineProfile machine)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!Directory.Exists(root))
        {
            return [];
        }

        string shared = Path.Combine(root, ModelDownloads.SharedFolder);
        List<GenerationModel> found = [];
        foreach (string folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            // PB95: one LLM encoder, or FLUX.1's CLIP-L and T5-XXL; a role this build does not know
            // means a newer Revelei is needed, so the model is not offered rather than run without it.
            if (InstalledRecord.Read(folder) is not { } record
                || record.Files.Keys.Any(role => !KnownRoles.Contains(role))
                || !record.Files.TryGetValue("transformer", out string? transformer)
                || !record.Files.TryGetValue("vae", out string? vae))
            {
                continue;
            }

            string? encoder = record.Files.GetValueOrDefault("text-encoder");
            string? clipL = record.Files.GetValueOrDefault("clip-l");
            string? t5xxl = record.Files.GetValueOrDefault("t5xxl");
            if (encoder is null && (clipL is null || t5xxl is null))
            {
                continue;
            }

            string[] paths = [.. new[] { transformer, vae, encoder, clipL, t5xxl }.OfType<string>().Select(f => Path.Combine(shared, f))];
            if (!paths.All(File.Exists))
            {
                continue; // A file went missing, or a removal is under way: offering it would fail at load.
            }

            string name = Path.GetFileName(folder);
            ManifestModel? listed = catalog.Model(name);
            FitVerdict? verdict = listed?.Quantisations?.GetValueOrDefault(record.Quantisation) is { } quantisation
                ? HardwareFit.Judge(quantisation, machine, installed: true)
                : null;
            found.Add(new GenerationModel(
                name, FirstUse.NameOf(name), record.Quantisation, Path.Combine(shared, transformer),
                encoder is null ? string.Empty : Path.Combine(shared, encoder), Path.Combine(shared, vae),
                listed?.Defaults ?? Fallback, verdict, listed?.Inputs,
                clipL is null ? null : Path.Combine(shared, clipL), t5xxl is null ? null : Path.Combine(shared, t5xxl), listed?.Task));
        }

        return found;
    }
}
