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

/// <summary>PB110: which kind of model widens the picture.</summary>
public enum ReframeVia
{
    /// <summary>Outpainting: the padded canvas and a mask, for a fill model or any that inpaints.</summary>
    Fill,

    /// <summary>
    /// An edit model (FLUX.2 klein, Kontext): the padded canvas, the original as a reference image to
    /// keep its style and subjects, and a prompt asking for the wider frame.
    /// </summary>
    Edit,
}

/// <summary>PB108: what the new area starts from before the model paints it.</summary>
public enum ReframeInit
{
    /// <summary>The nearest edge pixel, repeated: streaks the model follows, and near-mirrored sides (PB96's).</summary>
    Clamp,

    /// <summary>The original reflected at its edge and heavily blurred: its colours and light, none of its lines.</summary>
    Mirror,

    /// <summary>Noise around the mean colour of the original's border.</summary>
    Noise,
}

/// <summary>PB108: how the model's margins are joined to the original across the band.</summary>
public enum ReframeBlend
{
    /// <summary>A cross-fade over the band alone (PB96's).</summary>
    Feather,

    /// <summary>
    /// The generated side shifted, row by row (or column by column), by its difference from the
    /// original at the seam, fading out with distance: a one-dimensional gradient-domain blend, so a
    /// step in tone becomes a slope no eye follows.
    /// </summary>
    Membrane,
}

/// <summary>
/// PB108: the choices that make or hide a reframe's seam, each one switchable so the reframe
/// benchmark (PB113) can compare them. The defaults are what removed the line on the Jogarei key
/// arts; <see cref="Original"/> is PB96's, kept for comparison.
/// </summary>
/// <param name="Band">The band inside the original's edge the model may repaint, as a share of its shorter side.</param>
/// <param name="Smooth">Whether the band falls off on a smoothstep rather than a straight line.</param>
/// <param name="Init">What the new area starts from.</param>
/// <param name="MatchColour">Whether the new area's mean and contrast are matched to the original's band before compositing.</param>
/// <param name="Blend">How the two are joined.</param>
/// <param name="Harmonise">
/// PB109: the strength of a second, img2img pass over the composed frame, so the model redraws the
/// whole picture once with every part in view and the margins take the original's light, grain and
/// sharpness; the original is pasted back outside the band afterwards. Null makes one pass; the
/// second costs about the first's time again. Off until the reframe benchmark (PB113) picks a strength.
/// </param>
/// <param name="Via">PB110: outpaint with a fill model, or redraw the frame with an edit model and the original as a reference.</param>
public sealed record ReframeOptions(double Band = 0.12, bool Smooth = true, ReframeInit Init = ReframeInit.Mirror, bool MatchColour = true, ReframeBlend Blend = ReframeBlend.Membrane, double? Harmonise = null, ReframeVia Via = ReframeVia.Fill)
{
    /// <summary>The lowest harmonising strength worth a pass.</summary>
    public const double HarmoniseMin = 0.05;

    /// <summary>The highest: above it the second pass redraws the art rather than evening it out.</summary>
    public const double HarmoniseMax = 0.6;

    /// <summary>The defaults.</summary>
    public static readonly ReframeOptions Default = new();

    /// <summary>PB96's choices: a 4% band, linear, edge-clamped init, no matching, a feather.</summary>
    public static readonly ReframeOptions Original = new(0.04, Smooth: false, ReframeInit.Clamp, MatchColour: false, ReframeBlend.Feather);
}

/// <summary>How a picture is widened: the frame at full resolution, where the original sits, and the size the model runs at.</summary>
/// <param name="Width">The full frame's columns.</param>
/// <param name="Height">The full frame's rows.</param>
/// <param name="Original">Where the original sits in it, at its own resolution.</param>
/// <param name="ModelWidth">The columns the model generates, a multiple of 16 near one megapixel.</param>
/// <param name="ModelHeight">The rows the model generates.</param>
/// <param name="Band">How far inside the original's edge the model may repaint, feathered, so the seam is redrawn.</param>
/// <param name="Options">PB108: how the seam is made; null for <see cref="ReframeOptions.Default"/>.</param>
/// <param name="Aspect">PB110: the aspect asked for, e.g. (16, 9), which the frame's rounded size only approximates.</param>
public sealed record ReframePlan(int Width, int Height, PixelRect Original, int ModelWidth, int ModelHeight, int Band, ReframeOptions? Options = null, (int Width, int Height)? Aspect = null)
{
    /// <summary>The options in force.</summary>
    public ReframeOptions Choices => Options ?? ReframeOptions.Default;
}

