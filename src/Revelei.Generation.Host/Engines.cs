using System.Runtime.InteropServices;

namespace Revelei.Generation.Host;

/// <summary>What generates: the native engine, or the stand-in the tests drive.</summary>
internal interface IEngine : IDisposable
{
    /// <summary>Generates one image into <paramref name="output"/> as RGBA8, row by row.</summary>
    /// <param name="request">What to draw.</param>
    /// <param name="output">The file to write.</param>
    /// <param name="progress">Told each stage and step.</param>
    /// <param name="preview">Given a low-resolution RGBA8 frame of the image as it forms, with its size, after a sampling step.</param>
    /// <returns>The image's size, or null when it was cancelled.</returns>
    (int Width, int Height)? Generate(GenerationRequest request, string output, Action<GenerationProgress> progress, Action<byte[], int, int> preview);

    /// <summary>Asks the running generation to stop after its current step; called from another thread.</summary>
    void Cancel();
}

/// <summary>
/// stable-diffusion.cpp through its C API (PB77). The context is kept while the next request names
/// the same files, since loading is the slow part. The engine reports loading, sampling and the
/// VAE's tiles all as steps; the sampling pass is the one whose total is the request's steps.
/// </summary>
internal sealed class NativeEngine : IEngine
{
    private readonly List<nint> strings = [];
    private readonly LogCallback log;
    private readonly List<string> errors = [];
    private ProgressCallback? callback;
    private PreviewCallback? previewing;
    private nint context;
    private (string, string, string, bool, string?, string?)? loaded;
    private volatile bool cancelled;

    public NativeEngine(string folder)
    {
        // ggml finds its backend DLLs (ggml-cuda, ggml-vulkan, ggml-cpu-*) in the working directory.
        Directory.SetCurrentDirectory(folder);
        Native.SetDllDirectory(folder);
        NativeLibrary.SetDllImportResolver(typeof(Native).Assembly, (name, _, _) =>
            name == "stable-diffusion.dll" ? NativeLibrary.Load(Path.Combine(folder, name)) : 0);
        log = (level, text, _) =>
        {
            string line = Marshal.PtrToStringUTF8(text)?.TrimEnd() ?? string.Empty;
            if (level >= 3)
            {
                lock (errors)
                {
                    errors.Add(line);
                }
            }

            if (level >= 2)
            {
                Console.Error.WriteLine(line);
            }
        };
        Native.sd_set_log_callback(log, 0);
    }

    public (int Width, int Height)? Generate(GenerationRequest request, string output, Action<GenerationProgress> progress, Action<byte[], int, int> preview)
    {
        cancelled = false;
        lock (errors)
        {
            errors.Clear();
        }

        Load(request);
        bool sampled = false;
        callback = (step, steps, _, _) =>
        {
            GenerationStage stage = steps == request.Steps && !sampled ? GenerationStage.Sampling
                : sampled ? GenerationStage.Decoding
                : GenerationStage.Loading;
            sampled |= stage == GenerationStage.Sampling && step == steps;
            if (step > 0)
            {
                progress(new GenerationProgress(stage, step, steps));
            }
        };
        Native.sd_set_progress_callback(callback, 0);
        previewing = (_, count, frames, _, _) =>
        {
            if (count > 0 && frames != 0)
            {
                SdImage frame = Marshal.PtrToStructure<SdImage>(frames);
                preview(Rgba(frame), (int)frame.Width, (int)frame.Height);
            }
        };
        Native.sd_set_preview_callback(previewing, 1, 1, true, false, 0);

        SdImgGenParams generate = default;
        Native.sd_img_gen_params_init(ref generate);
        generate.Prompt = Utf8(request.Prompt);
        generate.NegativePrompt = Utf8(request.NegativePrompt ?? string.Empty);
        generate.Width = request.Width;
        generate.Height = request.Height;
        generate.Seed = request.Seed;
        generate.BatchCount = 1;
        generate.SampleParams.SampleSteps = request.Steps;
        generate.SampleParams.Guidance.TxtCfg = request.Guidance;
        generate.VaeTilingParams.Enabled = request.VaeTiling ? (byte)1 : (byte)0;
        List<nint> inputs = [];
        bool ok;
        nint result;
        try
        {
            Inputs(request, ref generate, inputs);
            ok = Native.generate_image(context, ref generate, out result);
        }
        finally
        {
            inputs.ForEach(Marshal.FreeHGlobal);
        }

        if (!ok || result == 0)
        {
            return cancelled ? null : throw Failed();
        }

        try
        {
            SdImageGenerationResult generated = Marshal.PtrToStructure<SdImageGenerationResult>(result);
            SdImage image = Marshal.PtrToStructure<SdImageResult>(generated.Items).Image;
            File.WriteAllBytes(output, Rgba(image));
            return ((int)image.Width, (int)image.Height);
        }
        finally
        {
            Native.free_sd_image_generation_result(result);
        }
    }

