using System.IO;
using Revelei.Inference;

namespace Revelei.App.Tests;

/// <summary>PB39: every flag parses both ways, and anything else is refused with a message that names it.</summary>
public sealed class CommandLineTests
{
    [Fact]
    public void ManifestNamesAFileThatMustExist()
    {
        // PB59: the UI cases' download fixture, read in place of the pinned manifest.
        string manifest = Path.Combine(Repository.Root, "cases", "fixtures", "download", "manifest.json");

        Assert.Equal(manifest, CommandLine.Parse(["--manifest", manifest]).Options!.Manifest);
        Assert.Equal("--manifest nowhere.json is not a file.", CommandLine.Parse(["--manifest", "nowhere.json"]).Error);
    }

    [Fact]
    public void NoArgumentsIsAPlainStart()
    {
        ParsedCommandLine parsed = CommandLine.Parse([]);

        Assert.True(parsed.Ok);
        Assert.Equal(new AppOptions(), parsed.Options);
        Assert.Equal(AppOptions.DefaultModels, parsed.Options!.ModelsFolder);
    }

    [Fact]
    public void AChosenModelsFolderIsUsedUnlessModelsOverridesIt()
    {
        // PB74: the folder the person chose in settings; --models stays the tests' and the bench's.
        string chosen = Path.Combine(Path.GetTempPath(), "pb-chosen-" + Guid.NewGuid().ToString("N"));
        AppOptions options = new(ChosenModels: chosen);

        Assert.Equal(chosen, options.ModelsFolder);
        Assert.Equal([AppOptions.BundledModels, chosen], options.ModelFolders);
        Assert.True(options.ChosenModelsMissing);
        Assert.Equal("given", (options with { Models = "given" }).ModelsFolder);
        Assert.False((options with { Models = "given" }).ChosenModelsMissing);
        Assert.False(new AppOptions().ChosenModelsMissing);
    }

    [Fact]
    public void EngineNamesAFolderOrTheFakeOne()
    {
        // PB80: --engine fake is the UI cases' stand-in for stable-diffusion.cpp.
        Assert.Equal(["--fake"], CommandLine.Parse(["--engine", "fake"]).Options!.EngineArguments);
        Assert.Equal(["--engine", Repository.Root], CommandLine.Parse(["--engine", Repository.Root]).Options!.EngineArguments);
        Assert.Equal("--engine nowhere is not a folder, nor fake.", CommandLine.Parse(["--engine", "nowhere"]).Error);
    }

    [Fact]
    public void ADownloadedCudaEngineIsPreferredUnlessEngineNamesOne()
    {
        // PB99: the Models panel's engine-cuda12, 12 times faster on NVIDIA, before the bundled Vulkan one.
        string models = Path.Combine(Path.GetTempPath(), "pb99-models-" + Guid.NewGuid().ToString("N"));
        string cuda = Path.Combine(models, AppOptions.CudaEngine);
        Directory.CreateDirectory(cuda);
        File.WriteAllText(Path.Combine(cuda, "stable-diffusion.dll"), "x");
        try
        {
            Assert.Equal(["--engine", cuda], new AppOptions(Models: models).EngineArguments);
            Assert.Equal(["--fake"], new AppOptions(Models: models, Engine: "fake").EngineArguments);
        }
        finally
        {
            Directory.Delete(models, recursive: true);
        }
    }

    [Fact]
    public void GeneratedNamesTheFolderCreateSavesToOverTheChosenOne()
    {
        // PB82: Pictures\Revelei Generated, unless the person chose another or --generated names one.
        Assert.Equal(GeneratedImages.DefaultFolder, new AppOptions().GeneratedFolder);
        Assert.Equal("chosen", new AppOptions(ChosenGenerated: "chosen").GeneratedFolder);
        Assert.Equal("given", (CommandLine.Parse(["--generated", "given"]).Options! with { ChosenGenerated = "chosen" }).GeneratedFolder);
    }

