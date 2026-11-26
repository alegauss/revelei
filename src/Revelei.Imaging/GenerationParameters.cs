using System.Buffers.Binary;
using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace Revelei.Imaging;

/// <summary>
/// PB82: what made a generated image, written into the files it is exported as so it can be made
/// again. The text is the one other generators write under a PNG's "parameters" keyword, so their
/// tools read it too: the prompt, a "Negative prompt:" line, then "Key: value" pairs.
/// </summary>
/// <param name="Prompt">What it shows.</param>
/// <param name="NegativePrompt">What it avoids, or null.</param>
/// <param name="Model">The model's folder name.</param>
/// <param name="Quantisation">The quantisation that ran.</param>
/// <param name="Width">Columns.</param>
/// <param name="Height">Rows.</param>
/// <param name="Steps">Sampling steps.</param>
/// <param name="Guidance">The CFG scale.</param>
/// <param name="Seed">The seed.</param>
public sealed partial record GenerationParameters(
    string Prompt,
    string? NegativePrompt,
    string Model,
    string Quantisation,
    int Width,
    int Height,
    int Steps,
    float Guidance,
    long Seed)
{
    private const string Negative = "Negative prompt: ";

    /// <summary>The text, e.g. "A fox\nSteps: 8, CFG scale: 1, Seed: 42, Size: 1024x1024, Model: z-image-turbo, Quantisation: q4_k".</summary>
    /// <returns>The text.</returns>
    public string ToText()
    {
        StringBuilder text = new(Prompt);
        if (!string.IsNullOrEmpty(NegativePrompt))
        {
            text.Append('\n').Append(Negative).Append(NegativePrompt);
        }

        return text.Append(CultureInfo.InvariantCulture, $"\nSteps: {Steps}, CFG scale: {Guidance:0.0##}, Seed: {Seed}, Size: {Width}x{Height}, Model: {Model}, Quantisation: {Quantisation}").ToString();
    }

    /// <summary>Reads the text back; null when it is not one this writes (another tool's, or damaged).</summary>
    /// <param name="text">The text.</param>
    /// <returns>The parameters, or null.</returns>
    public static GenerationParameters? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        Dictionary<string, string> pairs = [];
        foreach (Match pair in Pair().Matches(lines[^1]))
        {
            pairs[pair.Groups[1].Value] = pair.Groups[2].Value;
        }

        if (lines.Length < 2
            || !int.TryParse(pairs.GetValueOrDefault("Steps"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int steps)
            || !float.TryParse(pairs.GetValueOrDefault("CFG scale"), NumberStyles.Float, CultureInfo.InvariantCulture, out float guidance)
            || !long.TryParse(pairs.GetValueOrDefault("Seed"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long seed)
            || Size().Match(pairs.GetValueOrDefault("Size") ?? string.Empty) is not { Success: true } size)
        {
            return null;
        }

        string[] body = lines[..^1];
        int negative = Array.FindIndex(body, l => l.StartsWith(Negative, StringComparison.Ordinal));
        string prompt = string.Join('\n', negative < 0 ? body : body[..negative]);
        string? avoid = negative < 0 ? null : string.Join('\n', [body[negative][Negative.Length..], .. body[(negative + 1)..]]);
        return new GenerationParameters(
            prompt, avoid, pairs.GetValueOrDefault("Model") ?? string.Empty, pairs.GetValueOrDefault("Quantisation") ?? string.Empty,
            int.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(size.Groups[2].Value, CultureInfo.InvariantCulture),
            steps, guidance, seed);
    }

    [GeneratedRegex(@"([A-Za-z][A-Za-z ]*): ([^,]*)(?:, |$)")]
    private static partial Regex Pair();

    [GeneratedRegex(@"^(\d+)x(\d+)$")]
    private static partial Regex Size();
}

/// <summary>
/// PB82: puts <see cref="GenerationParameters"/> text into an encoded file and reads it back: an
/// uncompressed iTXt chunk with the keyword "parameters" before a PNG's IEND, and an XMP packet in
/// an APP1 segment after a JPEG's other APPn segments. Done on the bytes, after WIC has encoded,
/// because WIC's PNG writer refuses metadata trees it does not expect (PB45).
/// </summary>
public static class EmbeddedParameters
{
    private const string Keyword = "parameters";
    private const string XmpHeader = "http://ns.adobe.com/xap/1.0/\0";
    private const string Namespace = "https://alegauss.com/revelei/ns/generation/1.0/";
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    /// <summary>Writes the text into a PNG or JPEG file in place.</summary>
    /// <param name="path">The file.</param>
    /// <param name="format">Its format; WebP is left as it is.</param>
    /// <param name="text">The parameters' text.</param>
    public static void Write(string path, ImageFormat format, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] file = File.ReadAllBytes(path);
        byte[]? written = format switch
        {
            ImageFormat.Png => WritePng(file, text),
            ImageFormat.Jpeg => WriteJpeg(file, text),
            _ => null,
        };
        if (written is not null)
        {
            File.WriteAllBytes(path, written);
        }
    }

    /// <summary>Reads the text from a PNG or JPEG file, or null when it carries none.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The text, or null.</returns>
    public static string? Read(string path)
    {
        try
        {
            byte[] file = File.ReadAllBytes(path);
            return file.AsSpan().StartsWith(PngSignature) ? ReadPng(file)
                : file.Length > 2 && file[0] == 0xFF && file[1] == 0xD8 ? ReadJpeg(file)
                : null;
        }
        catch (Exception unreadable) when (unreadable is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[] WritePng(byte[] file, string text)
    {
        // keyword, NUL, compression flag 0, method 0, empty language tag NUL, empty translated keyword NUL, UTF-8 text.
        byte[] data = [.. Encoding.Latin1.GetBytes(Keyword), 0, 0, 0, 0, 0, .. Encoding.UTF8.GetBytes(text)];
        byte[] chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(chunk, data.Length);
        Encoding.ASCII.GetBytes("iTXt", chunk.AsSpan(4));
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32(chunk.AsSpan(4, 4 + data.Length)));

        int end = file.Length - 12; // IEND is the last chunk, 12 bytes with no data.
        if (end < PngSignature.Length || Encoding.ASCII.GetString(file, end + 4, 4) != "IEND")
        {
            throw new InvalidDataException("The PNG does not end in IEND.");
        }

        return [.. file.AsSpan(0, end), .. chunk, .. file.AsSpan(end)];
    }

    // PNG's CRC-32 (ISO 3309, polynomial 0xEDB88320) over a chunk's type and data.
    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    private static string? ReadPng(byte[] file)
    {
        for (int at = PngSignature.Length; at + 12 <= file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            if (length < 0 || at + 12 + length > file.Length)
            {
                return null;
            }

            string type = Encoding.ASCII.GetString(file, at + 4, 4);
            ReadOnlySpan<byte> data = file.AsSpan(at + 8, length);
            if (type is "iTXt" or "tEXt" && data.StartsWith([.. Encoding.Latin1.GetBytes(Keyword), (byte)0]))
            {
                ReadOnlySpan<byte> rest = data[(Keyword.Length + 1)..];
                if (type == "tEXt")
                {
                    return Encoding.Latin1.GetString(rest);
                }

                if (rest.Length < 2 || rest[0] != 0)
                {
                    return null; // A compressed iTXt is another tool's; this writes none.
                }

                rest = rest[2..];
                rest = rest[(rest.IndexOf((byte)0) + 1)..]; // language tag
                rest = rest[(rest.IndexOf((byte)0) + 1)..]; // translated keyword
                return Encoding.UTF8.GetString(rest);
            }

            at += 12 + length;
        }

        return null;
    }

    private static byte[] WriteJpeg(byte[] file, string text)
    {
        string xmp = $"<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:gen=\"{Namespace}\" gen:{Keyword}=\"{SecurityElement.Escape(text).Replace("\n", "&#10;", StringComparison.Ordinal)}\"/></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        byte[] payload = [.. Encoding.ASCII.GetBytes(XmpHeader), .. Encoding.UTF8.GetBytes(xmp)];
        if (payload.Length + 2 > ushort.MaxValue)
        {
            throw new InvalidDataException("The prompt is too long to fit in a JPEG's XMP segment.");
        }

        byte[] segment = new byte[4 + payload.Length];
        segment[0] = 0xFF;
        segment[1] = 0xE1;
        BinaryPrimitives.WriteUInt16BigEndian(segment.AsSpan(2), (ushort)(payload.Length + 2));
        payload.CopyTo(segment, 4);

        int at = 2;
        while (at + 4 <= file.Length && file[at] == 0xFF && file[at + 1] is >= 0xE0 and <= 0xEF)
        {
            at += 2 + BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 2));
        }

        return [.. file.AsSpan(0, at), .. segment, .. file.AsSpan(at)];
    }

    private static string? ReadJpeg(byte[] file)
    {
        byte[] header = Encoding.ASCII.GetBytes(XmpHeader);
        for (int at = 2; at + 4 <= file.Length && file[at] == 0xFF && file[at + 1] is >= 0xE0 and <= 0xEF;)
        {
            int length = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(at + 2));
            ReadOnlySpan<byte> payload = file.AsSpan(at + 4, Math.Min(length - 2, file.Length - at - 4));
            if (file[at + 1] == 0xE1 && payload.StartsWith(header))
            {
                string xmp = Encoding.UTF8.GetString(payload[header.Length..]);
                Match found = Regex.Match(xmp, $"gen:{Keyword}=\"([^\"]*)\"", RegexOptions.None, TimeSpan.FromSeconds(1));
                if (found.Success)
                {
                    return System.Net.WebUtility.HtmlDecode(found.Groups[1].Value);
                }
            }

            at += 2 + length;
        }

        return null;
    }
}
