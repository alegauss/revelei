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

    /// <summary>Writes the text into a PNG, JPEG or WebP file in place.</summary>
    /// <param name="path">The file.</param>
    /// <param name="format">Its format.</param>
    /// <param name="text">The parameters' text.</param>
    /// <param name="width">The image's columns, which a WebP's extended header states.</param>
    /// <param name="height">The image's rows.</param>
    /// <param name="alpha">Whether it has transparency, which a WebP's extended header flags.</param>
    public static void Write(string path, ImageFormat format, string text, int width = 0, int height = 0, bool alpha = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] file = File.ReadAllBytes(path);
        byte[]? written = format switch
        {
            ImageFormat.Png => WritePng(file, text),
            ImageFormat.Jpeg => WriteJpeg(file, text),
            ImageFormat.Webp when width > 0 && height > 0 => WriteWebp(file, text, width, height, alpha),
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
                : file.Length > 12 && Encoding.ASCII.GetString(file, 8, 4) == "WEBP" ? ReadWebp(file)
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

    // The XMP packet JPEG and WebP carry: the text as one attribute in this project's namespace.
    private static string Xmp(string text) =>
        $"<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:gen=\"{Namespace}\" gen:{Keyword}=\"{SecurityElement.Escape(text).Replace("\n", "&#10;", StringComparison.Ordinal)}\"/></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    private static string? FromXmp(string xmp) =>
        Regex.Match(xmp, $"gen:{Keyword}=\"([^\"]*)\"", RegexOptions.None, TimeSpan.FromSeconds(1)) is { Success: true } found
            ? System.Net.WebUtility.HtmlDecode(found.Groups[1].Value)
            : null;

    // PB98: a WebP holds XMP only in the extended layout: a VP8X chunk first, with the XMP flag
    // (0x04) and the canvas size, and an "XMP " chunk after the image data.
    private static byte[] WriteWebp(byte[] file, string text, int width, int height, bool alpha)
    {
        if (file.Length < 20 || Encoding.ASCII.GetString(file, 0, 4) != "RIFF" || Encoding.ASCII.GetString(file, 8, 4) != "WEBP")
        {
            throw new InvalidDataException("The WebP has no RIFF WEBP header.");
        }

        List<byte> body = [.. file.AsSpan(12)];
        if (Encoding.ASCII.GetString(file, 12, 4) == "VP8X")
        {
            body[8] |= 0x04; // the flags byte, right after the chunk's 8-byte header
        }
        else
        {
            byte[] vp8x = new byte[18];
            Encoding.ASCII.GetBytes("VP8X", vp8x);
            BinaryPrimitives.WriteUInt32LittleEndian(vp8x.AsSpan(4), 10);
            vp8x[8] = (byte)(0x04 | (alpha ? 0x10 : 0));
            WriteUInt24(vp8x.AsSpan(12), width - 1);
            WriteUInt24(vp8x.AsSpan(15), height - 1);
            body.InsertRange(0, vp8x);
        }

        byte[] xmp = Encoding.UTF8.GetBytes(Xmp(text));
        byte[] chunk = new byte[8 + xmp.Length + (xmp.Length % 2)];
        Encoding.ASCII.GetBytes("XMP ", chunk);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(4), (uint)xmp.Length);
        xmp.CopyTo(chunk, 8);
        body.AddRange(chunk);

        byte[] written = new byte[12 + body.Count];
        Encoding.ASCII.GetBytes("RIFF", written);
        BinaryPrimitives.WriteUInt32LittleEndian(written.AsSpan(4), (uint)(written.Length - 8));
        Encoding.ASCII.GetBytes("WEBP", written.AsSpan(8));
        body.CopyTo(written, 12);
        return written;
    }

    private static string? ReadWebp(byte[] file)
    {
        for (int at = 12; at + 8 <= file.Length;)
        {
            int length = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 4)), (uint)(file.Length - at - 8));
            if (Encoding.ASCII.GetString(file, at, 4) == "XMP ")
            {
                return FromXmp(Encoding.UTF8.GetString(file, at + 8, length));
            }

            at += 8 + length + (length % 2);
        }

        return null;
    }

    private static void WriteUInt24(Span<byte> target, int value)
    {
        target[0] = (byte)value;
        target[1] = (byte)(value >> 8);
        target[2] = (byte)(value >> 16);
    }

    private static byte[] WriteJpeg(byte[] file, string text)
    {
        byte[] payload = [.. Encoding.ASCII.GetBytes(XmpHeader), .. Encoding.UTF8.GetBytes(Xmp(text))];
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
                if (FromXmp(Encoding.UTF8.GetString(payload[header.Length..])) is { } text)
                {
                    return text;
                }
            }

            at += 2 + length;
        }

        return null;
    }
}
