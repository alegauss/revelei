using Revelei.Imaging;

namespace Revelei.Generation;

/// <summary>Where the original sits in the widened frame.</summary>
public enum ReframeAnchor
{
    /// <summary>In the middle, the new area split on both sides.</summary>
    Centre,

    /// <summary>Against the left (or top) edge.</summary>
    Start,

    /// <summary>Against the right (or bottom) edge.</summary>
    End,
}

/// <summary>How a picture is widened: the frame at full resolution, where the original sits, and the size the model runs at.</summary>
/// <param name="Width">The full frame's columns.</param>
/// <param name="Height">The full frame's rows.</param>
/// <param name="Original">Where the original sits in it, at its own resolution.</param>
/// <param name="ModelWidth">The columns the model generates, a multiple of 16 near one megapixel.</param>
/// <param name="ModelHeight">The rows the model generates.</param>
/// <param name="Band">How far inside the original's edge the model may repaint, feathered, so the seam is redrawn.</param>
public sealed record ReframePlan(int Width, int Height, PixelRect Original, int ModelWidth, int ModelHeight, int Band);

/// <summary>
/// PB96: widens a picture to another shape by outpainting, keeping every pixel of the original
/// that is not on the seam. The frame keeps the original's resolution along its fixed side; the
/// model sees a canvas near one megapixel with the original scaled into it, the new area filled
/// from the nearest edge, and a mask that is white over the new area and feathers to black a band
/// inside the original's edge. Its result is scaled back to the full frame and the original's
/// pixels pasted over everything the mask keeps, so the source art is extended, never altered.
/// The fill model the outpaint wants (FLUX.1 Fill, PB95) is the catalog's; any model that takes an
/// init image and a mask runs it (PB94).
/// </summary>
public static class Reframe
{
    private const double Megapixel = 1024 * 1024;

    /// <summary>The plan for widening an image to an aspect.</summary>
    /// <param name="width">The original's columns.</param>
    /// <param name="height">The original's rows.</param>
    /// <param name="aspectWidth">The target aspect's width, e.g. 16.</param>
    /// <param name="aspectHeight">The target aspect's height, e.g. 9.</param>
    /// <param name="anchor">Where the original sits.</param>
    /// <returns>The plan.</returns>
    public static ReframePlan Plan(int width, int height, int aspectWidth, int aspectHeight, ReframeAnchor anchor = ReframeAnchor.Centre)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(aspectWidth, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(aspectHeight, 1);
        double aspect = (double)aspectWidth / aspectHeight;
        bool wider = aspect >= (double)width / height;
        int frameWidth = wider ? Math.Max(width, (int)Math.Round(height * aspect)) : width;
        int frameHeight = wider ? height : Math.Max(height, (int)Math.Round(width / aspect));
        int spareX = frameWidth - width, spareY = frameHeight - height;
        int x = anchor switch { ReframeAnchor.Start => 0, ReframeAnchor.End => spareX, _ => spareX / 2 };
        int y = anchor switch { ReframeAnchor.Start => 0, ReframeAnchor.End => spareY, _ => spareY / 2 };

        double scale = Math.Sqrt(Megapixel / ((double)frameWidth * frameHeight));
        int modelWidth = Math.Max(64, (int)Math.Round(frameWidth * scale / 16) * 16);
        int modelHeight = Math.Max(64, (int)Math.Round(frameHeight * scale / 16) * 16);
        int band = Math.Max(8, (int)Math.Round(Math.Min(width, height) * 0.04));
        return new ReframePlan(frameWidth, frameHeight, new PixelRect(x, y, width, height), modelWidth, modelHeight, band);
    }

    /// <summary>The canvas the model starts from: the original in place and the new area filled from its nearest edge, at the model's size.</summary>
    /// <param name="original">The original.</param>
    /// <param name="plan">The plan.</param>
    /// <returns>The init image.</returns>
    public static RgbaImage Init(RgbaImage original, ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(plan);
        RgbaImage frame = new(plan.Width, plan.Height);
        PixelRect o = plan.Original;
        for (int y = 0; y < plan.Height; y++)
        {
            ReadOnlySpan<ushort> source = original.Row(Math.Clamp(y - o.Y, 0, o.Height - 1));
            Span<ushort> target = frame.Row(y);
            for (int x = 0; x < plan.Width; x++)
            {
                int from = Math.Clamp(x - o.X, 0, o.Width - 1) * 4;
                source.Slice(from, 4).CopyTo(target.Slice(x * 4, 4));
            }
        }

        return ImageResampler.Resize(frame, plan.ModelWidth, plan.ModelHeight);
    }

