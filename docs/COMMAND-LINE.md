# Command line

Revelei starts like any Windows app with no arguments. These flags exist so an automated UI
case can reach a state without a file dialog or drag and drop, and they work for anyone.

```
Revelei.exe [--open <image>] [--models <folder>] [--provider auto|winml|dml|cpu]
               [--export <file>] [--quality standard|high] [--manifest <file>]
               [--engine <folder>|fake] [--generated <folder>]
```

Each flag takes its value after a space or an equals sign (`--provider cpu` or `--provider=cpu`)
and may be given once. An unknown flag, a missing value or a value outside the list is refused:
Revelei says which one in a message box and exits with code 2.

| Flag | What it does |
| --- | --- |
| `--open <image>` | Opens this image at start instead of the empty screen. |
| `--models <folder>` | Reads and downloads models in this folder alone, instead of the `models` folder the installer put beside the app followed by `%LOCALAPPDATA%\Revelei\models`. |
| `--provider auto\|winml\|dml\|cpu` | `auto` (the default) runs on DirectML on the GPU with the most video memory and falls back to the CPU, and where TensorRT-RTX runs on that GPU the upscalers use it once their engines are built in the background; `winml` first tries a provider Windows ML installed for this PC (TensorRT-RTX on NVIDIA, OpenVINO on Intel), then does what `auto` does, and fetches a provider not installed yet in the background for the next start; `dml` asks for DirectML; `cpu` never tries a GPU. The status bar shows what was chosen. |
| `--export <file>` | When the run finishes, writes the result here (PNG, JPG or WebP by extension) and stays open. |
| `--manifest <file>` | Downloads models from this manifest file instead of the one the app carries. Besides https, it may name plain http on this machine's loopback, which is how the UI cases serve a stand-in model from a local server. |
| `--engine <folder>\|fake` | Generates images with the stable-diffusion.cpp build in this folder instead of the one installed beside the app. `fake` starts a stand-in that samples in steps and draws a gradient, which is how the UI cases reach the Create screen on a desk with no GPU and no model. |
| `--generated <folder>` | Saves every image Create makes to this folder for this run, instead of the one chosen with Change… (Pictures\Revelei Generated until one is chosen). The folder is created when the first image is saved. |
| `--quality standard\|high` | Starts with Quality on Standard, the FP16 models the installer carries, or on High quality, the FP32 ones the Models panel downloads. `compact`, its earlier name, still means standard. |

Every flag takes effect. `--quality high` keeps High quality chosen even before the FP32 models are
downloaded, and each operation then names the model it is missing.

## revelei-cli

`revelei-cli.exe` generates an image without opening a window, for a script that wants the file
back. It uses the models the app downloaded and the generation engine beside it.

```
revelei-cli generate --prompt <text> --out <file.png> [--model <name>] [--seed <n>] [--steps <n>]
                     [--guidance <g>] [--size <W>x<H>] [--negative <text>] [--models <folder>]
                     [--engine <folder>|fake] [--json]
revelei-cli edit --image <file> --prompt <text> --out <file.png> [--mask <file>] [--reference <file>]...
                 [--strength <0..1>] [and generate's options]
revelei-cli reframe --image <file> --aspect <W>:<H> --out <file.png> [--anchor centre|left|right|top|bottom]
                    [--prompt <text>] [and generate's options]
revelei-cli models [--models <folder>] [--json]
```

The installer puts it beside `Revelei.exe`.

`edit` starts from `--image`, at its own size unless `--size` says otherwise: `--strength` is how
much of it is redrawn (0 keeps it, 1 redraws all, 0.75 by default), a `--mask` limits the redraw
to its white area, and `--reference` (once per image) gives a model with edit conditioning images
to work from; a model that cannot take one is refused before anything loads. `reframe` widens
`--image` to `--aspect` around it, at the image's own resolution, keeping every pixel of the
original but a feathered seam; it is best with a fill model.

`generate` writes the image to `--out` (PNG, JPG or WebP by extension, with the prompt and seed in
a PNG or JPEG) and prints its path, or with `--json` a line such as
`{"file":"C:\\out\\fox.png","seed":42,"model":"z-image-turbo","width":1024,"height":1024,"seconds":14.2,"model_in_ram":false,"vae_tiling":false}`.
Without `--model` it uses the first installed generation model; without `--seed`, a new one, which
the answer gives. The size is in multiples of 16, 1024x1024 by default. Progress goes to stderr, one
line per step. `models` lists the installed generation models and how each runs on this PC.

A missing model is refused with its name; nothing is downloaded. Ctrl+C stops the run after the
engine's current step.

| Exit code | Meaning |
| --- | --- |
| 0 | The file was written, or the list printed. |
| 2 | Refused before anything ran: an option that does not read, a missing model, a prompt the safety check refuses, or no engine. |
| 3 | The engine ran and failed, including running out of memory after every retry. |
| 4 | Cancelled with Ctrl+C. |
