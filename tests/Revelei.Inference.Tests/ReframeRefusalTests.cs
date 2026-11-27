namespace Revelei.Inference.Tests;

/// <summary>
/// PB107: a reframe with no prompt is refused on a text-to-image model, which invents a scene
/// around the image, and allowed on a fill model, which continues it, or when asked for.
/// </summary>
public sealed class ReframeRefusalTests
{
    private static GenerationModel Model(string? task) =>
        new("m", "Some Model", "q4", "t", "te", "v", GenerationModels.Fallback, null, null, null, null, task);

    [Theory]
    [InlineData("text-to-image", null, false, true)]
    [InlineData("text-to-image", "  ", false, true)]
    [InlineData(null, "", false, true)]
    [InlineData("text-to-image", "a painted field", false, false)]
    [InlineData("text-to-image", null, true, false)]
    [InlineData(GenerationModels.FillTask, null, false, false)]
    public void OnlyAnEmptyPromptOnAModelThatDoesNotFillIsRefused(string? task, string? prompt, bool uncaptioned, bool refused) =>
        Assert.Equal(refused, GenerationModels.ReframeRefusal(Model(task), prompt, uncaptioned) is not null);

    [Fact]
    public void TheRefusalSaysWhatToDescribeAndHowToGoOnWithout()
    {
        string said = GenerationModels.ReframeRefusal(Model("text-to-image"), null, uncaptioned: false)!;

        Assert.Contains("Some Model", said, StringComparison.Ordinal);
        Assert.Contains("--no-caption", said, StringComparison.Ordinal);
        Assert.Contains("what lies at each edge", said, StringComparison.Ordinal);
    }
}
