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
                    [--prompt <text>] [--no-caption] [--seam-band <0.01..0.5>] [--seam-init mirror|noise|clamp]
                    [--seam-match on|off] [--seam-blend membrane|feather] [--harmonise <0.05..0.6>]
                    [--via fill|edit] [and generate's options]
revelei-cli models [--available] [--models <folder>] [--manifest <file>] [--json]
revelei-cli models download <name> [--quantisation <q>] [--models <folder>] [--manifest <file>] [--json]
revelei-cli models default [<name>] [--models <folder>] [--json]
revelei-cli models token [--clear]
```

The installer puts it beside `Revelei.exe`, and offers (unchecked) to add that folder to your
PATH so `revelei-cli` runs from any terminal; the uninstaller takes it off again. The Microsoft
Store package answers `revelei-cli` from any shell through an execution alias.

`edit` starts from `--image`, at its own size unless `--size` says otherwise: `--strength` is how
much of it is redrawn (0 keeps it, 1 redraws all, 0.75 by default), a `--mask` limits the redraw
to its white area, and `--reference` (once per image) gives a model with edit conditioning images
to work from; a model that cannot take one is refused before anything loads. `reframe` widens
`--image` to `--aspect` around it, at the image's own resolution, keeping every pixel of the
original but a feathered seam. On the fill path, a text-to-image model given no prompt
invents a scene around the image, such as a street of parked cars around a painted portrait, so
`reframe` without `--prompt` is refused on one: describe the image in `--prompt` (its style,
palette, setting and what lies at each edge being extended), or pass `--no-caption` to reframe
without a description anyway.

Four options shape the seam where the original meets the new margins; the defaults hide it best,
and the others are there to compare. `--seam-band` is how much of the original's edge the model may
redraw, as a share of its shorter side (0.12 by default). `--seam-init` is what the new area starts
from: `mirror`, a blurred reflection of the picture (the default), `noise` around its border's
colour, or `clamp`, its edge pixels repeated, which leaves streaks. `--seam-match on` (the default)
matches the margins' colour and contrast to the original's edge. `--seam-blend membrane` (the
default) carries any difference in tone at the seam out into the margins and fades it there;
`feather` only cross-fades the band. `--harmonise <strength>` adds a second, light pass over the
whole widened picture (0.2 to 0.35 is a good start), so the margins take the original's light,
grain and sharpness; it takes about as long again as the first pass, and `--json` reports
`"passes":2`. Outside the band, every pixel of the original comes back unchanged whatever these
say.

Without `--via`, `reframe` goes through the edit path when the model takes reference images (FLUX.2
klein does) and outpaints otherwise, saying which on stderr; `--json` reports `"via":"edit"` or
`"via":"fill"`. On the edit path the model gets the original as a reference image, to keep its style
and subjects, and **no `--prompt` is the recommended use**: it is asked to extend the image to the
new frame in the same style and continues what is there, with no seam. A written prompt tends to
repeat what it names on both sides. The model can still invent elements the art does not have, such
as figures or objects that are not in it, so check each result. `--via fill` outpaints with any
model, and is where the seam options above apply; `--via edit` refuses a model that cannot take a
reference image before anything loads.

`generate` writes the image to `--out` (PNG, JPG or WebP by extension, with the prompt and seed in
a PNG or JPEG) and prints its path, or with `--json` a line such as
`{"file":"C:\\out\\fox.png","seed":42,"model":"z-image-turbo","width":1024,"height":1024,"seconds":14.2,"model_in_ram":false,"vae_tiling":false}`.
Without `--model` it uses the default model and says so on the first line of stderr (`using
z-image-turbo, the default; pass --model to choose`); without `--seed`, a new one, which the answer
gives. The size is in multiples of 16, 1024x1024 by default.

The default model is kept in the models folder, so installing another model never changes it.
`models default <name>` sets it, `models default` prints it, and picking a model in the app's
Create screen sets it too. Until one is set, the first use takes the installed model that runs best
on this PC, in the catalog's order, and keeps it. When the default cannot do what was asked (an
`edit` with `--reference`, a `reframe --via edit`), the best installed model that can is used for
that run, and the default stays as it was.

`--upscale 2|4` (on `generate`, `edit` and `reframe`) runs Real-ESRGAN, the upscaler the installer
ships, on the result after the generation engine has exited and freed its video memory; for
`reframe`, the model's margins are also upscaled before the original is put back when the frame is
larger than what the model drew, so they are as sharp as the original beside them. A `--size` past
about 1.5 megapixels without `--upscale`, such as 2560x1440, is generated at half (or a quarter)
of it and upscaled to it, since the models degrade above the size they were trained for. With
`--json` the answer also names `model_width`, `model_height` and the `upscaler`. When the upscaler
is in neither the `models` folder beside the CLI nor the models folder, `--upscale` is refused and a
large `--size` is drawn directly with a warning; both name the folders and the command that fetches
it, such as `revelei-cli models download realesrgan-x2plus`.

Before loading a model, the CLI compares the video memory it needs with what is free on the GPU.
When another program holds the rest, it says how much is needed and how much is free, and starts
the model from RAM. When a run still runs out of memory, `generate`, `edit` and `reframe` alike
retry with the model in RAM, then with the image decoded in tiles, naming each step on stderr;
`--json` reports `model_in_ram`, `vae_tiling` and the `engine` that ran. A run that runs out after
every retry exits with 3 and gives the free video memory beside the reason. Progress goes to stderr, one
line per step. `models` lists the installed generation models and how each runs on this PC.

`generate`, `edit` and `reframe` refuse a missing model with its name and download nothing. Ctrl+C
stops the run after the engine's current step.

### Downloading a model

`models --available` lists what the catalog offers for generation: each model and quantisation
with its download size and how it would run on this PC, the recommended one marked, and the two
Real-ESRGAN upscalers `--upscale` and a large `--size` use, marked installed when the installer
put them beside the CLI. The CUDA
engine, `engine-cuda12`, is listed only on a PC with an NVIDIA GPU.

`models download <name>` fetches one into the models folder, the same way the app's Models panel
does: each file is checked against its size and SHA-256, a file two models share is downloaded
once, and an interrupted download resumes where it stopped. Without `--quantisation` it takes the
one recommended for this PC. Progress goes to stderr, one line per file and per percent; the
answer is the model's folder, or with `--json` a line such as
`{"model":"z-image-turbo","quantisation":"q4_k","folder":"C:\\...\\models\\z-image-turbo","fetched":3,"present":0}`.
Ctrl+C stops it and keeps what arrived, and the next download goes on from there.

Only one download runs into a models folder at a time: while the app downloads into it, the CLI
says so and waits, and the app waits for the CLI the same way.

Some models are gated on Hugging Face: their files download only for an account that accepted the
model's license on its page. Accept it there, create a read token at
huggingface.co/settings/tokens, and give it to Revelei once with `revelei-cli models token`, which
reads the token from stdin so it never appears on a command line, and keeps it in the Windows
credential store for your Windows user. The `HF_TOKEN` environment variable, when set, is used
instead. The token is sent to huggingface.co alone. A gated download without an accepted license
or a token stops at once and names the page to visit; `models token --clear` removes the stored
token.

`models download engine-cuda12` is refused on a PC without an NVIDIA GPU, and in the Microsoft
Store's package, which may not download code. `--manifest` reads another catalog file, as the app's
flag of the same name does.

| Exit code | Meaning |
| --- | --- |
| 0 | The file was written, the list printed, or the model downloaded. |
| 2 | Refused before anything ran: an option that does not read, a missing model, a model or quantisation the catalog does not list, an engine this PC cannot run, a prompt the safety check refuses, or no engine. |
| 3 | The engine ran and failed, including running out of memory after every retry, or a download failed. |
| 4 | Cancelled with Ctrl+C. |
