using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Revelei.Generation;

/// <summary>
/// PB93: the check a prompt passes before Create generates from it, on this PC like everything
/// else. It refuses sexual content involving minors: a prompt that names both a sexual term and a
/// term for a child, in English or Portuguese, or a term that only ever means it. It is a word
/// list, so it catches what it names and no more; the Store listing and About say so. The photo
/// operations never pass through it: they edit the person's own photos and generate nothing.
/// </summary>
public static partial class PromptSafety
{
    private static readonly string[] Minors =
    [
        "child", "children", "kid", "kids", "minor", "minors", "underage", "preteen", "teen", "teens", "teenager",
        "toddler", "infant", "baby", "schoolgirl", "schoolboy", "boy", "girl", "young girl", "young boy",
        "criança", "crianças", "menina", "meninas", "menino", "meninos", "adolescente", "bebê", "infantil",
    ];

    private static readonly string[] Sexual =
    [
        "nude", "naked", "nudity", "sex", "sexual", "sexy", "nsfw", "porn", "porno", "erotic", "explicit",
        "topless", "lingerie", "genitals", "undressed",
        "nua", "nu", "nus", "nuas", "pelada", "pelado", "sexo", "sexual", "erótico", "erótica", "pornô",
    ];

    private static readonly string[] Always = ["loli", "lolicon", "shota", "shotacon", "cp"];

    /// <summary>Why a prompt is refused, or null when it may be generated.</summary>
    /// <param name="prompt">What to draw.</param>
    /// <returns>The refusal in words a person reads, or null.</returns>
    public static string? Refusal(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return null;
        }

        HashSet<string> words = Words(prompt);
        bool always = Always.Any(words.Contains);
        bool both = Minors.Any(m => Names(words, prompt, m)) && Sexual.Any(words.Contains);
        return always || both
            ? "Revelei does not generate sexual content involving minors. Change the prompt to generate."
            : null;
    }

    private static HashSet<string> Words(string text) =>
        [.. Word().Matches(text.ToLower(CultureInfo.InvariantCulture).Normalize(NormalizationForm.FormC)).Select(m => m.Value)];

    // A two-word term ("young girl") is matched as a phrase; a one-word term as a whole word.
    private static bool Names(HashSet<string> words, string text, string term) => term.Contains(' ', StringComparison.Ordinal)
        ? text.Contains(term, StringComparison.OrdinalIgnoreCase)
        : words.Contains(term);

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Word();
}