    public void Cancel()
    {
        cancelled = true;
        if (context != 0)
        {
            Native.sd_cancel_generation(context, 0);
        }
    }

    public void Dispose()
    {
        Unload();
        strings.ForEach(Marshal.FreeCoTaskMem);
        strings.Clear();
        GC.KeepAlive(log);
    }

    private void Load(GenerationRequest request)
    {
        (string, string, string, bool, string?, string?) wanted = (request.DiffusionModel, request.TextEncoder, request.Vae, request.Offload, request.ClipL, request.T5xxl);
        if (context != 0 && loaded == wanted)
        {
            return;
        }

        Unload();
        SdCtxParams parameters = default;
        Native.sd_ctx_params_init(ref parameters);
        parameters.DiffusionModelPath = Utf8(request.DiffusionModel);
        // PB95: one LLM encoder (Z-Image, Qwen), or FLUX.1's CLIP-L and T5-XXL, each at its own path.
        if (request.TextEncoder.Length > 0)
        {
            parameters.LlmPath = Utf8(request.TextEncoder);
        }

        if (request.ClipL is { } clipL)
        {
            parameters.ClipLPath = Utf8(clipL);
        }

        if (request.T5xxl is { } t5xxl)
        {
            parameters.T5xxlPath = Utf8(t5xxl);
        }

        parameters.VaePath = Utf8(request.Vae);
        if (request.Offload)
        {
            parameters.ParamsBackend = Utf8("cpu");
        }

        context = Native.new_sd_ctx(ref parameters);
        if (context == 0)
        {
            lock (errors)
            {
                throw new GenerationFailedException(errors.Count > 0 ? string.Join(" ", errors.TakeLast(3)) : "The engine could not load the model.");
            }
        }

        loaded = wanted;
    }

    // PB94: the init image, its mask and the reference images, in memory the call reads and the
    // caller frees once it returns.
    private static void Inputs(GenerationRequest request, ref SdImgGenParams generate, List<nint> owned)
    {
        if (request.InitImage is { } init)
        {
            generate.InitImage = Image(GenerationInputs.Rgb(init, request.Width, request.Height), 3, owned);
            generate.Strength = Math.Clamp(request.Strength, 0, 1);
            if (request.Mask is { } mask)
            {
                generate.MaskImage = Image(GenerationInputs.Gray(mask, request.Width, request.Height), 1, owned);
            }
        }

        if (request.References is { Count: > 0 } references)
        {
            int size = Marshal.SizeOf<SdImage>();
            nint array = Marshal.AllocHGlobal(size * references.Count);
            owned.Add(array);
            for (int i = 0; i < references.Count; i++)
            {
                Marshal.StructureToPtr(Image(GenerationInputs.Rgb(references[i]), 3, owned), array + (i * size), fDeleteOld: false);
            }

            generate.RefImages = array;
            generate.RefImagesCount = references.Count;
        }
    }

    private static SdImage Image((byte[] Pixels, int Width, int Height) read, int channels, List<nint> owned)
    {
        nint data = Marshal.AllocHGlobal(read.Pixels.Length);
        owned.Add(data);
        Marshal.Copy(read.Pixels, 0, data, read.Pixels.Length);
        return new SdImage { Width = (uint)read.Width, Height = (uint)read.Height, Channel = (uint)channels, Data = data };
    }

    private GenerationFailedException Failed()
    {
        string said;
        lock (errors)
        {
            said = errors.Count > 0 ? string.Join(" ", errors.TakeLast(3)) : "The engine returned no image.";
        }

        if (GenerationMemoryFailures.Classify(said) != GenerationMemory.None)
        {
            Unload(); // PB81: a retry that fits starts from a context nothing is half-allocated in.
        }

        return new GenerationFailedException(said);
    }

    private void Unload()
    {
        if (context != 0)
        {
            Native.free_sd_ctx(context);
            context = 0;
        }

        loaded = null;
    }

    private nint Utf8(string value)
    {
        nint pointer = Marshal.StringToCoTaskMemUTF8(value);
        strings.Add(pointer);
        return pointer;
    }

    private static unsafe byte[] Rgba(SdImage image)
    {
        int pixels = checked((int)(image.Width * image.Height));
        byte[] rgba = new byte[pixels * 4];
        byte* source = (byte*)image.Data;
        for (int i = 0; i < pixels; i++)
        {
            byte* pixel = source + (i * image.Channel);
            rgba[(i * 4) + 0] = pixel[0];
            rgba[(i * 4) + 1] = pixel[1];
            rgba[(i * 4) + 2] = pixel[2];
            rgba[(i * 4) + 3] = image.Channel == 4 ? pixel[3] : byte.MaxValue;
        }

        return rgba;
    }
}