    [Fact]
    public void AGeneratedImageIsSavedByDateAndSeedWithoutOverwritingAnother()
    {
        // PB82: two images in the same second with the same seed keep both.
        string folder = Path.Combine(Path.GetTempPath(), "pb82-generated-" + Guid.NewGuid().ToString("N"));
        DateTime made = new(2026, 11, 26, 18, 45, 12, DateTimeKind.Local);
        try
        {
            Revelei.Imaging.RgbaImage image = new(4, 2);
            string first = GeneratedImages.Save(image, folder, made, 42);
            string second = GeneratedImages.Save(image, folder, made, 42);

            Assert.Equal(Path.Combine(folder, "2026-11-26 184512 seed 42.png"), first);
            Assert.Equal(Path.Combine(folder, "2026-11-26 184512 seed 42 (2).png"), second);
            Assert.Equal((4, 2), Revelei.Imaging.ImageDecoder.Decode(first) is { } read ? (read.Width, read.Height) : default);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SettingsRoundTripAndADamagedFileReadsAsTheDefaults()
    {
        string folder = Path.Combine(Path.GetTempPath(), "pb-settings-" + Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder, "settings.json");
        try
        {
            Assert.Equal(new AppSettings(), AppSettings.Load(file));
            new AppSettings(@"D:\Models").Save(file);
            Assert.Equal(@"D:\Models", AppSettings.Load(file).ModelsFolder);

            File.WriteAllText(file, "{ not json");
            Assert.Equal(new AppSettings(), AppSettings.Load(file));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void EveryFlagParsesWithASpaceOrAnEqualsSign()
    {
        ParsedCommandLine parsed = CommandLine.Parse(
            ["--open", @"C:\photos\a b.jpg", "--models=D:\\models", "--provider", "cpu", "--export=out.png", "--quality", "High"]);

        Assert.Equal(
            new AppOptions(@"C:\photos\a b.jpg", @"D:\models", ProviderPreference.Cpu, "out.png", QualityMode.High),
            parsed.Options);
        Assert.Equal(@"D:\models", parsed.Options!.ModelsFolder);
        Assert.Equal([@"D:\models"], parsed.Options.ModelFolders);
    }

    [Fact]
    public void WithoutModelsTheBundledSetIsReadBeforeTheDownloads()
    {
        // PB51: the installer's models beside the exe, then the folder downloads go to.
        AppOptions options = new();

        Assert.Equal([Path.Combine(AppContext.BaseDirectory, "models"), AppOptions.DefaultModels], options.ModelFolders);
    }

    [Theory]
    [InlineData("auto", ProviderPreference.Auto)]
    [InlineData("dml", ProviderPreference.DirectML)]
    [InlineData("cpu", ProviderPreference.Cpu)]
    [InlineData("winml", ProviderPreference.WindowsML)] // PB43
    public void TheProviderFlagTakesItsFourValues(string value, ProviderPreference expected) =>
        Assert.Equal(expected, CommandLine.Parse(["--provider", value]).Options!.Provider);

    [Theory]
    [InlineData("standard", QualityMode.Standard)]
    [InlineData("compact", QualityMode.Standard)] // PB29: the earlier name still runs a script
    [InlineData("high", QualityMode.High)]
    public void TheQualityFlagNamesStandardOrHigh(string value, QualityMode expected) =>
        Assert.Equal(expected, CommandLine.Parse(["--quality", value]).Options!.Quality);

    [Theory]
    [InlineData(new[] { "--zoom", "2" }, "Unknown option --zoom")]
    [InlineData(new[] { "photo.jpg" }, "use --open \"photo.jpg\"")]
    [InlineData(new[] { "--open" }, "--open needs a value")]
    [InlineData(new[] { "--open", "--models", "x" }, "--open needs a value")]
    [InlineData(new[] { "--export=" }, "--export needs a value")]
    [InlineData(new[] { "--provider", "cuda" }, "not one of auto, winml, dml, cpu")]
    [InlineData(new[] { "--quality", "fast" }, "not one of standard, high")]
    [InlineData(new[] { "--open", "a.jpg", "--open", "b.jpg" }, "--open is given twice")]
    public void AnythingElseIsRefusedWithAMessage(string[] args, string message)
    {
        ParsedCommandLine parsed = CommandLine.Parse(args);

        Assert.False(parsed.Ok);
        Assert.Contains(message, parsed.Error, StringComparison.Ordinal);
    }
}
