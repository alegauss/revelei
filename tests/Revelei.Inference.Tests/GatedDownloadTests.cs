using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Revelei.Inference.Tests;

/// <summary>
/// PB106: a gated model's files (FLUX.1 Fill [dev]) need the person's Hugging Face token. It is
/// sent to huggingface.co alone, a refusal stops the download at once with the page where the
/// license is accepted, and the token is kept in the Windows credential store.
/// </summary>
public sealed class GatedDownloadTests : IDisposable
{
    private const string Gated = "https://huggingface.co/owner/gated-fill/resolve/0123456789abcdef0123456789abcdef01234567/fill.gguf";
    private const string Open = "https://github.com/owner/open/releases/download/v1/vae.safetensors";

    private readonly string root = Path.Combine(Path.GetTempPath(), "pb106-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] transformer = "fill bytes"u8.ToArray();
    private readonly byte[] vae = "vae bytes"u8.ToArray();

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task WithoutATokenAGatedFileStopsAtOnceNamingTheLicensePage()
    {
        HuggingFaceToken.StandIn.Value = () => null;
        Gate gate = new(transformer, vae, accepted: "secret");
        using HttpClient http = new(gate);

        GatedModelException refused = await Assert.ThrowsAsync<GatedModelException>(() => Download(http));

        Assert.Equal(("https://huggingface.co/owner/gated-fill", false), (refused.Page, refused.HadToken));
        Assert.Contains("is gated", refused.Message, StringComparison.Ordinal);
        Assert.Equal(1, gate.Asked[Gated]); // Not retried: only the person changes the answer.
        Assert.Equal("This model is gated on Hugging Face.", DownloadFailure.Explain(refused, 0).What);
    }

    [Fact]
    public async Task TheTokenGoesToHuggingFaceAloneAndOpensTheGate()
    {
        HuggingFaceToken.StandIn.Value = () => "secret";
        Gate gate = new(transformer, vae, accepted: "secret");
        using HttpClient http = new(gate);

        DownloadResult result = await Download(http);

        Assert.Equal(2, result.Fetched);
        Assert.Equal("Bearer secret", gate.Authorization[Gated]);
        Assert.Null(gate.Authorization[Open]);
    }

    [Fact]
    public async Task ATokenTheGateRefusesIsSaidToBeTheTokens()
    {
        HuggingFaceToken.StandIn.Value = () => "wrong";
        using HttpClient http = new(new Gate(transformer, vae, accepted: "secret"));

        GatedModelException refused = await Assert.ThrowsAsync<GatedModelException>(() => Download(http));

        Assert.True(refused.HadToken);
        Assert.StartsWith("Hugging Face refused the token for https://huggingface.co/owner/gated-fill.", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCredentialStoreKeepsAndForgetsAToken()
    {
        string target = "Revelei-test/" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.Null(HuggingFaceToken.ReadStored(target));
            HuggingFaceToken.Write(target, " hf_abc123 ");
            Assert.Equal("hf_abc123", HuggingFaceToken.ReadStored(target));
        }
        finally
        {
            Assert.True(HuggingFaceToken.Delete(target));
        }

        Assert.Null(HuggingFaceToken.ReadStored(target));
    }

    [Theory]
    [InlineData("https://huggingface.co/a/b/resolve/c/f", true)]
    [InlineData("http://huggingface.co/a/b/resolve/c/f", false)]
    [InlineData("https://huggingface.co.example.org/a/b", false)]
    [InlineData("https://cdn-lfs.hf.co/a/b", false)]
    public void OnlyHuggingFaceOverHttpsIsSentTheToken(string url, bool sent) => Assert.Equal(sent, HuggingFaceToken.Applies(new Uri(url)));

    private Task<DownloadResult> Download(HttpClient http)
    {
        ModelManifest catalog = ModelManifest.Parse(JsonSerializer.Serialize(new
        {
            schema = 2,
            version = "c",
            sequence = 1,
            models = new[]
            {
                new
                {
                    name = "gated-fill",
                    version = "1",
                    kind = "diffusion",
                    quantisations = new Dictionary<string, object>
                    {
                        ["q4"] = new { files = new[] { Part("transformer", Gated, transformer), Part("vae", Open, vae) } },
                    },
                    license = "FLUX.1 [dev] Non-Commercial License",
                },
            },
        }));
        return ModelDownloads.DownloadPartsAsync(http, catalog, root, "gated-fill", "q4", null, TestContext.Current.CancellationToken, TimeSpan.Zero);
    }

    private static object Part(string role, string url, byte[] bytes) =>
        new { role, file = new { url, bytes = bytes.LongLength, sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) } };

    /// <summary>huggingface.co's gate: 401 without the token, 403 with another, the file with it.</summary>
    private sealed class Gate(byte[] gated, byte[] open, string accepted) : HttpMessageHandler
    {
        public Dictionary<string, int> Asked { get; } = [];

        public Dictionary<string, string?> Authorization { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.AbsoluteUri;
            Asked[url] = Asked.GetValueOrDefault(url) + 1;
            Authorization[url] = request.Headers.Authorization?.ToString();
            if (url == Open)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(open) });
            }

            HttpStatusCode status = request.Headers.Authorization is null ? HttpStatusCode.Unauthorized
                : request.Headers.Authorization.Parameter == accepted ? HttpStatusCode.OK
                : HttpStatusCode.Forbidden;
            return Task.FromResult(status == HttpStatusCode.OK
                ? new HttpResponseMessage(status) { Content = new ByteArrayContent(gated) }
                : new HttpResponseMessage(status));
        }
    }
}
