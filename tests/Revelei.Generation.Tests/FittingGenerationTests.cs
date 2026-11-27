namespace Revelei.Generation.Tests;

/// <summary>
/// PB81: a generation that runs out of memory retries in the order that fits (the model in RAM,
/// then the image decoded in tiles), names each retry, remembers what worked per model and size,
/// and past the last retry says which memory ran out instead of failing with the engine's words.
/// The fake engine's "oom-*" prompts speak ggml's own out-of-memory lines.
/// </summary>
public sealed class FittingGenerationTests : IDisposable
{
    private static readonly string Host = Path.Combine(AppContext.BaseDirectory, "Revelei.Generation.Host.exe");
    private readonly string fitsFile = Path.Combine(Path.GetTempPath(), $"pb81-fits-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(fitsFile);

    [Theory]
    [InlineData("ggml_backend_cuda_buffer_type_alloc_buffer: allocating 11520.00 MiB on device 0: cudaMalloc failed: out of memory", GenerationMemory.Video)]
    [InlineData("ggml_gallocr_reserve_n: failed to allocate CUDA0 buffer of size 6442450944", GenerationMemory.Video)]
    [InlineData("ggml_vulkan: Device memory allocation of size 4294967296 failed. vk::Device::allocateMemory: ErrorOutOfDeviceMemory", GenerationMemory.Video)]
    [InlineData("ggml_backend_cpu_buffer_type_alloc_buffer: failed to allocate buffer of size 12079595520", GenerationMemory.System)]
    [InlineData("std::bad_alloc", GenerationMemory.System)]
    [InlineData("qwen3 compute buffer: failed during workspace capacity check", GenerationMemory.Video)] // PB112
    [InlineData("vae encode compute failed", GenerationMemory.Video)] // PB112
    [InlineData("get_learned_condition: unknown tokenizer", GenerationMemory.None)]
    [InlineData(null, GenerationMemory.None)]
    public void TheEnginesOutOfMemoryLinesAreToldApartByWhichMemoryRanOut(string? message, GenerationMemory memory) =>
        Assert.Equal(memory, GenerationMemoryFailures.Classify(message));

    [Fact]
    public async Task VideoMemoryRunningOutRetriesWithTheModelInRamAndRemembersIt()
    {
        await using GenerationClient client = new(Host, ["--fake"]);
        GenerationFits fits = new(fitsFile);
        List<string> notices = [];

        (_, GenerationRequest used) = await FittingGeneration.GenerateAsync(client, Request("oom-gpu"), fits, new Inline(notices), null, TestContext.Current.CancellationToken);

        Assert.True(used.Offload);
        Assert.False(used.VaeTiling);
        Assert.Equal(["Video memory ran out, so the model is loaded again from RAM: slower, but it fits."], notices);

        // The next run at this size starts from what worked, so it never runs out again.
        notices.Clear();
        (_, GenerationRequest again) = await FittingGeneration.GenerateAsync(client, Request("oom-gpu"), fits, new Inline(notices), null, TestContext.Current.CancellationToken);
        Assert.True(again.Offload);
        Assert.Equal(["Starting with the model in RAM, which is what fitted last time at this size."], notices);

        // Another size is its own question.
        Assert.False(fits.Apply(Request("oom-gpu") with { Width = 32 }).Offload);
    }

    [Fact]
    public async Task ADecodeThatRunsOutAfterOffloadingRetriesInTiles()
    {
        await using GenerationClient client = new(Host, ["--fake"]);
        List<string> notices = [];

        (_, GenerationRequest used) = await FittingGeneration.GenerateAsync(client, Request("oom-vae"), new GenerationFits(fitsFile), new Inline(notices), null, TestContext.Current.CancellationToken);

        Assert.True(used.Offload);
        Assert.True(used.VaeTiling);
        Assert.Equal(2, notices.Count);
        Assert.Equal("Video memory ran out, so the image is decoded again in tiles.", notices[1]);
    }

    [Fact]
    public async Task PastTheLastRetryItSaysWhichMemoryRanOutAndWhatToTry()
    {
        await using GenerationClient client = new(Host, ["--fake"]);

        GenerationOutOfMemoryException failed = await Assert.ThrowsAsync<GenerationOutOfMemoryException>(() =>
            FittingGeneration.GenerateAsync(client, Request("oom-ram"), new GenerationFits(fitsFile), null, null, TestContext.Current.CancellationToken));

        Assert.Equal(GenerationMemory.System, failed.Memory);
        Assert.Equal("System memory ran out even with the image decoded in tiles. Try the next quantisation down, or a smaller size.", failed.Message);
        Assert.False(File.Exists(fitsFile));
    }

    [Fact]
    public async Task AFailureThatIsNotMemoryIsNotRetried()
    {
        await using GenerationClient client = new(Host, ["--fake"]);
        List<string> notices = [];

        await Assert.ThrowsAsync<GenerationFailedException>(() =>
            FittingGeneration.GenerateAsync(client, Request("crash"), new GenerationFits(fitsFile), new Inline(notices), null, TestContext.Current.CancellationToken));

        Assert.Empty(notices);
    }

    [Fact]
    public void ADamagedFitsFileCostsARetryNotAGeneration()
    {
        File.WriteAllText(fitsFile, "{ not json");

        Assert.Equal(Request("a fox"), new GenerationFits(fitsFile).Apply(Request("a fox")));
    }

    private static GenerationRequest Request(string prompt) => new("d.gguf", "te.gguf", "vae.safetensors", prompt, 64, 48, 3, Seed: 7);

    private sealed class Inline(List<string> seen) : IProgress<string>
    {
        public void Report(string value)
        {
            lock (seen)
            {
                seen.Add(value);
            }
        }
    }
}
