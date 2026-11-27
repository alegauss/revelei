using System.Windows;
using Revelei.Inference;

namespace Revelei.App.Tests;

/// <summary>PB85: a card's quantisation picker, which decides what Download fetches and what the card says.</summary>
public sealed class ModelCardRowTests
{
    private const long GB = 1L << 30;

    private static readonly QuantisationChoice Q4 = new("q4", 6 * GB, new FitVerdict(Fit.RunsWell, "Fits in the GPU's 8 GB of video memory."), Recommended: true);
    private static readonly QuantisationChoice Q8 = new("q8", 12 * GB, new FitVerdict(Fit.RunsSlower, "Needs 12 GB of video memory and the GPU has 8 GB.", 2.5), Recommended: false);
    private static readonly QuantisationChoice Huge = new("f16", 40 * GB, new FitVerdict(Fit.DoesNotFit, "Needs 20 GB more RAM than this PC's 64 GB."), Recommended: false);

    private static ModelCard Card(bool installed = false) => new(
        "tiny-diffusion", "Tiny Diffusion", "Generate", "Apache-2.0", false, "q4", Q4.Verdict, Q4.DownloadBytes, installed ? 6 * GB : 0,
        installed, false, installed ? "1" : null, null, null, Choices: [Q4, Q8, Huge]);

    [Fact]
    public void ChoosingAnotherQuantisationChangesTheSizeTheVerdictAndTheDownload()
    {
        ModelCardRow row = new(Card(), null, running: false);
        List<string> changed = [];
        row.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        Assert.Equal((Q4, "q4", Visibility.Visible), (row.Chosen, row.DownloadQuantisation, row.QuantisationVisibility));
        row.Chosen = Q8;

        Assert.Equal("q8", row.DownloadQuantisation);
        Assert.Matches(@"^Generate · 12[.,]0 GB to download · q8 · Apache-2\.0$", row.Detail);
        Assert.StartsWith("Runs, slower: Needs 12 GB", row.Fit, StringComparison.Ordinal);
        Assert.Contains(nameof(ModelCardRow.Detail), changed);
        Assert.Contains(nameof(ModelCardRow.Fit), changed);
    }

    [Fact]
    public void AQuantisationThatDoesNotFitCannotBeDownloaded()
    {
        ModelCardRow row = new(Card(), null, running: false) { Chosen = Huge };

        Assert.Equal(Visibility.Collapsed, row.DownloadVisibility);
    }

    [Fact]
    public void AnInstalledModelShowsNoPickerAndKeepsItsQuantisation()
    {
        ModelCardRow row = new(Card(installed: true), null, running: false);

        Assert.Equal(Visibility.Collapsed, row.QuantisationVisibility);
        Assert.Equal("q4", row.DownloadQuantisation);
    }
}
