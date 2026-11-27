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
public sealed record GenerationModel(
    string Name,
    string Title,
    string Quantisation,
    string Transformer,
    string TextEncoder,
    string Vae,
    ModelDefaults Defaults,
    FitVerdict? Verdict,
    IReadOnlyList<string>? Inputs = null);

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

    /// <summary>
    /// PB94: what a model takes when the catalog does not say: stable-diffusion.cpp starts from an
    /// image and inpaints under a mask with any model; reference images need edit conditioning.
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultInputs = ["init", "mask"];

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
            if (InstalledRecord.Read(folder) is not { } record
                || !record.Files.TryGetValue("transformer", out string? transformer)
                || !record.Files.TryGetValue("text-encoder", out string? encoder)
                || !record.Files.TryGetValue("vae", out string? vae))
            {
                continue;
            }

            string[] paths = [Path.Combine(shared, transformer), Path.Combine(shared, encoder), Path.Combine(shared, vae)];
            if (!paths.All(File.Exists))
            {
                continue; // A file went missing, or a removal is under way: offering it would fail at load.
            }

            string name = Path.GetFileName(folder);
            ManifestModel? listed = catalog.Model(name);
            FitVerdict? verdict = listed?.Quantisations?.GetValueOrDefault(record.Quantisation) is { } quantisation
                ? HardwareFit.Judge(quantisation, machine, installed: true)
                : null;
            found.Add(new GenerationModel(name, FirstUse.NameOf(name), record.Quantisation, paths[0], paths[1], paths[2], listed?.Defaults ?? Fallback, verdict, listed?.Inputs));
        }

        return found;
    }
}
