using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Revelei.Architecture.Tests;

/// <summary>
/// PB53: the installer refuses a Windows the app cannot run on. Windows ML's own README names
/// Windows 10 19H1 (build 18362) as its minimum, and every operation runs through it (PB43).
/// </summary>
public sealed partial class InstallerTests
{
    // The package version the floor below was read from; an upgrade has to be checked again.
    private const string WindowsMLVersion = "2.1.74";
    private static readonly Version WindowsMLMinimum = new(10, 0, 18362);

    [Fact]
    public void TheInstallerRefusesAWindowsOlderThanWindowsMLNeeds()
    {
        string script = File.ReadAllText(Path.Combine(Repository.Root, "build", "installer.iss"));
        Match line = MinVersion().Match(script);

        Assert.True(line.Success, "installer.iss sets no MinVersion");
        Assert.True(Version.Parse(line.Groups[1].Value) >= WindowsMLMinimum, $"MinVersion={line.Groups[1].Value} is below Windows ML's {WindowsMLMinimum}");
    }

    [Fact]
    public void TheFloorWasReadForTheWindowsMLPackageTheAppReferences()
    {
        string? version = XDocument.Load(Path.Combine(Repository.Root, "src", "Revelei.Inference", "Revelei.Inference.csproj"))
            .Descendants("PackageReference")
            .FirstOrDefault(reference => reference.Attribute("Include")?.Value == "Microsoft.Windows.AI.MachineLearning")
            ?.Attribute("Version")?.Value;

        Assert.True(
            version == WindowsMLVersion,
            $"Microsoft.Windows.AI.MachineLearning is {version}; read its README's minimum Windows, then update WindowsMLVersion and, if it rose, MinVersion in installer.iss.");
    }

    [Fact]
    public void TheInstallerLeavesOutTheModelsFirstUseDownloads()
    {
        // PB58: GFPGAN, RMBG-1.4 and ViTMatte are fetched when their operation is first used.
        string script = File.ReadAllText(Path.Combine(Repository.Root, "build", "stage-models.ps1"));
        string[] staged = [.. Quoted().Matches(Required().Match(script).Groups[1].Value).Select(m => m.Groups[1].Value)];

        Assert.Equal(["realesrgan-x4plus", "realesrgan-x2plus", "yunet-2023mar", "scunet-color-real-psnr"], staged);
    }

    [Fact]
    public void TheBundledEngineIsTheReleaseTheHostsStructsWereLaidOutFor()
    {
        // PB83: another release loads and then misreads every struct, so the two pins move together.
        string staged = File.ReadAllText(Path.Combine(Repository.Root, "build", "stage-engine.ps1"));
        string native = File.ReadAllText(Path.Combine(Repository.Root, "src", "Revelei.Generation.Host", "Native.cs"));

        string release = StagedRelease().Match(staged).Groups[1].Value;
        Assert.NotEmpty(release);
        Assert.Equal(EngineRelease().Match(native).Groups[1].Value, release);
        Assert.Matches(@"\$asset = 'sd-.+-bin-win-vulkan-x64\.zip'", staged);
        Assert.Matches(@"\$sha256 = '[0-9a-f]{64}'", staged);
    }

    [Fact]
    public void ASourceBuildOfTheAppAndTheCliStagesWhatTheInstallerPutsBesideThem()
    {
        // PB116: a dotnet build left the CLI with no engine and no Real-ESRGAN, so a script unpacked
        // the engine by hand. Both projects import the same target, which reuses the installer's own
        // staging scripts, so the pinned release and the bundled set stay one list each.
        foreach (string project in (string[])[Path.Combine("Revelei.Cli", "Revelei.Cli.csproj"), Path.Combine("Revelei.App", "Revelei.App.csproj")])
        {
            Assert.Contains(
                @"..\..\build\StageBeside.targets",
                XDocument.Load(Path.Combine(Repository.Root, "src", project)).Descendants("Import").Select(i => i.Attribute("Project")?.Value));
        }

        string targets = File.ReadAllText(Path.Combine(Repository.Root, "build", "StageBeside.targets"));
        string beside = File.ReadAllText(Path.Combine(Repository.Root, "build", "stage-beside.ps1"));
        Assert.Contains("AfterTargets=\"Build\"", targets, StringComparison.Ordinal);
        Assert.Contains("IgnoreExitCode=\"true\"", targets, StringComparison.Ordinal); // never fails a build
        Assert.Contains("'stage-engine.ps1'", beside, StringComparison.Ordinal);
        Assert.Contains("'stage-models.ps1') -List", beside, StringComparison.Ordinal);
        Assert.DoesNotContain("sha256 =", beside, StringComparison.Ordinal); // no second pin
    }

    [Fact]
    public void ThePublishStagesTheEngineThatBothPackagesCarry()
    {
        // PB83: the installer and the MSIX are both made from artifacts\publish, so staging there is enough.
        string publish = File.ReadAllText(Path.Combine(Repository.Root, "build", "publish.cmd"));

        Assert.Contains(@"stage-engine.ps1"" -Out ""%PUBLISH%\engine""", publish, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePublishWritesTheGenerationHostsOwnExecutable()
    {
        // PB103: a single-file publish of the app folds the host in and writes no exe for it.
        string publish = File.ReadAllText(Path.Combine(Repository.Root, "build", "publish.cmd"));

        Assert.Matches(@"dotnet publish src\\Revelei\.Generation\.Host\\Revelei\.Generation\.Host\.csproj [^\n]*\^\s*\n[^\n]*\^\s*\n[^\n]*--output ""%PUBLISH%""", publish.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void ThePublishPutsTheCommandLineClientBesideTheApp()
    {
        // PB97: a script finds revelei-cli.exe where the installer put Revelei.exe.
        string publish = File.ReadAllText(Path.Combine(Repository.Root, "build", "publish.cmd"));

        Assert.Matches(@"dotnet publish src\\Revelei\.Cli\\Revelei\.Cli\.csproj [^\n]*\^\s*\n[^\n]*\^\s*\n[^\n]*--output ""%PUBLISH%""", publish.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [GeneratedRegex(@"^\$release = '([^']+)'", RegexOptions.Multiline)]
    private static partial Regex StagedRelease();

    [GeneratedRegex(@"EngineRelease = ""([^""]+)""")]
    private static partial Regex EngineRelease();

    [GeneratedRegex(@"^MinVersion=([0-9.]+)\s*$", RegexOptions.Multiline)]
    private static partial Regex MinVersion();

    [GeneratedRegex(@"^\$required = @\((.*?)\)", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Required();

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex Quoted();
}
