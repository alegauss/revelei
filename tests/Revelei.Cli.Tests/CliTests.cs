using System.Text.Json;
using Revelei.Imaging;
using Revelei.Inference;

namespace Revelei.Cli.Tests;

/// <summary>
/// PB97: revelei-cli makes an image without a window and says where it wrote it, refuses what it
/// cannot do with exit code 2 and the reason, and lists the installed models. The stand-in engine
/// and a staged model stand in for stable-diffusion.cpp and its gigabytes.
/// </summary>
public sealed class CliTests : IDisposable
{
    private const string StandIn = "stand-in-diffusion";

    private readonly string root =Path.Combine(Path.GetTempPath(), "pb97-" + Guid.NewGuid().ToString("N"));

    public CliTests()
    {
        // The UI cases' staged model: an installed.json naming three stand-in files in .shared,
        // under a name no catalog lists, so no fit verdict judges them by the desk's memory (PB104).
        string fixtures = Path.Combine(Repository.Root, "cases", "fixtures", "generation");
        Directory.CreateDirectory(Path.Combine(Models, StandIn));
        Directory.CreateDirectory(Path.Combine(Models, ".shared"));
        File.Copy(Path.Combine(fixtures, StandIn, "installed.json"), Path.Combine(Models, StandIn, "installed.json"));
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
        Assert.Equal(StandIn, answer.RootElement.GetProperty("model").GetString());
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
    [InlineData("reframe", "--seam-init", "streaks")]
    [InlineData("reframe", "--seam-band", "0.9")]
    [InlineData("reframe", "--seam-match", "maybe")]
    [InlineData("reframe", "--seam-blend", "7")]
    [InlineData("reframe", "--harmonise", "0.9")]
    [InlineData("reframe", "--via", "kontext")]
    [InlineData("generate", "--upscale", "3")]
    public async Task ARequestThatDoesNotReadIsRefusedWithTwo(params string[] args) => Assert.Equal(2, (await Run(args)).Code);

    [Fact]
    public async Task AFailedRunExitsThreeAndSaysWhy()
    {
        (int code, _, string stderr) = await Run("generate", "--prompt", "oom-ram", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake", "--steps", "2");

        Assert.Equal(3, code);
        Assert.Contains("System memory ran out", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EditStartsFromTheImageAtItsOwnSize()
    {
        string image = Solid("start.png", 96, 64);
        string file = Path.Combine(root, "edited.png");

        (int code, _, _) = await Run("edit", "--image", image, "--prompt", "a fox", "--strength", "0", "--out", file, "--models", Models, "--engine", "fake", "--steps", "2");

        Assert.Equal(0, code);
        RgbaImage edited = ImageDecoder.Decode(file);
        Assert.Equal((96, 64), (edited.Width, edited.Height));
        Assert.Equal(RgbaImage.From8(200), edited.Row(10)[40]);
    }

    [Fact]
    public async Task AReferenceImageOnAModelThatTakesNoneIsRefusedBeforeAnythingRuns()
    {
        string image = Solid("start.png", 64, 64);

        (int code, _, string stderr) = await Run("edit", "--image", image, "--reference", image, "--prompt", "a fox", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake");

        Assert.Equal(2, code);
        Assert.Contains("cannot take reference images", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReframeWidensAPortraitTo16By9()
    {
        string image = Solid("portrait.png", 64, 96);
        string file = Path.Combine(root, "wide.png");

        (int code, string stdout, _) = await Run("reframe", "--image", image, "--aspect", "16:9", "--prompt", "a painted orange field, flat colour", "--out", file, "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal((171, 96), (answer.RootElement.GetProperty("width").GetInt32(), answer.RootElement.GetProperty("height").GetInt32()));
    }

    [Fact]
    public async Task UpscaleRunsRealEsrganOnTheResultAndTheAnswerNamesBothSizes()
    {
        // PB111: the UI cases' stand-in Real-ESRGAN, which scales by its factor.
        StageUpscalers();
        string file = Path.Combine(root, "big.png");

        (int code, string stdout, string stderr) = await Run("generate", "--prompt", "A red fox", "--out", file, "--size", "128x64", "--upscale", "2", "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal((256, 128, 128, 64), (answer.RootElement.GetProperty("width").GetInt32(), answer.RootElement.GetProperty("height").GetInt32(), answer.RootElement.GetProperty("model_width").GetInt32(), answer.RootElement.GetProperty("model_height").GetInt32()));
        Assert.Equal("realesrgan-x2plus", answer.RootElement.GetProperty("upscaler").GetString());
        Assert.Contains("upscaling 128x64 by 2", stderr, StringComparison.Ordinal);
        Assert.Equal((256, 128), (ImageDecoder.Decode(file).Width, ImageDecoder.Decode(file).Height));
    }

    [Fact]
    public async Task ASizePastWhatTheModelWasTrainedForIsGeneratedSmallerAndUpscaledToIt()
    {
        StageUpscalers();

        (int code, string stdout, _) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "wide.png"), "--size", "2560x1440", "--models", Models, "--engine", "fake", "--steps", "1", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal((2560, 1440, 1280, 720), (answer.RootElement.GetProperty("width").GetInt32(), answer.RootElement.GetProperty("height").GetInt32(), answer.RootElement.GetProperty("model_width").GetInt32(), answer.RootElement.GetProperty("model_height").GetInt32()));
    }

    [Fact]
    public async Task UpscaleWithoutItsModelIsRefusedBeforeAnythingRuns()
    {
        (int code, _, string stderr) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "x.png"), "--upscale", "4", "--models", Models, "--engine", "fake");

        Assert.Equal(2, code);
        Assert.Contains("\n--upscale 4 needs realesrgan-x4plus", stderr, StringComparison.Ordinal);
        Assert.Contains("revelei-cli models download realesrgan-x4plus fetches it", stderr, StringComparison.Ordinal); // PB117
    }

    [Fact]
    public async Task ALargeSizeWithNoUpscalerSaysWhereItLookedAndHowToFetchIt()
    {
        // PB117: Jogarei's 2560x1440 backgrounds were drawn straight from the model, and the warning
        // said only "not installed".
        (int code, _, string stderr) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "x.png"), "--size", "2560x1440", "--models", Models, "--engine", "fake", "--steps", "1");

        Assert.Equal(0, code);
        Assert.Contains($"realesrgan-x2plus is in neither {Options.BundledModels} nor {Models}, so 2560x1440 is generated directly", stderr, StringComparison.Ordinal);
        Assert.Contains("revelei-cli models download realesrgan-x2plus fetches it.", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReframeIsUpscaledAfterTheOriginalIsPutBack()
    {
        StageUpscalers();
        string image = Solid("portrait.png", 64, 96);

        (int code, string stdout, _) = await Run("reframe", "--image", image, "--aspect", "16:9", "--prompt", "a painted field", "--upscale", "2", "--out", Path.Combine(root, "wide.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal((342, 192), (answer.RootElement.GetProperty("width").GetInt32(), answer.RootElement.GetProperty("height").GetInt32()));
    }

    [Fact]
    public async Task AReframeRetriesWhatRunsOutOfVideoMemoryAndSaysWhatItTook()
    {
        // PB112: reframe called the engine directly, so the workspace failure ended it with exit 3.
        string image = Solid("portrait.png", 64, 96);

        (int code, string stdout, string stderr) = await Run("reframe", "--image", image, "--aspect", "16:9", "--prompt", "oom-workspace", "--out", Path.Combine(root, "wide.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.True(answer.RootElement.GetProperty("model_in_ram").GetBoolean());
        Assert.Equal("fake", answer.RootElement.GetProperty("engine").GetString());
        Assert.Contains("Video memory ran out, so the model is loaded again from RAM", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailureAfterEveryRetryGivesTheVideoMemoryFigures()
    {
        Cli.VideoMemory.Value = () => ("NVIDIA GeForce RTX 4060", 900L << 20, 8L << 30);

        (int code, _, string stderr) = await Run("generate", "--prompt", "oom-vram", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake", "--steps", "2");

        Assert.Equal(3, code);
        Assert.Contains("Video memory ran out even with the model in RAM and the image decoded in tiles.", stderr, StringComparison.Ordinal);
        Assert.True(System.Text.RegularExpressions.Regex.IsMatch(stderr, @"900 MB of the NVIDIA GeForce RTX 4060's 8([.,]0)? GB of video memory is free; another program may be holding the rest\."), stderr);
    }

    [Fact]
    public void AModelThatNeedsMoreVideoMemoryThanIsFreeIsSaidToBeLoadedFromRam()
    {
        // PB112: Z-Image Turbo q4_k needs 5.6 GB; with 1 GB free, it starts from RAM and says why.
        GenerationModel zImage = new("z-image-turbo", "Z-Image Turbo", "q4_k", "t", "te", "v", GenerationModels.Fallback, null);
        Cli.VideoMemory.Value = () => ("NVIDIA GeForce RTX 4060", 1L << 30, 8L << 30);
        string said = Cli.VideoShortfall(zImage)!;
        Cli.VideoMemory.Value = () => ("NVIDIA GeForce RTX 4060", 7L << 30, 8L << 30);

        Assert.StartsWith("Z-Image Turbo q4_k needs ", said, StringComparison.Ordinal);
        Assert.Matches(@"1([.,]0)? GB of the NVIDIA GeForce RTX 4060's 8([.,]0)? GB is free", said);
        Assert.Null(Cli.VideoShortfall(zImage));
    }

    private void StageUpscalers()
    {
        foreach (string model in (string[])["realesrgan-x2plus", "realesrgan-x4plus"])
        {
            string from = Path.Combine(Repository.Root, "cases", "fixtures", "models", model);
            Directory.CreateDirectory(Path.Combine(Models, model));
            foreach (string file in Directory.GetFiles(from))
            {
                File.Copy(file, Path.Combine(Models, model, Path.GetFileName(file)));
            }
        }
    }

    [Fact]
    public async Task ReframeViaEditIsRefusedOnAModelThatTakesNoReferenceBeforeAnythingRuns()
    {
        // PB110: the original goes as a reference image, which the stand-in model does not take.
        string image = Solid("portrait.png", 64, 96);

        (int code, _, string stderr) = await Run("reframe", "--image", image, "--aspect", "16:9", "--via", "edit", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake");

        Assert.Equal(2, code);
        Assert.Contains("cannot take reference images", stderr, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReframeWithNoPromptOnATextToImageModelIsRefusedUnlessNoCaptionSaysSo()
    {
        // PB107: an empty prompt put a painted key art in a photo of a street; the person describes it, or opts out.
        string image = Solid("portrait.png", 64, 96);

        (int refused, _, string why) = await Run("reframe", "--image", image, "--aspect", "16:9", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake", "--steps", "2");
        (int blind, _, _) = await Run("reframe", "--image", image, "--aspect", "16:9", "--no-caption", "--out", Path.Combine(root, "y.png"), "--models", Models, "--engine", "fake", "--steps", "2");

        Assert.Equal((2, 0), (refused, blind));
        Assert.Contains("\nReframe with no --prompt on stand-in-diffusion, a text-to-image model, invents a scene", why, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(root, "x.png")));
    }

    [Fact]
    public async Task ModelsListsWhatIsInstalled()
    {
        (int code, string stdout, _) = await Run("models", "--models", Models, "--json");

        Assert.Equal(0, code);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal(StandIn, Assert.Single(answer.RootElement.EnumerateArray()).GetProperty("name").GetString());
    }

    [Fact]
    public async Task InstallingASecondModelLeavesTheDefaultWhereItWas()
    {
        // PB114: the default was the first folder by name, so a model downloaded mid-batch took over
        // every later job; the first job's default is now kept, and said on the first line.
        (int first, string firstOut, string firstErr) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "1.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");
        InstallSecond("aaa-second"); // before stand-in-diffusion in folder order
        (int second, string secondOut, _) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "2.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal((0, 0), (first, second));
        Assert.StartsWith($"using {StandIn}, the default; pass --model to choose", firstErr, StringComparison.Ordinal);
        using JsonDocument before = JsonDocument.Parse(firstOut), after = JsonDocument.Parse(secondOut);
        Assert.Equal(StandIn, before.RootElement.GetProperty("model").GetString());
        Assert.Equal(StandIn, after.RootElement.GetProperty("model").GetString());
    }

    [Fact]
    public async Task ModelsDefaultSetsTheModelUsedWithoutModelAndRefusesOneNotInstalled()
    {
        // PB114: the default a person chooses once, the same file Create writes when a model is picked.
        InstallSecond("aaa-second");

        (int set, string named, _) = await Run("models", "default", "aaa-second", "--models", Models);
        (int read, string shown, _) = await Run("models", "default", "--models", Models, "--json");
        (int refused, _, string why) = await Run("models", "default", "qwen-image", "--models", Models);
        (int made, string madeOut, _) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "x.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");
        (int chosen, string chosenOut, string quiet) = await Run("generate", "--prompt", "A red fox", "--out", Path.Combine(root, "y.png"), "--model", StandIn, "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal((0, 0, 2, 0, 0), (set, read, refused, made, chosen));
        Assert.Equal("aaa-second", named);
        using JsonDocument answer = JsonDocument.Parse(shown), madeAnswer = JsonDocument.Parse(madeOut), chosenAnswer = JsonDocument.Parse(chosenOut);
        Assert.Equal("aaa-second", answer.RootElement.GetProperty("model").GetString());
        Assert.StartsWith("qwen-image is not an installed generation model", why, StringComparison.Ordinal);
        Assert.Equal("aaa-second", madeAnswer.RootElement.GetProperty("model").GetString());
        Assert.Equal(StandIn, chosenAnswer.RootElement.GetProperty("model").GetString());
        Assert.DoesNotContain("the default", quiet, StringComparison.Ordinal);
        Assert.Equal("aaa-second", GenerationModels.StoredDefault(Models));
    }

    [Fact]
    public async Task AReframeWithoutViaTakesTheEditPathWhenTheModelTakesReferencesAndSaysWhich()
    {
        // PB115: FLUX.2 klein through the edit path with no prompt left no seam on Jogarei's key arts,
        // so it is what a reframe does unless --via says otherwise.
        string image = Solid("portrait.png", 64, 96);
        InstallSecond("flux-2-klein-4b", quantisation: "stand-in"); // the catalog's inputs, no fit verdict

        (int code, string stdout, string stderr) = await Run("reframe", "--image", image, "--aspect", "16:9", "--model", "flux-2-klein-4b", "--out", Path.Combine(root, "wide.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");
        (int fill, string fillOut, _) = await Run("reframe", "--image", image, "--aspect", "16:9", "--model", "flux-2-klein-4b", "--via", "fill", "--prompt", "a field", "--out", Path.Combine(root, "fill.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal((0, 0), (code, fill));
        Assert.Contains("reframing through the edit path", stderr, StringComparison.Ordinal);
        using JsonDocument answer = JsonDocument.Parse(stdout), fillAnswer = JsonDocument.Parse(fillOut);
        Assert.Equal("edit", answer.RootElement.GetProperty("via").GetString());
        Assert.Equal("fill", fillAnswer.RootElement.GetProperty("via").GetString());
    }

    [Fact]
    public async Task AReframeWithoutViaOnAModelThatTakesNoReferenceOutpaintsAndSaysSo()
    {
        // PB115: the fallback, where --via edit is refused for the same model.
        string image = Solid("portrait.png", 64, 96);

        (int code, string stdout, string stderr) = await Run("reframe", "--image", image, "--aspect", "16:9", "--prompt", "a painted field", "--out", Path.Combine(root, "wide.png"), "--models", Models, "--engine", "fake", "--steps", "2", "--json");

        Assert.Equal(0, code);
        Assert.Contains("reframing by outpainting (the fill path): stand-in-diffusion takes no reference image", stderr, StringComparison.Ordinal);
        using JsonDocument answer = JsonDocument.Parse(stdout);
        Assert.Equal("fill", answer.RootElement.GetProperty("via").GetString());
    }

    // A second installed model sharing the stand-in's files, under another folder name.
    private void InstallSecond(string name, string? quantisation = null)
    {
        Directory.CreateDirectory(Path.Combine(Models, name));
        string record = File.ReadAllText(Path.Combine(Models, StandIn, "installed.json"));
        File.WriteAllText(Path.Combine(Models, name, "installed.json"), quantisation is null ? record : record.Replace("\"q4_k\"", $"\"{quantisation}\"", StringComparison.Ordinal));
    }

    private string Solid(string name, int width, int height)
    {
        RgbaImage image = new(width, height);
        Span<ushort> samples = image.Samples;
        for (int p = 0; p < samples.Length; p += 4)
        {
            (samples[p], samples[p + 1], samples[p + 2], samples[p + 3]) = (RgbaImage.From8(200), RgbaImage.From8(100), RgbaImage.From8(50), RgbaImage.Max);
        }

        string path = Path.Combine(root, name);
        ImageEncoder.Save(image, path, new EncodeOptions(ImageFormat.Png));
        return path;
    }

    private async Task<(int Code, string Stdout, string Stderr)> Run(params string[] args)
    {
        Cli.FitsPath.Value = Path.Combine(root, "generation-fits.json"); // never the person's own (PB112)
        using StringWriter stdout = new(), stderr = new();
        int code = await Cli.RunAsync(args, stdout, stderr, TestContext.Current.CancellationToken);
        return (code, stdout.ToString().Trim(), stderr.ToString());
    }
}
