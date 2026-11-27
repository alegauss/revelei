using System.Text.RegularExpressions;

namespace Revelei.Architecture.Tests;

/// <summary>
/// PB91: build/msix/store-listing.md is the Store listing's source, read by build/store-listing-lib.ps1
/// with these same patterns. Each language keeps the shape the scripts read, the Store's limits, and
/// the statement that GFPGAN and RMBG-1.4 are non-commercial.
/// </summary>
public sealed partial class StoreListingTests
{
    private static readonly string Listing = File.ReadAllText(Path.Combine(Repository.Root, "build", "msix", "store-listing.md")).Replace("\r\n", "\n", StringComparison.Ordinal);

    public static TheoryData<string, string> Languages => new()
    {
        { "en-us", "non-commercial" },
        { "pt-br", "não comercial" },
    };

    [Theory]
    [MemberData(nameof(Languages))]
    public void EachLanguageKeepsTheShapeTheLimitsAndTheLicenseStatement(string code, string nonCommercial)
    {
        Match section = Section().Matches(Listing).FirstOrDefault(m => m.Groups[1].Value == code)
            ?? throw new InvalidOperationException($"store-listing.md has no ({code}) section");
        string body = section.Groups[2].Value;
        string[] blocks = [.. Block().Matches(body).Select(m => m.Groups[1].Value.Trim())];
        string[] labels = [.. Label().Matches(body).Select(m => m.Groups[1].Value.Trim())];

        Assert.Equal(4, blocks.Length);
        Assert.Equal(6, labels.Length);
        Assert.InRange(blocks[0].Replace('\n', ' ').Length, 1, 1000);
        Assert.InRange(blocks[1].Length, 200, 10000);
        Assert.Contains("GFPGAN", blocks[1], StringComparison.Ordinal);
        Assert.Contains("RMBG-1.4", blocks[1], StringComparison.Ordinal);
        Assert.Contains(nonCommercial, blocks[1], StringComparison.Ordinal);

        string[] features = [.. blocks[2].Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal))];
        Assert.InRange(features.Length, 1, 20);
        Assert.All(features, f => Assert.InRange(f.Length - 2, 1, 200));
        Assert.InRange(labels[0].Split(',').Length, 1, 7);
        Assert.All(blocks[3].Split('\n').Where(l => Regex.IsMatch(l, @"^\d+\. ")), c => Assert.Contains(" | ", c, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"^## [^\n]*\(([a-z]{2}-[a-z]{2})\)\n(.*?)(?=^## |\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Section();

    [GeneratedRegex(@"^\*\*[^*\n:]+\*\*\n\n(.*?)(?=^\*\*|\z)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Block();

    [GeneratedRegex(@"^\*\*[^*\n]+?:\*\* (.+)$", RegexOptions.Multiline)]
    private static partial Regex Label();
}
