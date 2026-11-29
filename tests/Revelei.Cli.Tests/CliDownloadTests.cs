using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Revelei.Inference;

namespace Revelei.Cli.Tests;

/// <summary>
/// PB105: revelei-cli downloads a generation model or the CUDA engine the way the Models panel
/// does, lists what the catalog offers with how it would run, refuses the engine where it cannot
/// run or may not be fetched, and waits while another process downloads into the same folder.
/// A served catalog and stand-in bytes stand in for Hugging Face and GitHub.
/// </summary>
public sealed class CliDownloadTests : IDisposable
{
    private static readonly GpuAdapter Rtx = new(0, "NVIDIA GeForce RTX 4060", 8L << 30, 0x10DE);
    private static readonly GpuAdapter Intel = new(0, "Intel UHD 770", 1L << 30, 0x8086);

    private readonly string root = Path.Combine(Path.GetTempPath(), "pb105-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, byte[]> served = new(StringComparer.Ordinal);
    private readonly string catalog;
    private IReadOnlyList<GpuAdapter> adapters = [Rtx];
    private bool packaged;

    public CliDownloadTests()
    {
        Directory.CreateDirectory(root);
        catalog = Path.Combine(root, "catalog.json");
        File.WriteAllText(catalog, JsonSerializer.Serialize(new
        {
            schema = 2,
            version = "c",
            sequence = 1,
            models = new object[]
            {
                new
                {
                    name = "tiny-diffusion",
                    version = "1",
                    kind = "diffusion",
                    task = "text-to-image",
                    quantisations = new Dictionary<string, object>
                    {
                        ["q4"] = new
                        {
                            memory = new { video_bytes = 1 << 20, system_bytes = 1 << 20 },
                            files = new[] { Part("transformer", "t4"), Part("text-encoder", "te"), Part("vae", "v") },
                        },
                    },
                    license = "Apache-2.0",
                },
                new
                {
                    name = "engine-cuda12",
                    version = "1",
                    kind = "engine",
                    quantisations = new Dictionary<string, object>
                    {
                        ["cuda12"] = new { files = new[] { new { role = "engine", file = Listed("cuda.zip", Zip(("stable-diffusion.dll", "sd"))) } } },
                    },
                    license = "MIT",
                },
            },
        }));
    }

    private string Models => Path.Combine(root, "models");

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task ADiffusionModelDownloadsToTheSharedFilesAndAnswersInJson()
    {
        (int code, string stdout, string stderr) = await Run("models", "download", "tiny-diffusion", "--quantisation", "q4", "--models", Models, "--manifest", catalog, "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal(("tiny-diffusion", "q4", 3), (answer.RootElement.GetProperty("model").GetString(), answer.RootElement.GetProperty("quantisation").GetString(), answer.RootElement.GetProperty("fetched").GetInt32()));
        Assert.Equal("q4", InstalledRecord.Read(Path.Combine(Models, "tiny-diffusion"))!.Quantisation);
        // A line per file and per percent of the whole download.
        Assert.Contains("downloading tiny-diffusion/transformer ", stderr, StringComparison.Ordinal);
        Assert.Contains("tiny-diffusion/vae 100%", stderr, StringComparison.Ordinal);

        // Installed, it is what generate finds; a second download fetches nothing.
        (_, string again, _) = await Run("models", "download", "tiny-diffusion", "--quantisation", "q4", "--models", Models, "--manifest", catalog, "--json");
        using JsonDocument second = JsonDocument.Parse(again);
        Assert.Equal((0, 3), (second.RootElement.GetProperty("fetched").GetInt32(), second.RootElement.GetProperty("present").GetInt32()));
    }

    [Fact]
    public async Task TheEngineDownloadsOnAnNvidiaPcAndUnpacksItsDlls()
    {
        (int code, string stdout, _) = await Run("models", "download", "engine-cuda12", "--models", Models, "--manifest", catalog);

        Assert.Equal(0, code);
        Assert.Equal(Path.Combine(Models, "engine-cuda12"), stdout);
        Assert.True(File.Exists(Path.Combine(Models, "engine-cuda12", "stable-diffusion.dll")));
    }

    [Fact]
    public async Task TheEngineIsRefusedWithTheReasonOnAPcWithoutNvidiaAndInAStorePackage()
    {
        adapters = [Intel];
        (int noNvidia, _, string why) = await Run("models", "download", "engine-cuda12", "--models", Models, "--manifest", catalog);
        Assert.Equal(2, noNvidia);
        Assert.Contains("runs on NVIDIA GPUs, and this PC has none", why, StringComparison.Ordinal);

        adapters = [Rtx];
        packaged = true;
        (int inStore, _, string store) = await Run("models", "download", "engine-cuda12", "--models", Models, "--manifest", catalog);
        Assert.Equal(2, inStore);
        Assert.Contains("a Store install may not download", store, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(Models, "engine-cuda12")));
    }

    [Theory]
    [InlineData("flux-9", "q4", "The catalog lists no flux-9.")]
    [InlineData("tiny-diffusion", "q8", "The catalog lists no q8 of tiny-diffusion; it lists q4.")]
    public async Task AModelOrQuantisationTheCatalogDoesNotListIsRefusedByName(string model, string quantisation, string said)
    {
        (int code, _, string stderr) = await Run("models", "download", model, "--quantisation", quantisation, "--models", Models, "--manifest", catalog);

        Assert.Equal(2, code);
        Assert.StartsWith(said, stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadWithoutANameIsRefused() =>
        Assert.Equal(2, (await Run("models", "download", "--models", Models)).Code);

    [Fact]
    public async Task AvailableListsEveryQuantisationWithItsVerdictAndTheEngineOnlyOnNvidia()
    {
        (int code, string stdout, _) = await Run("models", "--available", "--models", Models, "--manifest", catalog, "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        JsonElement tiny = Assert.Single(answer.RootElement.EnumerateArray(), m => m.GetProperty("name").GetString() == "tiny-diffusion");
        JsonElement q4 = Assert.Single(tiny.GetProperty("quantisations").EnumerateArray());
        Assert.Equal(("q4", "diffusion"), (q4.GetProperty("quantisation").GetString(), tiny.GetProperty("kind").GetString()));
        Assert.False(string.IsNullOrEmpty(q4.GetProperty("fit").GetString()));
        Assert.Contains(answer.RootElement.EnumerateArray(), m => m.GetProperty("name").GetString() == "engine-cuda12");

        adapters = [Intel];
        (_, string text, _) = await Run("models", "--available", "--models", Models, "--manifest", catalog);
        Assert.StartsWith("tiny-diffusion\tq4\t", text, StringComparison.Ordinal);
        Assert.DoesNotContain("engine-cuda12", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AvailableListsTheUpscalersThatDownloadFetches()
    {
        // PB117: models download realesrgan-x2plus worked, but no listing showed it, so a script that
        // lost the upscale pass had no way to learn what to fetch.
        (int code, string stdout, _) = await Run("models", "--available", "--models", Models, "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        string?[] names = [.. answer.RootElement.EnumerateArray().Select(m => m.GetProperty("name").GetString())];
        Assert.Contains("realesrgan-x2plus", names);
        Assert.Contains("realesrgan-x4plus", names);
        Assert.DoesNotContain("gfpgan-v1.4", names); // the app's photo models stay the Models panel's
    }

    [Fact]
    public async Task ADownloadWaitsWhileAnotherProcessHoldsTheFolder()
    {
        // The app holds the lock while it downloads; the CLI says so and waits, here until cancelled.
        using DownloadLock app = DownloadLock.TryAcquire(Models)!;
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        stop.CancelAfter(TimeSpan.FromSeconds(1.5));

        (int code, _, string stderr) = await Run(stop.Token, "models", "download", "tiny-diffusion", "--quantisation", "q4", "--models", Models, "--manifest", catalog);

        Assert.Equal(4, code);
        Assert.Contains(DownloadLock.Waiting, stderr, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(Models, ".shared")));
    }

    [Fact]
    public async Task TokenKeepsTheLineReadFromStdinAndRefusesABlankOne()
    {
        // PB106: the token comes from stdin, never the command line, and goes to the credential store.
        List<string> kept = [];
        Cli.TokenStore.Value = kept.Add;
        using StringWriter stdout = new(), stderr = new();

        int code = await Cli.RunAsync(["models", "token"], stdout, stderr, TestContext.Current.CancellationToken, new StringReader("  hf_abc123  \n"));
        int blank = await Cli.RunAsync(["models", "token"], stdout, stderr, TestContext.Current.CancellationToken, new StringReader("\n"));
        int argued = await Cli.RunAsync(["models", "token", "hf_abc123"], stdout, stderr, TestContext.Current.CancellationToken, new StringReader(string.Empty));

        Assert.Equal((0, 2, 2), (code, blank, argued));
        Assert.Equal(["hf_abc123"], kept);
        Assert.Contains(HuggingFaceToken.Target, stdout.ToString(), StringComparison.Ordinal);
    }

    private object Part(string role, string name) => new { role, file = Listed(name, System.Text.Encoding.UTF8.GetBytes(name + " bytes")) };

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

    private Task<(int Code, string Stdout, string Stderr)> Run(params string[] args) => Run(TestContext.Current.CancellationToken, args);

    private async Task<(int Code, string Stdout, string Stderr)> Run(CancellationToken cancellation, params string[] args)
    {
        Cli.Network.Value = new Served(served);
        Cli.Adapters.Value = adapters;
        Cli.Packaged.Value = packaged;
        using StringWriter stdout = new(), stderr = new();
        int code = await Cli.RunAsync(args, stdout, stderr, cancellation);
        return (code, stdout.ToString().Trim(), stderr.ToString());
    }

    private sealed class Served(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(files.TryGetValue(request.RequestUri!.AbsoluteUri, out byte[]? bytes)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