/// <summary>
/// PB96: widens a picture to another shape by outpainting, keeping every pixel of the original
/// that is not on the seam. The frame keeps the original's resolution along its fixed side; the
/// model sees a canvas near one megapixel with the original scaled into it, the new area filled
/// (PB108: by default a blurred reflection of the original, not the edge's streaks), and a mask that
/// is white over the new area and falls to black across a band inside the original's edge. Its
/// result is scaled back to the full frame, matched to the original's colour over the band, shifted
/// at the seam so the two meet, and the original's pixels pasted over everything the mask keeps, so
/// the source art is extended, never altered. Each of those choices is a <see cref="ReframeOptions"/>.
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
    /// <param name="options">PB108: how the seam is made; null for the defaults.</param>
    /// <returns>The plan.</returns>
    public static ReframePlan Plan(int width, int height, int aspectWidth, int aspectHeight, ReframeAnchor anchor = ReframeAnchor.Centre, ReframeOptions? options = null)
    {
        options ??= ReframeOptions.Default;
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Band, 0.01);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.Band, 0.5);
        if (options.Harmonise is { } strength)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(strength, ReframeOptions.HarmoniseMin);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(strength, ReframeOptions.HarmoniseMax);
        }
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
        int band = Math.Max(8, (int)Math.Round(Math.Min(width, height) * options.Band));
        return new ReframePlan(frameWidth, frameHeight, new PixelRect(x, y, width, height), modelWidth, modelHeight, band, options, (aspectWidth, aspectHeight));
    }

    /// <summary>The canvas the model starts from: the original in place and the new area filled as the plan's options say, at the model's size.</summary>
    /// <param name="original">The original.</param>
    /// <param name="plan">The plan.</param>
    /// <returns>The init image.</returns>
    public static RgbaImage Init(RgbaImage original, ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(plan);
        ReframeInit init = plan.Choices.Init;
        RgbaImage frame = new(plan.Width, plan.Height);
        PixelRect o = plan.Original;
        ushort[] mean = init == ReframeInit.Noise ? BorderMean(original) : [];
        Random noise = new(0); // The same init for the same picture, so a seed means the same image.
        for (int y = 0; y < plan.Height; y++)
        {
            ReadOnlySpan<ushort> source = original.Row(Source(y - o.Y, o.Height, init));
            Span<ushort> target = frame.Row(y);
            for (int x = 0; x < plan.Width; x++)
            {
                bool inside = x >= o.X && x < o.X + o.Width && y >= o.Y && y < o.Y + o.Height;
                if (init == ReframeInit.Noise && !inside)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        target[(x * 4) + c] = (ushort)Math.Clamp(mean[c] + ((noise.NextDouble() - 0.5) * 0.3 * RgbaImage.Max), 0, RgbaImage.Max);
                    }

                    target[(x * 4) + 3] = RgbaImage.Max;
                    continue;
                }

                source.Slice(Source(x - o.X, o.Width, init) * 4, 4).CopyTo(target.Slice(x * 4, 4));
            }
        }

        RgbaImage scaled = ImageResampler.Resize(frame, plan.ModelWidth, plan.ModelHeight);
        if (init == ReframeInit.Clamp)
        {
            return scaled;
        }

        // Blur the new area hard, so the model gets the colours and the light and no lines to follow;
        // the original's own area stays sharp, as the model is to keep it.
        RgbaImage blurred = Blur(scaled, Math.Max(4, Math.Max(plan.ModelWidth, plan.ModelHeight) / 24));
        double sx = (double)plan.ModelWidth / plan.Width, sy = (double)plan.ModelHeight / plan.Height;
        int left = (int)Math.Floor(o.X * sx), right = (int)Math.Ceiling((o.X + o.Width) * sx);
        int top = (int)Math.Floor(o.Y * sy), bottom = (int)Math.Ceiling((o.Y + o.Height) * sy);
        for (int y = 0; y < scaled.Height; y++)
        {
            Span<ushort> target = scaled.Row(y);
            ReadOnlySpan<ushort> soft = blurred.Row(y);
            for (int x = 0; x < scaled.Width; x++)
            {
                if (x < left || x >= right || y < top || y >= bottom)
                {
                    soft.Slice(x * 4, 4).CopyTo(target.Slice(x * 4, 4));
                }
            }
        }

        return scaled;
    }

    // The source column (or row) for a frame position: clamped to the edge, or reflected across it.
    private static int Source(int at, int length, ReframeInit init)
    {
        if (init == ReframeInit.Clamp || length == 1)
        {
            return Math.Clamp(at, 0, length - 1);
        }

        int period = 2 * length;
        int folded = ((at % period) + period) % period;
        return folded < length ? folded : period - 1 - folded;
    }

    private static ushort[] BorderMean(RgbaImage image)
    {
        long[] sum = new long[3];
        long count = 0;
        for (int y = 0; y < image.Height; y++)
        {
            ReadOnlySpan<ushort> row = image.Row(y);
            for (int x = 0; x < image.Width; x++)
            {
                if (x != 0 && y != 0 && x != image.Width - 1 && y != image.Height - 1)
                {
                    continue;
                }

                for (int c = 0; c < 3; c++)
                {
                    sum[c] += row[(x * 4) + c];
                }

                count++;
            }
        }

        return [.. sum.Select(s => (ushort)(s / Math.Max(1, count)))];
    }

    // Three passes of a box blur, near a Gaussian, along rows then columns.
    private static RgbaImage Blur(RgbaImage image, int radius)
    {
        int w = image.Width, h = image.Height;
        float[] a = new float[w * h * 4], b = new float[w * h * 4];
        ReadOnlySpan<ushort> samples = image.Samples;
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = samples[i];
        }

        for (int pass = 0; pass < 3; pass++)
        {
            BoxPass(a, b, w, h, radius, horizontal: true);
            BoxPass(b, a, w, h, radius, horizontal: false);
        }

        RgbaImage result = new(w, h);
        Span<ushort> target = result.Samples;
        for (int i = 0; i < a.Length; i++)
        {
            target[i] = (ushort)Math.Clamp(MathF.Round(a[i]), 0, RgbaImage.Max);
        }

        return result;
    }

    private static void BoxPass(float[] from, float[] to, int w, int h, int radius, bool horizontal)
    {
        int lines = horizontal ? h : w, length = horizontal ? w : h;
        for (int line = 0; line < lines; line++)
        {
            for (int c = 0; c < 4; c++)
            {
                float sum = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    sum += from[Index(Math.Clamp(k, 0, length - 1))];
                }

                for (int i = 0; i < length; i++)
                {
                    to[Index(i)] = sum / ((2 * radius) + 1);
                    sum += from[Index(Math.Min(i + radius + 1, length - 1))] - from[Index(Math.Max(i - radius, 0))];
                }

                int Index(int i) => ((horizontal ? ((line * w) + i) : ((i * w) + line)) * 4) + c;
            }
        }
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

        // PB108: the generated side is corrected before the original goes back over it, so whatever
        // is done here touches only the new area and the band; the invariant holds by construction.
        if (plan.Choices.MatchColour)
        {
            MatchColour(original, result, plan);
        }

        if (plan.Choices.Blend == ReframeBlend.Membrane)
        {
            Membrane(original, result, plan);
        }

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
    public static async Task<RgbaImage> ExtendAsync(GenerationClient client, GenerationRequest model, RgbaImage original, ReframePlan plan, CancellationToken cancellation) =>
        Compose(original, (await MarginsAsync(client, model, original, plan, cancellation).ConfigureAwait(false)).Image, plan);

    /// <summary>
    /// PB111: what the model made, at its own size, before the original goes back over it, so a
    /// caller can upscale it once the generation host has exited and its video memory is free, then
    /// <see cref="Compose"/> margins as sharp as the original beside them.
    /// </summary>
    /// <param name="client">The client.</param>
    /// <param name="model">The request carrying the model, prompt, steps, guidance and seed.</param>
    /// <param name="original">The original.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="cancellation">Stops it.</param>
    /// <param name="fits">PB112: what fitted before, as <see cref="FittingGeneration"/> keeps it; null keeps nothing.</param>
    /// <param name="notices">PB112: told each memory retry, in words.</param>
    /// <param name="progress">PB112: told each stage and step.</param>
    /// <returns>
    /// The generated frame at the model's size, the harmonising pass's when the plan asks for one,
    /// and the request that made it: PB112, each pass goes through <see cref="FittingGeneration"/>,
    /// so a reframe retries what runs out of memory as generate does and says what it took.
    /// </returns>
    public static async Task<(RgbaImage Image, GenerationRequest Used)> MarginsAsync(
        GenerationClient client,
        GenerationRequest model,
        RgbaImage original,
        ReframePlan plan,
        CancellationToken cancellation,
        GenerationFits? fits = null,
        IProgress<string>? notices = null,
        IProgress<GenerationProgress>? progress = null)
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
            if (plan.Choices.Via == ReframeVia.Edit)
            {
                // PB110: the original as the reference the edit model keeps; its pixels still come back below.
                string reference = Path.Combine(folder, "reference.png");
                ImageEncoder.Save(original, reference, new EncodeOptions(ImageFormat.Png));
                request = request with
                {
                    References = [reference],
                    Prompt = string.IsNullOrWhiteSpace(model.Prompt) ? EditPrompt(plan) : model.Prompt,
                };
            }

            (RgbaImage generated, GenerationRequest used) = await FittingGeneration.GenerateAsync(client, request, fits, notices, progress, cancellation).ConfigureAwait(false);
            if (plan.Choices.Harmonise is not { } strength)
            {
                return (generated, used);
            }

            // PB109: the whole frame once more, lightly; the caller puts the original back outside the band.
            string whole = Path.Combine(folder, "composed.png");
            ImageEncoder.Save(ImageResampler.Resize(Compose(original, generated, plan), plan.ModelWidth, plan.ModelHeight), whole, new EncodeOptions(ImageFormat.Png));
            GenerationRequest harmonise = used with { InitImage = whole, Mask = null, Strength = (float)strength };
            return await FittingGeneration.GenerateAsync(client, harmonise, fits, notices, progress, cancellation).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>PB110: what an edit model is asked when no prompt is given: the frame, the style, and which way to continue.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The prompt.</returns>
    public static string EditPrompt(ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        (int w, int h) = plan.Aspect ?? (plan.Width, plan.Height);
        int divisor = Gcd(w, h);
        bool sideways = plan.Width - plan.Original.Width >= plan.Height - plan.Original.Height;
        PixelRect o = plan.Original;
        string toward = sideways
            ? (o.X > 0, o.X + o.Width < plan.Width) switch { (true, true) => "to the left and right", (true, false) => "to the left", _ => "to the right" }
            : (o.Y > 0, o.Y + o.Height < plan.Height) switch { (true, true) => "above and below", (true, false) => "above", _ => "below" };
        return $"Extend this image to a {w / divisor}:{h / divisor} frame in exactly the same style, palette and light, continuing the scene {toward}. Keep the original unchanged. No text, no letters.";

        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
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

        if (inside >= plan.Band)
        {
            return 0;
        }

        float t = (float)inside / plan.Band;
        return plan.Choices.Smooth ? 1 - (t * t * (3 - (2 * t))) : 1 - t;
    }

    // PB108: the model's pixels shifted and scaled, per channel, so that over the band their mean and
    // spread are the original's; the gain is held between a half and double so a flat band cannot blow it up.
    private static void MatchColour(RgbaImage original, RgbaImage result, ReframePlan plan)
    {
        PixelRect o = plan.Original;
        double[] sumO = new double[3], sqO = new double[3], sumG = new double[3], sqG = new double[3];
        long n = 0;
        for (int y = 0; y < o.Height; y++)
        {
            ReadOnlySpan<ushort> source = original.Row(y), made = result.Row(o.Y + y);
            for (int x = 0; x < o.Width; x++)
            {
                if (Paintable(plan, o.X + x, o.Y + y) <= 0)
                {
                    continue;
                }

                for (int c = 0; c < 3; c++)
                {
                    double s = source[(x * 4) + c], g = made[((o.X + x) * 4) + c];
                    (sumO[c], sqO[c], sumG[c], sqG[c]) = (sumO[c] + s, sqO[c] + (s * s), sumG[c] + g, sqG[c] + (g * g));
                }

                n++;
            }
        }

        if (n == 0)
        {
            return;
        }

        double[] gain = new double[3], shift = new double[3];
        for (int c = 0; c < 3; c++)
        {
            double meanO = sumO[c] / n, meanG = sumG[c] / n;
            double spreadO = Math.Sqrt(Math.Max(0, (sqO[c] / n) - (meanO * meanO)));
            double spreadG = Math.Sqrt(Math.Max(0, (sqG[c] / n) - (meanG * meanG)));
            gain[c] = spreadG < 1 ? 1 : Math.Clamp(spreadO / spreadG, 0.5, 2);
            shift[c] = meanO - (meanG * gain[c]);
        }

        Span<ushort> all = result.Samples;
        for (int i = 0; i < all.Length; i += 4)
        {
            for (int c = 0; c < 3; c++)
            {
                all[i + c] = (ushort)Math.Clamp(Math.Round((all[i + c] * gain[c]) + shift[c]), 0, RgbaImage.Max);
            }
        }
    }

    // PB108: along each seam that meets new area, the difference between the original and the model at
    // the seam line, smoothed along it, is added to the model's side and fades out with distance, so a
    // step in tone across the seam becomes a slope. A reframe widens one way, so seams are columns
    // (left and right) or rows (top and bottom).
    private static void Membrane(RgbaImage original, RgbaImage result, ReframePlan plan)
    {
        PixelRect o = plan.Original;
        int reach = Math.Max(16, plan.Band * 4);
        if (o.X > 0)
        {
            Seam(original, result, plan, vertical: true, atOriginal: 0, atFrame: o.X, outward: -1, reach);
        }

        if (o.X + o.Width < plan.Width)
        {
            Seam(original, result, plan, vertical: true, atOriginal: o.Width - 1, atFrame: o.X + o.Width - 1, outward: 1, reach);
        }

        if (o.Y > 0)
        {
            Seam(original, result, plan, vertical: false, atOriginal: 0, atFrame: o.Y, outward: -1, reach);
        }

        if (o.Y + o.Height < plan.Height)
        {
            Seam(original, result, plan, vertical: false, atOriginal: o.Height - 1, atFrame: o.Y + o.Height - 1, outward: 1, reach);
        }
    }

    private static void Seam(RgbaImage original, RgbaImage result, ReframePlan plan, bool vertical, int atOriginal, int atFrame, int outward, int reach)
    {
        PixelRect o = plan.Original;
        int length = vertical ? o.Height : o.Width;
        float[] difference = new float[length * 3];
        for (int i = 0; i < length; i++)
        {
            (int ox, int oy) = vertical ? (atOriginal, i) : (i, atOriginal);
            (int fx, int fy) = vertical ? (atFrame, o.Y + i) : (o.X + i, atFrame);
            for (int c = 0; c < 3; c++)
            {
                difference[(i * 3) + c] = original.Row(oy)[(ox * 4) + c] - result.Row(fy)[(fx * 4) + c];
            }
        }

        // Smoothed along the seam, so the correction follows the light and not each pixel's grain.
        float[] smooth = new float[difference.Length];
        int window = Math.Max(2, plan.Band);
        for (int i = 0; i < length; i++)
        {
            int from = Math.Max(0, i - window), to = Math.Min(length - 1, i + window);
            for (int c = 0; c < 3; c++)
            {
                float sum = 0;
                for (int k = from; k <= to; k++)
                {
                    sum += difference[(k * 3) + c];
                }

                smooth[(i * 3) + c] = sum / (to - from + 1);
            }
        }

        // From inside the band (where the model's pixels still show) out into the new area.
        int across = vertical ? plan.Width : plan.Height;
        for (int i = 0; i < length; i++)
        {
            for (int step = -plan.Band; step <= reach; step++)
            {
                int at = atFrame + (outward * step);
                if (at < 0 || at >= across)
                {
                    continue;
                }

                float weight = step <= 0 ? 1 : MathF.Exp(-3f * step / reach);
                (int fx, int fy) = vertical ? (at, o.Y + i) : (o.X + i, at);
                Span<ushort> row = result.Row(fy);
                for (int c = 0; c < 3; c++)
                {
                    int index = (fx * 4) + c;
                    row[index] = (ushort)Math.Clamp(MathF.Round(row[index] + (smooth[(i * 3) + c] * weight)), 0, RgbaImage.Max);
                }
            }
        }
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
