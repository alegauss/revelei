using Revelei.Imaging;

namespace Revelei.Generation;

/// <summary>
/// PB113: how visible a reframe's seam is, as one number the reframe benchmark can rank by. On each
/// side of each seam that meets new area it takes a strip a band wide: the original's own pixels just
/// inside the band, and the new margin just outside the seam. The score is how far the margin's mean
/// luminance is from the original's, in units of the original's texture (its standard deviation),
/// plus how far the margin's texture contrast is from the original's: a change of light, and a change
/// of grain or sharpness, the two things that made the Jogarei reframes read as two pictures. 0 is a
/// seam that cannot be told from the picture; a hard line of another tone scores well above 1. It is
/// the bench's own measure, so a person confirms it in the report.
/// </summary>
public static class ReframeScore
{
    /// <summary>The seam score of a widened picture.</summary>
    /// <param name="widened">The result, at the plan's full frame.</param>
    /// <param name="plan">The plan it was made with.</param>
    /// <returns>0 for an invisible seam, larger as the margins differ from the original in light or texture.</returns>
    public static double Seam(RgbaImage widened, ReframePlan plan)
    {
        ArgumentNullException.ThrowIfNull(widened);
        ArgumentNullException.ThrowIfNull(plan);
        PixelRect o = plan.Original;
        int band = Math.Max(2, plan.Band);
        List<double> scores = [];

        // Left, right, top and bottom: the original's strip just inside the band, the margin's just outside.
        if (o.X > 0)
        {
            scores.Add(Compare(widened, new PixelRect(o.X + band, o.Y, band, o.Height), new PixelRect(Math.Max(0, o.X - band), o.Y, Math.Min(band, o.X), o.Height)));
        }

        if (o.X + o.Width < plan.Width)
        {
            int right = o.X + o.Width;
            scores.Add(Compare(widened, new PixelRect(right - (2 * band), o.Y, band, o.Height), new PixelRect(right, o.Y, Math.Min(band, plan.Width - right), o.Height)));
        }

        if (o.Y > 0)
        {
            scores.Add(Compare(widened, new PixelRect(o.X, o.Y + band, o.Width, band), new PixelRect(o.X, Math.Max(0, o.Y - band), o.Width, Math.Min(band, o.Y))));
        }

        if (o.Y + o.Height < plan.Height)
        {
            int bottom = o.Y + o.Height;
            scores.Add(Compare(widened, new PixelRect(o.X, bottom - (2 * band), o.Width, band), new PixelRect(o.X, bottom, o.Width, Math.Min(band, plan.Height - bottom))));
        }

        return scores.Count == 0 ? 0 : scores.Max();
    }

    private static double Compare(RgbaImage image, PixelRect original, PixelRect margin)
    {
        (double meanO, double spreadO) = Stats(image, original);
        (double meanM, double spreadM) = Stats(image, margin);
        double texture = Math.Max(spreadO, 1.0 / 256);
        return (Math.Abs(meanM - meanO) / texture) + Math.Abs((spreadM / texture) - 1);
    }

    private static (double Mean, double Spread) Stats(RgbaImage image, PixelRect area)
    {
        double sum = 0, squares = 0;
        long n = 0;
        for (int y = Math.Max(0, area.Y); y < Math.Min(image.Height, area.Y + area.Height); y++)
        {
            ReadOnlySpan<ushort> row = image.Row(y);
            for (int x = Math.Max(0, area.X); x < Math.Min(image.Width, area.X + area.Width); x++)
            {
                double luma = ((0.2126 * row[x * 4]) + (0.7152 * row[(x * 4) + 1]) + (0.0722 * row[(x * 4) + 2])) / RgbaImage.Max;
                sum += luma;
                squares += luma * luma;
                n++;
            }
        }

        if (n == 0)
        {
            return (0, 0);
        }

        double mean = sum / n;
        return (mean, Math.Sqrt(Math.Max(0, (squares / n) - (mean * mean))));
    }
}
