namespace Revelei.Generation;

/// <summary>
/// PB93: "Report this image" on the Create screen opens a new issue on Revelei's repository, filled
/// with the prompt, the model and the seed. The image is never attached by the app; the person may
/// attach it. Nothing is sent until they submit the page themselves.
/// </summary>
public static class ReportLink
{
    /// <summary>Where reports go.</summary>
    public const string Issues = "https://github.com/alegauss/revelei/issues/new";

    /// <summary>The prefilled new-issue address for a generated image.</summary>
    /// <param name="prompt">Its prompt.</param>
    /// <param name="model">The model that made it.</param>
    /// <param name="seed">Its seed.</param>
    /// <returns>The address.</returns>
    public static Uri For(string prompt, string model, long seed)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        string body = string.Join(
            "\n",
            "What is wrong with this generated image?",
            string.Empty,
            string.Empty,
            "---",
            $"Model: {model}",
            $"Seed: {seed}",
            $"Prompt: {prompt}",
            string.Empty,
            "The image is not attached. Attach it only if you choose to.");
        return new Uri($"{Issues}?labels=generated-report&title={Uri.EscapeDataString("Report: a generated image")}&body={Uri.EscapeDataString(body)}");
    }
}