    /// <summary>The mask at the model's size: white where it may paint, black where the original is kept.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The mask, grey in R, G and B.</returns>
    public static RgbaImage Mask(ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        RgbaImage full = new(plan.Width, plan.Height);
        Fill(full, (x, y) => Paintable(plan, x, y));
        return ImageResampler.Resize(full, plan.ModelWidth, plan.ModelHeight);
    }

    /// <summary>The widened picture: the model's result at full resolution, with the original's pixels pasted over everything the mask keeps.</summary>
    /// <param name="original">The original.</param>
    /// <param name="generated">What the model made, at the model's size.</param>
    /// <param name="plan">The plan.</param>
    /// <returns>The picture at the frame's full resolution.</returns>
    public static RgbaImage Compose(RgbaImage original, RgbaImage generated, ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(generated);
        ArgumentNullException.ThrowIfNull(plan);
        RgbaImage result = ImageResampler.Resize(generated, plan.Width, plan.Height);
        PixelRect o = plan.Original;
        for (int y = 0; y < o.Height; y++)
        {
            ReadOnlySpan<ushort> source = original.Row(y);
            Span<ushort> target = result.Row(o.Y + y);
            for (int x = 0; x < o.Width; x++)
            {
                float paint = Paintable(plan, o.X + x, o.Y + y);
                for (int c = 0; c < 4; c++)
                {
                    int at = ((o.X + x) * 4) + c;
                    target[at] = paint <= 0 ? source[(x * 4) + c] : (ushort)MathF.Round((source[(x * 4) + c] * (1 - paint)) + (target[at] * paint));
                }
            }
        }

        return result;
    }

    /// <summary>Generates the widened picture through a client: the init and mask go as PNG files beside the request.</summary>
    /// <param name="client">The client.</param>
    /// <param name="model">The request carrying the model, prompt, steps, guidance and seed; its size, inputs and strength are set here.</param>
    /// <param name="original">The original.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="cancellation">Stops it.</param>
    /// <returns>The picture at full resolution.</returns>
    public static async Task<RgbaImage> ExtendAsync(GenerationClient client, GenerationRequest model, RgbaImage original, ReframePlan plan, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(model);
        string folder = Path.Combine(Path.GetTempPath(), $"revelei-reframe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string init = Path.Combine(folder, "init.png"), mask = Path.Combine(folder, "mask.png");
            ImageEncoder.Save(Init(original, plan), init, new EncodeOptions(ImageFormat.Png));
            ImageEncoder.Save(Mask(plan), mask, new EncodeOptions(ImageFormat.Png));
            GenerationRequest request = model with { Width = plan.ModelWidth, Height = plan.ModelHeight, InitImage = init, Mask = mask, Strength = 1 };
            RgbaImage generated = await client.GenerateAsync(request, null, cancellation).ConfigureAwait(false);
            return Compose(original, generated, plan);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // 1 over the new area, 0 deep inside the original, and rising to 1 across the band at its edge.
    private static float Paintable(ReframePlan plan, int x, int y)
    {
        PixelRect o = plan.Original;
        if (x < o.X || y < o.Y || x >= o.X + o.Width || y >= o.Y + o.Height)
        {
            return 1;
        }

        // Only the edges that meet new area are seams; an edge on the frame's border is not.
        int inside = int.MaxValue;
        if (o.X > 0)
        {
            inside = Math.Min(inside, x - o.X);
        }

        if (o.X + o.Width < plan.Width)
        {
            inside = Math.Min(inside, o.X + o.Width - 1 - x);
        }

        if (o.Y > 0)
        {
            inside = Math.Min(inside, y - o.Y);
        }

        if (o.Y + o.Height < plan.Height)
        {
            inside = Math.Min(inside, o.Y + o.Height - 1 - y);
        }

        return inside >= plan.Band ? 0 : 1 - ((float)inside / plan.Band);
    }

    private static void Fill(RgbaImage image, Func<int, int, float> value)
    {
        for (int y = 0; y < image.Height; y++)
        {
            Span<ushort> row = image.Row(y);
            for (int x = 0; x < image.Width; x++)
            {
                ushort v = (ushort)MathF.Round(value(x, y) * RgbaImage.Max);
                row[x * 4] = row[(x * 4) + 1] = row[(x * 4) + 2] = v;
                row[(x * 4) + 3] = RgbaImage.Max;
            }
        }
    }
}
