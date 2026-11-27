using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Revelei.Inference.Tests;

/// <summary>
/// PB99: an engine downloads like a model: its archives are verified by size and SHA-256, their
/// DLLs unpacked into the engine's folder and the archives deleted; an archive that arrives
/// different is refused and nothing is unpacked from it.
/// </summary>
public sealed class EngineDownloadTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pb99-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, byte[]> served = new(StringComparer.Ordinal);

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task TheArchivesAreVerifiedUnpackedToDllsAndRemoved()
    {
        ModelManifest catalog = Catalog(Zip(("bin/stable-diffusion.dll", "sd"), ("README.md", "readme")), Zip(("cudart64_12.dll", "rt")));
        using HttpClient http = new(new Served(served));

        DownloadResult result = await ModelDownloads.DownloadEngineAsync(http, catalog, root, "engine-cuda12", "cuda12", null, TestContext.Current.CancellationToken, TimeSpan.Zero);

        string folder = Path.Combine(root, "engine-cuda12");
        Assert.Equal(2, result.Fetched);
        Assert.Equal(["cudart64_12.dll", "installed.json", "stable-diffusion.dll"], Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(Path.Combine(folder, ".archives")));
        Assert.Equal("cuda12", InstalledRecord.Read(folder)!.Quantisation);
    }

    [Fact]
    public async Task AnArchiveThatArrivesDifferentIsRefusedAndNothingIsUnpacked()
    {
        byte[] good = Zip(("stable-diffusion.dll", "sd"));
        ModelManifest catalog = Catalog(good);
        served["https://host/archive-0"] = Zip(("stable-diffusion.dll", "tampered"));
        using HttpClient http = new(new Served(served));

        await Assert.ThrowsAsync<InvalidDataException>(() => ModelDownloads.DownloadEngineAsync(http, catalog, root, "engine-cuda12", "cuda12", null, TestContext.Current.CancellationToken, TimeSpan.Zero));

        Assert.False(File.Exists(Path.Combine(root, "engine-cuda12", "stable-diffusion.dll")));
    }

    private ModelManifest Catalog(params byte[][] archives) => ModelManifest.Parse(JsonSerializer.Serialize(new
    {
        schema = 2,
        version = "c",
        sequence = 1,
        models = new[]
        {
            new
            {
                name = "engine-cuda12",
                version = "1",
                kind = "engine",
                quantisations = new Dictionary<string, object>
                {
                    ["cuda12"] = new { files = archives.Select((bytes, i) => new { role = i == 0 ? "engine" : "runtime", file = Listed($"archive-{i}", bytes) }).ToArray() },
                },
                license = "MIT",
            },
        },
    }));

    private object Listed(string name, byte[] bytes)
    {
        served[$"https://host/{name}"] = bytes;
        return new { url = $"https://host/{name}", bytes = bytes.LongLength, sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) };
    }

    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using MemoryStream stream = new();
        using (ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, string content) in entries)
            {
                using StreamWriter writer = new(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    private sealed class Served(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(files.TryGetValue(request.RequestUri!.AbsoluteUri, out byte[]? bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
