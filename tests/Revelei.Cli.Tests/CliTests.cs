using System.Text.Json;
using Revelei.Imaging;

namespace Revelei.Cli.Tests;

/// <summary>
/// PB97: revelei-cli makes an image without a window and says where it wrote it, refuses what it
/// cannot do with exit code 2 and the reason, and lists the installed models. The stand-in engine
/// and a staged model stand in for stable-diffusion.cpp and its gigabytes.
/// </summary>
public sealed class CliTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pb97-" + Guid.NewGuid().ToString("N"));

    public CliTests()
    {
        // The UI cases' staged model: an installed.json naming three stand-in files in .shared.
        string fixtures = Path.Combine(Repository.Root, "cases", "fixtures", "generation");
        Directory.CreateDirectory(Path.Combine(Models, "z-image-turbo"));
        Directory.CreateDirectory(Path.Combine(Models, ".shared"));
        File.Copy(Path.Combine(fixtures, "z-image-turbo", "installed.json"), Path.Combine(Models, "z-image-turbo", "installed.json"));
        foreach (string file in Directory.GetFiles(Path.Combine(fixtures, "shared")))
        {
            File.Copy(file, Path.Combine(Models, ".shared", Path.GetFileName(file)));
        }
    }

    private string Models => Path.Combine(root, "models");

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task GenerateWritesTheImageAndAnswersInJson()
    {
        string file = Path.Combine(root, "out", "fox.png");

        (int code, string stdout, string stderr) = await Run("generate", "--prompt", "A red fox", "--out", file, "--seed", "42", "--steps", "3", "--size", "128x64", "--models", Models, "--engine", "fake", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal(file, answer.RootElement.GetProperty("file").GetString());
        Assert.Equal(42, answer.RootElement.GetProperty("seed").GetInt64());
        Assert.Equal("z-image-turbo", answer.RootElement.GetProperty("model").GetString());
        Assert.Equal((128, 64), (ImageDecoder.Decode(file).Width, ImageDecoder.Decode(file).Height));
        Assert.Equal("A red fox", GenerationParameters.Parse(EmbeddedParameters.Read(file))!.Prompt);
        Assert.Contains("sampling 3/3", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMissingModelIsRefusedByNameAndNothingIsDownloaded()
    {
        (int code, _, string stderr) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "x.png"), "--model", "flux-2-klein-4b", "--models", Models, "--engine", "fake");

        Assert.Equal(2, code);
        Assert.StartsWith("flux-2-klein-4b is not installed in", stderr, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(Models, "flux-2-klein-4b")));
    }

    [Theory]
    [InlineData("generate", "--prompt", "x")]
    [InlineData("generate", "--bogus", "1")]
    [InlineData("generate", "--size", "100x100")]
    [InlineData("paint")]
    public async Task ARequestThatDoesNotReadIsRefusedWithTwo(params string[] args) => Assert.Equal(2, (await Run(args)).Code);

    [Fact]
    public async Task AFailedRunExitsThreeAndSaysWhy()
    {
        (int code, _, string stderr) = await Run("generate", "--prompt", "oom-ram", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake", "--steps", "2");

        Assert.Equal(3, code);
        Assert.Contains("System memory ran out", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModelsListsWhatIsInstalled()
    {
        (int code, string stdout, _) = await Run("models", "--models", Models, "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal("z-image-turbo", Assert.Single(answer.RootElement.EnumerateArray()).GetProperty("name").GetString());
    }

    private static async Task<(int Code, string Stdout, string Stderr)> Run(params string[] args)
    {
        using StringWriter stdout = new(), stderr = new();
        int code = await Cli.RunAsync(args, stdout, stderr, TestContext.Current.CancellationToken);
        return (code, stdout.ToString().Trim(), stderr.ToString());
    }
}
