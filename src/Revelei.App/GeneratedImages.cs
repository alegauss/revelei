using System.Globalization;
using System.IO;
using Revelei.Imaging;

namespace Revelei.App;

/// <summary>
/// PB82: every image Create makes is saved at once to the Generated folder, so closing the app
/// never loses one; Export stays for choosing a format and a place. The folder is Pictures\Revelei
/// Generated unless the person chose another (<see cref="AppSettings.GeneratedFolder"/>) or
/// --generated names one for the run, and each file is named by date, time and seed.
/// </summary>
public static class GeneratedImages
{
    /// <summary>Pictures\Revelei Generated.</summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Revelei Generated");

    /// <summary>The file an image made at a time with a seed is saved as, e.g. 2026-11-26 184512 seed 42.png.</summary>
    /// <param name="folder">The Generated folder.</param>
    /// <param name="made">When it was made.</param>
    /// <param name="seed">Its seed.</param>
    /// <returns>A path no file has yet: a second image in the same second with the same seed takes " (2)".</returns>
    public static string PathFor(string folder, DateTime made, long seed)
    {
        string stem = string.Create(CultureInfo.InvariantCulture, $"{made:yyyy-MM-dd HHmmss} seed {seed}");
        string path = Path.Combine(folder, stem + ".png");
        for (int n = 2; File.Exists(path); n++)
        {
            path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{stem} ({n}).png"));
        }

        return path;
    }

    /// <summary>Saves an image to the folder as PNG, creating the folder when missing.</summary>
    /// <param name="image">The image.</param>
    /// <param name="folder">The Generated folder.</param>
    /// <param name="made">When it was made.</param>
    /// <param name="seed">Its seed.</param>
    /// <param name="parameters">What made it, written into the PNG so it can be made again.</param>
    /// <returns>The file written.</returns>
    public static string Save(RgbaImage image, string folder, DateTime made, long seed, GenerationParameters? parameters = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        Directory.CreateDirectory(folder);
        string path = PathFor(folder, made, seed);
        ImageEncoder.Save(image, path, new EncodeOptions(ImageFormat.Png, Parameters: parameters));
        return path;
    }
}