/// <summary>
/// A stand-in with the engine's shape and none of its weight, so the process seam is tested on
/// any desk: it loads, samples and decodes in steps, honours a cancel after the current step, and
/// writes a gradient. A prompt of "crash" ends the process mid-run and "hang" ignores a cancel,
/// which is how the tests reach a native crash and a cancel that does not land. PB81's memory
/// failures, in ggml's own words: "oom-gpu" runs out of video memory until the model is in RAM,
/// "oom-vae" runs out decoding until it is tiled, and "oom-ram" runs out of RAM whatever is tried.
/// PB112: "oom-workspace" fails its workspace check until the model is in RAM, and "oom-vram" runs
/// out of video memory whatever is tried, both in stable-diffusion.cpp's words.
/// </summary>
internal sealed class FakeEngine : IEngine
{
    private volatile bool cancelled;

    public (int Width, int Height)? Generate(GenerationRequest request, string output, Action<GenerationProgress> progress, Action<byte[], int, int> preview)
    {
        cancelled = false;
        progress(new GenerationProgress(GenerationStage.Loading, 1, 1));
        switch (request.Prompt)
        {
            case "oom-gpu" when !request.Offload:
            case "oom-vae" when !request.Offload:
                throw new GenerationFailedException("ggml_backend_cuda_buffer_type_alloc_buffer: allocating 11520.00 MiB on device 0: cudaMalloc failed: out of memory");
            case "oom-vae" when !request.VaeTiling:
                throw new GenerationFailedException("ggml_gallocr_reserve_n: failed to allocate CUDA0 buffer of size 6442450944");
            case "oom-ram":
                throw new GenerationFailedException("ggml_backend_cpu_buffer_type_alloc_buffer: failed to allocate buffer of size 12079595520");

            // PB112: what the engine said while another program held 7 of 8 GB: a text encoder that
            // fails until the model is in RAM, and a VAE that fails whatever is tried.
            case "oom-workspace" when !request.Offload:
                throw new GenerationFailedException("qwen3 compute buffer: failed during workspace capacity check");
            case "oom-vram":
                throw new GenerationFailedException("vae encode compute failed");
        }

        for (int step = 1; step <= request.Steps; step++)
        {
            Thread.Sleep(20);
            if (request.Prompt == "crash" && step == 2)
            {
                Environment.Exit(77);
            }

            if (request.Prompt == "hang" && step == 2)
            {
                Thread.Sleep(Timeout.Infinite);
            }

            progress(new GenerationProgress(GenerationStage.Sampling, step, request.Steps));
            preview([(byte)step, (byte)step, (byte)step, byte.MaxValue], 1, 1);
            if (cancelled && request.Prompt != "hang")
            {
                return null;
            }
        }

        progress(new GenerationProgress(GenerationStage.Decoding, 1, 1));
        byte[] rgba = new byte[request.Width * request.Height * 4];
        for (int y = 0; y < request.Height; y++)
        {
            for (int x = 0; x < request.Width; x++)
            {
                int at = ((y * request.Width) + x) * 4;
                rgba[at] = (byte)(x * 255 / Math.Max(1, request.Width - 1));
                rgba[at + 1] = (byte)(y * 255 / Math.Max(1, request.Height - 1));
                rgba[at + 2] = (byte)(request.Seed % 256);
                rgba[at + 3] = byte.MaxValue;
            }
        }

        // PB94: an init image is kept where the mask is black, and elsewhere blended toward the
        // gradient by the strength, so strength 0 or an all-black mask gives the init image back.
        if (request.InitImage is { } init)
        {
            (byte[] start, _, _) = GenerationInputs.Rgb(init, request.Width, request.Height);
            byte[]? mask = request.Mask is { } m ? GenerationInputs.Gray(m, request.Width, request.Height).Pixels : null;
            for (int p = 0; p < request.Width * request.Height; p++)
            {
                float redraw = Math.Clamp(request.Strength, 0, 1) * (mask is null ? 1 : mask[p] / 255f);
                for (int c = 0; c < 3; c++)
                {
                    rgba[(p * 4) + c] = (byte)MathF.Round((start[(p * 3) + c] * (1 - redraw)) + (rgba[(p * 4) + c] * redraw));
                }
            }
        }

        File.WriteAllBytes(output, rgba);
        return (request.Width, request.Height);
    }

    public void Cancel() => cancelled = true;

    public void Dispose()
    {
    }
}
