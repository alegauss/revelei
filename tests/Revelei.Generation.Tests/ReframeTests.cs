using Revelei.Imaging;

namespace Revelei.Generation.Tests;

/// <summary>
/// PB96: a picture widened to another shape keeps its own pixels: everything of the original but a
/// feathered band at the seam comes back unchanged, at its own resolution, whatever the model drew.
/// </summary>
public sealed class ReframeTests
{
    private static readonly string Host = Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe");

    [Fact]
    public void APortraitBecomes16By9AtItsOwnHeightWithTheOriginalCentred()
    {
        ReframePlan plan = Reframe.Plan(600, 900, 16, 9);

        Assert.Equal((1600, 900), (plan.Width, plan.Height));
        Assert.Equal(new PixelRect(500, 0, 600, 900), plan.Original);
        Assert.Equal(0, plan.ModelWidth % 16);
        Assert.Equal(0, plan.ModelHeight % 16);
        Assert.InRange(plan.ModelWidth * plan.ModelHeight, 900_000, 1_200_000);
        Assert.Equal(new PixelRect(0, 0, 600, 900), Reframe.Plan(600, 900, 16, 9, ReframeAnchor.Start).Original);
        Assert.Equal(new PixelRect(1000, 0, 600, 900), Reframe.Plan(600, 900, 16, 9, ReframeAnchor.End).Original);
    }

    [Fact]
    public void TheMaskPaintsTheNewAreaAndKeepsTheOriginalsMiddle()
    {
        ReframePlan plan = Reframe.Plan(600, 900, 16, 9);
        RgbaImage mask = Reframe.Mask(plan);

        Assert.Equal(RgbaImage.Max, mask.Row(mask.Height / 2)[0]);
        Assert.Equal(0, mask.Row(mask.Height / 2)[(mask.Width / 2) * 4]);
    }

    [Fact]
    public async Task TheOriginalsPixelsOutsideTheSeamComeBackUnchanged()
    {
        RgbaImage original = Pattern(96, 144);
        ReframePlan plan = Reframe.Plan(original.Width, original.Height, 16, 9);
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage widened = await Reframe.ExtendAsync(client, new GenerationRequest("d.gguf", "te.gguf", "vae.safetensors", "extend", Steps: 2, Seed: 3), original, plan, TestContext.Current.CancellationToken);

        Assert.Equal((plan.Width, plan.Height), (widened.Width, widened.Height));
        for (int y = 0; y < original.Height; y++)
        {
            for (int x = plan.Band; x < original.Width - plan.Band; x++)
            {
                Assert.Equal(original.Row(y).Slice(x * 4, 4).ToArray(), widened.Row(y + plan.Original.Y).Slice((x + plan.Original.X) * 4, 4).ToArray());
            }
        }
    }

    private static RgbaImage Pattern(int width, int height)
    {
        RgbaImage image = new(width, height);
        for (int y = 0; y < height; y++)
        {
            Span<ushort> row = image.Row(y);
            for (int x = 0; x < width; x++)
            {
                (row[x * 4], row[(x * 4) + 1], row[(x * 4) + 2], row[(x * 4) + 3]) = ((ushort)(x * 600), (ushort)(y * 400), (ushort)((x ^ y) * 300), RgbaImage.Max);
            }
        }

        return image;
    }
}
