namespace Revelei.Generation;

/// <summary>
/// PB76: the one image a speed test makes, the same on every PC and every run, so the time it
/// takes compares a model with itself across machines, engines and versions: a fixed prompt and
/// seed at 1024 x 1024, with the model's own steps and guidance.
/// </summary>
public static class SpeedTest
{
    /// <summary>What the test image shows.</summary>
    public const string Prompt = "A lighthouse on a rocky coast at dusk, waves breaking, warm light in the window, photograph";

    /// <summary>The seed it is made with.</summary>
    public const long Seed = 1;

    /// <summary>Its side, in pixels.</summary>
    public const int Side = 1024;

    /// <summary>The request a speed test sends for a model's files.</summary>
    /// <param name="transformer">The diffusion model's file.</param>
    /// <param name="textEncoder">The text encoder's file.</param>
    /// <param name="vae">The VAE's file.</param>
    /// <param name="steps">The model's own steps.</param>
    /// <param name="guidance">The model's own guidance.</param>
    /// <param name="offload">Whether the model runs here only from RAM.</param>
    /// <returns>The request.</returns>
    public static GenerationRequest Request(string transformer, string textEncoder, string vae, int steps, float guidance, bool offload) =>
        new(transformer, textEncoder, vae, Prompt, Side, Side, steps, guidance, Seed, offload);
}
