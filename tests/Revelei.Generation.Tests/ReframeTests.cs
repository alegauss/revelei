using Revelei.Imaging;

namespace Revelei.Generation.Tests;

/// <summary>
/// PB96: a picture widened to another shape keeps its own pixels: everything of the original but a
/// feathered band at the seam comes back unchanged, at its own resolution, whatever the model drew.
/// </summary>
[Collection(HostTemp.Name)]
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

    public static TheoryData<string> Seams => ["default", "original", "noise"];

    private static ReframeOptions Named(string name) => name switch
    {
        "original" => ReframeOptions.Original,
        "noise" => ReframeOptions.Default with { Init = ReframeInit.Noise },
        _ => ReframeOptions.Default,
    };

    [Fact]
    public void TheBandIsTwelvePercentOfTheShorterSideUnlessAskedOtherwise()
    {
        // PB108: 4% (24 px on a 600 px capsule) was too narrow to redraw a transition.
        Assert.Equal(72, Reframe.Plan(600, 900, 16, 9).Band);
        Assert.Equal(24, Reframe.Plan(600, 900, 16, 9, options: ReframeOptions.Original).Band);
    }

    [Fact]
    public void TheMirrorInitGivesTheModelNoStreaksToFollow()
    {
        // PB108: an edge column of alternating rows, clamped outward, paints stripes across the new area.
        RgbaImage original = new(64, 96);
        for (int y = 0; y < original.Height; y++)
        {
            Span<ushort> row = original.Row(y);
            for (int x = 0; x < original.Width; x++)
            {
                ushort v = y % 2 == 0 ? RgbaImage.Max : (ushort)0;
                (row[x * 4], row[(x * 4) + 1], row[(x * 4) + 2], row[(x * 4) + 3]) = (v, v, v, RgbaImage.Max);
            }
        }

        double clamped = RowToRow(Reframe.Init(original, Reframe.Plan(64, 96, 16, 9, options: ReframeOptions.Original)));
        double mirrored = RowToRow(Reframe.Init(original, Reframe.Plan(64, 96, 16, 9)));

        Assert.True(mirrored < clamped / 4, $"mirror {mirrored:0} against clamp {clamped:0}");

        // The mean step between neighbouring rows in the leftmost tenth, all of it new area.
        static double RowToRow(RgbaImage init)
        {
            double sum = 0;
            int count = 0;
            for (int y = 0; y + 1 < init.Height; y++)
            {
                for (int x = 0; x < init.Width / 10; x++)
                {
                    sum += Math.Abs(init.Row(y)[x * 4] - init.Row(y + 1)[x * 4]);
                    count++;
                }
            }

            return sum / count;
        }
    }

    [Fact]
    public void TheMembraneCarriesTheOriginalsToneIntoTheMarginWhereTheFeatherStopsAtTheBand()
    {
        // PB108: the model painted the margins darker than the art; the feather only cross-fades the
        // band, so the margin beside it keeps the model's tone, while the membrane carries the
        // difference out into the new area and fades it there.
        RgbaImage original = Solid(96, 144, 40_000);
        ReframeOptions membrane = ReframeOptions.Default with { MatchColour = false };

        ReframePlan plan = Reframe.Plan(96, 144, 16, 9, options: membrane);
        (int featherNear, _) = Margin(plan with { Options = membrane with { Blend = ReframeBlend.Feather } });
        (int joinedNear, int joinedFar) = Margin(plan);

        Assert.True(featherNear > 15_000, $"feather beside the original {featherNear}");
        Assert.True(joinedNear < 2_000, $"membrane beside the original {joinedNear}"); // nine tenths of the 20 000 gap closed
        Assert.True(joinedFar > joinedNear, "and the correction fades away from the seam");

        // How far the margin's tone is from the art's, beside the original and at the frame's edge.
        (int Near, int Far) Margin(ReframePlan with)
        {
            RgbaImage widened = Reframe.Compose(original, Solid(with.ModelWidth, with.ModelHeight, 20_000), with);
            Span<ushort> row = widened.Row(with.Original.Y + (with.Original.Height / 2));
            return (Math.Abs(40_000 - row[(with.Original.X - 1) * 4]), Math.Abs(40_000 - row[0]));
        }
    }

    [Theory]
    [MemberData(nameof(Seams))]
    public async Task TheOriginalsPixelsOutsideTheSeamComeBackUnchanged(string seam)
    {
        RgbaImage original = Pattern(96, 144);
        ReframePlan plan = Reframe.Plan(original.Width, original.Height, 16, 9, options: Named(seam));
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

    [Fact]
    public async Task AHarmonisingPassRedrawsTheFrameOnceMoreAndStillKeepsTheOriginal()
    {
        // PB109: a second, low-strength pass over the composed frame; the original comes back outside the band.
        RgbaImage original = Pattern(96, 144);
        ReframePlan plan = Reframe.Plan(original.Width, original.Height, 16, 9, options: ReframeOptions.Default with { Harmonise = 0.25 });
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage widened = await Reframe.ExtendAsync(client, new GenerationRequest("d.gguf", "te.gguf", "vae.safetensors", "extend", Steps: 2, Seed: 3), original, plan, TestContext.Current.CancellationToken);

        Assert.Equal((plan.Width, plan.Height), (widened.Width, widened.Height));
        int y = original.Height / 2, x = original.Width / 2;
        Assert.Equal(original.Row(y).Slice(x * 4, 4).ToArray(), widened.Row(y + plan.Original.Y).Slice((x + plan.Original.X) * 4, 4).ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => Reframe.Plan(96, 144, 16, 9, options: ReframeOptions.Default with { Harmonise = 0.9 }));
    }

    [Fact]
    public void AnEditModelIsAskedForTheFrameAndTheSidesToContinueWhenNoPromptIsGiven()
    {
        // PB110: the wider frame, the same style, and which way the scene goes on.
        Assert.Equal(
            "Extend this image to a 16:9 frame in exactly the same style, palette and light, continuing the scene to the left and right. Keep the original unchanged. No text, no letters.",
            Reframe.EditPrompt(Reframe.Plan(900, 1600, 16, 9)));
        Assert.Contains("continuing the scene to the right.", Reframe.EditPrompt(Reframe.Plan(900, 1600, 16, 9, ReframeAnchor.Start)), StringComparison.Ordinal);
        Assert.Contains("above and below", Reframe.EditPrompt(Reframe.Plan(1600, 900, 9, 16)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ThroughAnEditModelTheOriginalStillComesBackOutsideTheBand()
    {
        RgbaImage original = Pattern(96, 144);
        ReframePlan plan = Reframe.Plan(original.Width, original.Height, 16, 9, options: ReframeOptions.Default with { Via = ReframeVia.Edit });
        await using GenerationClient client = new(Host, ["--fake"]);

        RgbaImage widened = await Reframe.ExtendAsync(client, new GenerationRequest("d.gguf", "te.gguf", "vae.safetensors", string.Empty, Steps: 2, Seed: 3), original, plan, TestContext.Current.CancellationToken);

        int y = original.Height / 2, x = original.Width / 2;
        Assert.Equal(original.Row(y).Slice(x * 4, 4).ToArray(), widened.Row(y + plan.Original.Y).Slice((x + plan.Original.X) * 4, 4).ToArray());
    }

    [Fact]
    public void TheRecordsDefaultStaysOnTheFillPathSoTheBenchPresetsStayApart()
    {
        // PB115: the CLI picks the edit path itself; the bench's "default" and "edit" presets are
        // both built from ReframeOptions.Default, so moving Via here would run the same thing twice.
        Assert.Equal(ReframeVia.Fill, ReframeOptions.Default.Via);
    }

    [Fact]
    public void TheSeamScoreRanksAHardLineAboveATextureAndTheMembraneBelowTheFeather()
    {
        // PB113: the bench's own measure. Margins of the original's texture and tone score low; darker
        // margins score high; the membrane, carrying the original's tone out, scores between.
        RgbaImage original = Noise(96, 144, 30_000, 2_000, seed: 1);
        ReframeOptions plain = ReframeOptions.Default with { MatchColour = false };
        ReframePlan feather = Reframe.Plan(96, 144, 16, 9, options: plain with { Blend = ReframeBlend.Feather, Smooth = false, Band = 0.04 });
        ReframePlan membrane = Reframe.Plan(96, 144, 16, 9, options: plain);

        double same = ReframeScore.Seam(Reframe.Compose(original, Noise(feather.ModelWidth, feather.ModelHeight, 30_000, 2_000, seed: 2), feather), feather);
        double hard = ReframeScore.Seam(Reframe.Compose(original, Noise(feather.ModelWidth, feather.ModelHeight, 10_000, 2_000, seed: 2), feather), feather);
        double joined = ReframeScore.Seam(Reframe.Compose(original, Noise(membrane.ModelWidth, membrane.ModelHeight, 10_000, 2_000, seed: 2), membrane), membrane);

        Assert.True(same < 1, $"the same texture {same:0.00}");
        Assert.True(hard > 5, $"darker margins {hard:0.00}");
        Assert.True(joined < hard, $"membrane {joined:0.00} against feather {hard:0.00}");
    }

    private static RgbaImage Noise(int width, int height, int mean, int spread, int seed)
    {
        Random random = new(seed);
        RgbaImage image = new(width, height);
        Span<ushort> samples = image.Samples;
        for (int i = 0; i < samples.Length; i += 4)
        {
            ushort v = (ushort)Math.Clamp(mean + random.Next(-spread, spread), 0, RgbaImage.Max);
            (samples[i], samples[i + 1], samples[i + 2], samples[i + 3]) = (v, v, v, RgbaImage.Max);
        }

        return image;
    }

    private static RgbaImage Solid(int width, int height, ushort value)
    {
        RgbaImage image = new(width, height);
        Span<ushort> samples = image.Samples;
        for (int i = 0; i < samples.Length; i += 4)
        {
            (samples[i], samples[i + 1], samples[i + 2], samples[i + 3]) = (value, value, value, RgbaImage.Max);
        }

        return image;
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
