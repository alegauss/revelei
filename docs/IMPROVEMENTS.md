# Improvements

## Block A — Project foundation

## Block B — Model management

## Block C — Inference and Real-ESRGAN end-to-end flow

## Block D — Editor: comparison, history and quality modes

## Block E — Face restoration and background removal

## Block F — Delivery: README, benchmarks and installers

### §PB86 PB86 — Publishing the next release as Revelei

From the portfolio review of 30/10/2026 (visibility, `produtos/revelei.md`), where the
author confirmed that the next release ships as Revelei. The main branch was renamed
after v0.3.0, and `build/installer.iss` already writes `Revelei-Setup-<version>.exe`,
but every published release is still PhotoBoost: the asset is
`PhotoBoost-Setup-0.3.0.exe`, and the v0.3.0 notes point at the README of
`Japode/photo-boost`. The README tells a visitor to download a file that does not exist.
Anyone arriving from the site or a post meets two names for one product.

The next release (with the 21 commits since v0.3.0) is published as Revelei: the
installer asset is `Revelei-Setup-<version>.exe` with its `SHA256SUMS`, the notes say
what Revelei is and link to `alegauss/revelei` and its site, and nothing in them names
`Japode/photo-boost`. The upgrade over an installed PhotoBoost keeps working (the AppId
is unchanged and the old shortcuts are removed, as `installer.iss` already does), and
that is checked once on a machine with v0.3.0 installed. The v0.3.0 notes get one line
saying the product is now Revelei, with the link.

Done when the latest release's installer is `Revelei-Setup-<version>.exe`, the README's
download instruction matches it, and an upgrade from PhotoBoost 0.3.0 lands in Revelei.

### §PB87 PB87 — Describing generation in the README and the site

From the portfolio review of 30/10/2026 (visibility, `produtos/revelei.md`), where the
author decided that generating an image from a prompt is part of what Revelei is
announced as. Block J put generation in the main branch (Z-Image Turbo, FLUX.2 klein,
Qwen-Image), yet the README opens on "It does four things" and the site on photo
restoration; neither says that Revelei can also create an image, which changes what the
product is and which communities it fits (the r/StableDiffusion reader in particular).

The README's first paragraph and the operations table add generation, with its models,
their licences and its hardware needs (video memory, RAM offload, the speed this PC
measures); the site gets a section with a real generated image and the prompt that made
it. The promise must not run ahead of the release: this lands with the release whose
installer can generate on a fresh install (PB83), so the text never describes a feature
the download lacks.

Done when the README and the site describe generation, and a fresh install of the
release they describe can generate an image after downloading one model.

### §PB89 PB89 — Distributing through the Microsoft Store

From the portfolio review of 30/10/2026 (visibility, `estrategia/portfolio.md`). The
installer is not signed, so SmartScreen warns on the first download, and the people who
restore family photos look for apps in the Microsoft Store, not on GitHub. The decision
for all of the author's Windows apps is the Store, which signs the MSIX package itself,
instead of buying a certificate. claude-tray tests the path first (visibility VS58);
that test passed: Claude Code Tray is published (Store ID 9P27BHWNT56D), and the work
splits into PB90 (package), PB91 (listing and API), PB92 (GPU backend) and PB93
(generative AI). Two steps stay with the author in Partner Center: reserving the name,
and the first submission with its age rating questionnaire.

Revelei's own points to check against the Store's rules: models of hundreds of megabytes
up to 15 GB are downloaded after install, to a folder the person chooses (PB74), which
an MSIX app must be allowed to write; the generation engine's GPU backend is meant to
arrive like a model (PB83), and the Store restricts downloading executable code; GFPGAN
and RMBG-1.4 are licensed for non-commercial use only, which the listing must state; and
the per-user, no-admin install stays. If one of these rules out MSIX, the outcome is
written down instead.

Done when Revelei is listed in the Store with its downloads working, or the reason it
cannot be is recorded here and in the product sheet.

### §PB90 PB90 — The MSIX package

After claude-tray's `build/build-msix.ps1` and `build/msix/AppxManifest.xml` (T409,
T416). A `build/msix/AppxManifest.xml` template with `{VERSION}` filled from `<Version>`
in `Directory.Build.props` as X.Y.Z.0; `Identity Name` and `Publisher` come from the
Partner Center reservation, which only the author can make (the submission API cannot
create an app). x64, `MinVersion` 10.0.18362 as the installer has, `runFullTrust`, no
startup task and no execution alias.

`build/build-msix.cmd` reuses `build-installer.cmd`'s publish (self-contained, natives
beside the exe, `licenses`, staged FP16 `models`), copies it into
`artifacts/msix/layout`, draws the package logos (44, 150, StoreLogo, `targetsize` and
`altform-unplated` variants) from the site mark, runs `makepri` and `makeappx pack` into
`artifacts/Revelei.msix`, and with `-Register` installs the layout on this machine.

What only the registered package can show, each checked before this ships: Windows ML
still activates its WinRT types and lists its execution providers inside a package
(today it is reg-free, unpackaged); writes to `%LOCALAPPDATA%\Revelei` land in the
package's redirected folder and a chosen models folder outside it still works (PB74);
the restart after moving models (`MainWindow.Models.cs`, `Restart`) keeps the package
identity; `Revelei.Generation.Host.exe` starts from the package folder. A test holds the
manifest version to `Directory.Build.props`.

### §PB91 PB91 — Store listing and submission by API

After claude-tray's `build/store-submit.ps1`, `store-listing-lib.ps1`, `store-shots.ps1`
and `build/msix/store-listing.md` (T412, T417). Credentials come from `STORE_TENANT_ID`,
`STORE_CLIENT_ID` and `STORE_CLIENT_SECRET` in the user environment, never from the
repository; the Entra app already has the Manager role on the Alegauss account (a read
of `/my/applications` answered on 05/11/2026).

What claude-tray measured and this inherits: the API cannot create the app, so the name
is reserved in Partner Center by hand; the first submission, with the age rating
questionnaire, goes through the Partner Center screen; and the API cannot edit or delete
a pending submission the screen created. From the second release on, `store-submit.ps1
-Package` sends `artifacts/Revelei.msix`, refusing a version not above the published one
before uploading, and `-Screenshots` replaces the captures per language.

`store-listing.md` holds the description, features and captions in English and
Portuguese, the site's two languages, and states that GFPGAN and RMBG-1.4 are licensed
for non-commercial use only. The screenshots come from the winwright cases' desk, not
from the author's own.

### §PB93 PB93 — Generative AI safeguards for the Store

The Create screen (PB80) turns any prompt into an image with a local model, and nothing
stands between the two. The Microsoft Store's policies hold apps that generate content
with AI to measures against harmful output and to a way for the user to report it, and
the age rating questionnaire asks about user-directed generated content. The exact
clauses are to be read from the policy text current when this is worked, not from this
section.

The likely shape, all on the device since nothing leaves it: a prompt check against a
blocklist before generation, the generation model's own safety checker where its card
ships one, and a safety classifier over the produced image that blurs a flagged result
instead of showing it; a "Report this image" action on the Create screen that opens a
prefilled issue or e-mail with the prompt and model, never the image unless the person
attaches it; and the listing and About page saying what the filter does and does not
catch.

What this must not become: a cloud call, or a filter applied to the photo operations
(upscale, faces, background, denoise), which edit the person's own photos and generate
nothing. Done when the checks run in the Create flow, a UI case covers the blocked and
the reported path, and the listing states the measures.

## Block G — Phase 2: denoising

## Block H — Editor: basic edits and toolbar

### §PB68 Invert colours

The owner listed "crop, invert, flip" on 2026-10-23. Flip is PB66, so invert is read
here as inverting the colours: each RGB sample becomes its complement, alpha kept, which
turns a scanned colour or black-and-white negative into a positive. It is an exact
operation on the 16-bit samples, so inverting twice gives back the same bytes, and it is
a version in the history like the other edits. Left as an idea until the owner says
whether "invert" meant this or mirroring, which PB66 already covers; if it meant
mirroring, this line is retired.

## Block I — Model manager: catalog, updates and hardware fit

### §PB84 Publish the first signed catalog

PB70 left the app able to read schema 2 and take a fetched catalog only when it is
signed and not older than the embedded copy (`ModelCatalog` in Revelei.Inference), and
left the scripts able to write one (`build-manifest.py --sequence`) and sign it
(`sign-catalog.py`). Nothing is published, and the app compiles in neither key nor URL.

What the owner does, once:

1. `sign-catalog.py --new-key %USERPROFILE%\.revelei\catalog-key.pem`, kept out of the
   repository and backed up: losing it means the next release must ship a new public key.
2. Compile the printed public key and the stable catalog URL
   (`resolve/main/catalog.json` in alegauss/photo-boost-models) into `ModelCatalog`, with a
   test that the published file verifies against that key.
3. Build with `--sequence 1`, sign, and have `publish-models.py` upload catalog.json and
   catalog.json.sig to that path; record the sequence in published-models.json.
4. Embed that catalog as the floor in place of the schema 1 manifest, so
   `ModelDownloads.Embedded.Sequence` is the replay floor the refresh compares against.

Then the Models panel (PB75) gets Check now with the catalog's date, which runs
`ModelCatalog.RefreshAsync` and rebuilds the cards, never at launch, and an "Update
automatically" switch, off by default, that queues every card offering Update after a
refresh.

## Block J — Generate an image from a prompt

### §PB95 FLUX models: two text encoders and shared files

A generation model is a transformer, one text encoder and a VAE: `GenerationModel` in
src/Revelei.Inference/GenerationModels.cs reads exactly the roles `transformer`,
`text-encoder` and `vae` from an installed record, and the host fills only
`DiffusionModelPath`, `LlmPath` and `VaePath`. That fits Z-Image and the Qwen family,
whose encoder is one LLM. The FLUX.1 family takes two encoders, CLIP-L (`ClipLPath`) and
T5-XXL (`T5xxlPath`), with the `ae` VAE, so none of it can be listed, downloaded or run:
not FLUX.1 schnell or dev for text-to-image, not FLUX.1 Fill for inpainting and
outpainting, not FLUX.1 Kontext for editing with a reference image.

What it takes:

- The catalog entry and the installed record name their encoders by role (`clip-l`,
  `t5xxl`, `llm`), and the host maps each role to its sd.cpp path; an entry with roles this
  build does not know is shown as needing a newer Revelei, not offered.
- Shared files are downloaded once: FLUX models share CLIP-L, T5-XXL and `ae`.
- The hardware fit (PB72) adds the encoders' weights: FLUX.1 Fill in GGUF Q4 with T5-XXL in
  Q4/FP8 runs on an 8 GB card only with offload, and the verdict must say so rather than
  promise a fit.
- Licenses travel with the entry: FLUX.1 dev, Fill and Kontext are released under the
  FLUX.1 [dev] Non-Commercial License, schnell under Apache-2.0. `non_commercial` is set
  where it applies and the card says what that means for the outputs, as the README already
  does for GFPGAN and RMBG-1.4.

### §PB96 Extend: outpaint a picture to another aspect

Widening a picture to another shape has no tool: a game's portrait key art (600x900)
turned into a 16:9 thumbnail. Jogarei TV does it today through Ideogram's paid reframe;
the same job runs locally as an outpaint with a fill model once PB94 (init image and
mask) and PB95 (FLUX.1 Fill) exist.

What the operation does:

- Input: an image and a target size or aspect (16:9, 1:1, 9:16, or WIDTHxHEIGHT), an anchor
  (centre, left, right, top, bottom: where the original sits in the new frame) and an
  optional prompt for the new area (empty: the model continues what is there).
- It scales the original to fit the new frame, pads the canvas, and builds the mask: white
  over the new area, black over the original, with a band of some tens of pixels inside the
  original's edge left paintable and feathered, so the seam is redrawn and not visible.
- It runs the fill model at a size the model takes (multiples of 16, near one megapixel),
  then pastes the original's pixels back over the black part of the mask at full
  resolution, so the source art is never altered, only extended.
- It reports where it ran and the seed, so a result can be made again.

In the app it is an operation on an open image (Extend); from outside, the command-line
client's `reframe`. A test holds the invariant: the original's pixels outside the band
come back unchanged.

### §PB99 The CUDA engine as a download

PB83 ships the Vulkan build of stable-diffusion.cpp in the installer
(`build/stage-engine.ps1`, pinned to `master-1024-77b72a2`). On NVIDIA the PB77 spike
measured CUDA 12 times faster at 1024 px (spike/diffusion/README.md), but the CUDA build
plus its runtime is 914 MB zipped, too large for every installer.

So CUDA arrives like a model. The catalog (PB70, `scripts/build-manifest.py`) gains a
kind `engine` whose one quantisation lists two archive files from the same pinned
release, `sd-master-77b72a2-bin-win-cuda12-x64.zip` and
`cudart-sd-bin-win-cu12-x64.zip`, each with the size and SHA-256 GitHub publishes. The
download queue (PB73) fetches and verifies them as it does weights, then unpacks the
DLLs into `<models>\engine-cuda12`; nothing is unpacked from an archive that failed its
check.

The Models panel shows the engine card only when `GpuAdapters` finds an adapter with PCI
vendor 0x10DE, with the spike's gain in its text. `AppOptions.EngineArguments` then
prefers an installed `engine-cuda12` over the bundled Vulkan folder; when the host exits
while loading it (a driver too old for CUDA 12, say), `GenerationClient`'s caller starts
again on the bundled one and says so once in Create's status.

A Store build never sees the entry: `ModelManifest.ForBuild` drops every `engine` kind
inside the package (PB92), and the kind already parses. The fetched catalog must be
signed with the owner's key (`scripts/sign-catalog.py`) to reach installs already out;
the embedded one (`models-manifest.json`) covers new ones.

## Block K — Reframe that matches Ideogram

### §PB104 The embedded catalog in Revelei

Jogarei TV tried revelei-cli on 2026-11-27 as a local replacement for the Ideogram art
in its YouTube thumbnails, and could not get a model through Revelei at all. The
embedded `src/Revelei.Inference/models-manifest.json` lists the six photo models and no
diffusion model; the text-to-image entries from `scripts/generation-sources.json` reach
the app only through the signed catalog, and none is published (PB84). `revelei-cli
models` printed `[]`, and Z-Image Turbo had to be fetched by hand from the pinned
commits, checked against the SHA-256 values and laid out as `.shared/<sha256>` plus an
`installed.json`.

What it takes:

- `scripts/build-manifest.py` writes the diffusion entries, the engine entries (PB99) and any fill
  or edit model this block adds into the embedded manifest as well, so a fresh install
  knows them without the network.
- The signed catalog stays the way to change them after release; the embedded copy is the
  floor, not a second source of truth.
- A test reads the embedded manifest and finds every model `scripts/generation-sources.json` lists;
  another that a packaged build lists no engine (PB92).

`ModelManifest.Parse` already reads schema 2, and both the app (`MainWindow.Downloads`)
and the CLI read `ModelDownloads.Embedded` alone, so this is PB84's step 4 without the
signature and the set-aside half of PB99 for new installs. The embedded sequence becomes
the floor the first signed catalog must reach.

Until this lands, every other task in this block is tested only on a desk where someone
copied the files by hand.

### §PB105 Downloads from revelei-cli

`revelei-cli` refuses a missing model by name and downloads nothing
(docs/COMMAND-LINE.md). A script that wants a file back, such as Jogarei's
`tv-thumbnail.mjs` through polyweave, then needs a person to open the app, find Create's
Models panel and wait for the download before the script can run. The CUDA engine (PB99)
has the same gap: the CLI prefers `<models>\engine-cuda12` but cannot fetch it, so on an
NVIDIA card a scripted run stays on Vulkan, which the PB77 spike measured 12 times
slower at 1024 px.

What it takes:

- `revelei-cli models download <name> [--quantisation q] [--models folder] [--json]`, through
  the same `ModelDownloads.DownloadPartsAsync` the app uses: shared files by SHA-256,
  `.part` resume, retries, the free-space check, and `installed.json` written last.
- `revelei-cli models download engine-cuda12` on a machine with an NVIDIA adapter.
- Progress on stderr, one line per file and per percent, and the final record on stdout with
  `--json`; Ctrl+C keeps the `.part` files.
- `models --available` lists what the catalog offers and the hardware verdict, so a script
    can pick a quantisation before it downloads.
- Tests: a packaged build and a machine with no NVIDIA adapter refuse `engine-cuda12` with
  the reason, and a lock keeps the CLI and the app from writing the same `.part` file.

Measured on 2026-11-27 with the Vulkan engine on an RTX 4060: 64 to 204 s for a 1280x720
image with Z-Image Turbo q4_k.

### §PB106 FLUX.1 Fill for reframe

PB95 taught the loader two text encoders and PB96 built reframe for a fill model, but
`generation-sources.json` still lists only Z-Image Turbo, FLUX.2 klein 4B and
Qwen-Image, all text-to-image. Reframe therefore runs on a model never trained to
inpaint: stable-diffusion.cpp blends the known latent into the noise at each step, so
the model draws margins that are coherent on their own but do not continue across the
edge. On 2026-11-27 both Jogarei key arts (Super Mombo Quest's capsule, Master Lemon's
portrait art) came back with a hard vertical seam on each side. Ideogram's reframe, a
dedicated outpaint model, showed no seam on the same inputs.

What it takes:

- FLUX.1 Fill [dev] in GGUF (Q4_K and Q8_0), with CLIP-L, T5-XXL and `ae`, pinned with size and
  SHA-256, `inputs` set to init and mask, `non_commercial` set and the card saying that outputs
  may be used commercially under the FLUX.1 [dev] license.
- The gated repository: the download asks for a Hugging Face token once, keeps it in the
  Windows credential store, and the refusal names the page where the license is accepted.
- Defaults the model was made for (about 28 steps, guidance near 30), and the hardware
  verdict for an 8 GB card with the encoders offloaded.
- Confirm the pinned engine (`master-1024-77b72a2`) loads Fill; if not, move the pin.
- The time reported: 28 steps of a 12B model on Vulkan take minutes.

This is the Fill half of PB95's set-aside remainder; the token lifts its "gated" reason.

### §PB107 Reframe describes the image when no prompt is given

PB96 lets the prompt be empty, meaning "the model continues what is there". With a
text-to-image model that is not what happens: on 2026-11-27 `revelei-cli reframe` with
no `--prompt` put Master Lemon's painted key art in the middle of a photograph of a
street with parked cars, and Super Mombo Quest's hero over a car park, the purple
monster given legs and white trainers. Both are unusable. Ideogram's reframe takes no
prompt either, but writes its own description of the image first (its
`returned_prompt`), and its margins continue the art.

What it takes:

- When `--prompt` is empty, describe the image before generating: style (painted, cartoon,
  3D, photo), palette, setting and what lies at each edge that is being extended, in one
  paragraph ending in "no text, no letters".
- A local captioner needs its own runtime: Qwen-Image's Qwen2.5-VL GGUF has no vision
  projector, and stable-diffusion.cpp writes no text. Prefer an ONNX captioner (Florence-2,
  MIT) as a catalog model on the ONNX Runtime the photo operations already use.
- `--json` returns the prompt used, so a script can keep it, and `--no-caption` keeps the
  current behaviour.
- If no captioner is installed, refuse an empty prompt on a model that is not a fill model,
      naming the model to download, rather than invent a scene. This refusal ships first, alone.

With the hand-written prompt the same two reframes kept the style; the seam is the next
task's.

### §PB108 Reframe seam: band, init and blend

With a hand-written prompt, both of Jogarei's reframes on 2026-11-27 kept the art's
style in the new margins but showed a straight vertical seam on each side of the
original. Three choices in `src/Revelei.Generation/Reframe.cs` feed it:

- `Plan` sets the repaintable band to 4% of the original's shorter side, about 24 px on a
  600 px capsule, too narrow to redraw a transition between two different scenes.
- `Init` fills the new area by clamping to the nearest edge pixel, which paints horizontal
  streaks the model then follows, and which made Super Mombo's sides almost mirror images.
- `Compose` blends the original back with the same narrow feather, so any difference in
  tone or sharpness across the band stays as a line.

What to try, each behind an option so the reframe benchmark that closes this block can
compare them:

- A wider band, 10 to 15% of the shorter side, with a smooth falloff instead of a linear one.
- An init made from a heavily blurred mirror of the edge, or from noise tinted by the edge's
  mean colour, instead of streaks.
- Colour and contrast matching of the new area to the band before compositing.
- A gradient-domain (Poisson) blend across the seam in `Compose`.

The invariant stays: outside the band, the original's pixels come back unchanged.

### §PB109 Reframe harmonisation pass

Reframe makes one pass: outpaint the margins, then paste the original back. The margins
are drawn without the model ever seeing the finished frame as a whole, so lighting,
grain and detail differ from the original even where the shapes line up. On Master
Lemon's reframe (2026-11-27) the new meadow and aurora were sharper and greener than the
painted original beside them, and the seam read as a change of picture, not only a line.

What it takes:

- An optional second pass: the composed frame through img2img at a low strength (0.2 to
  0.35) with the same prompt, so the model redraws the whole picture once with every part in
  view, then the original pasted back outside the band as before.
- The strength as an option, with the default chosen by the reframe benchmark that closes this block.
- The cost reported: on the Vulkan engine a second pass adds about the first pass's time
  again.

This is the cheap fix if a fill model (§PB106) is not available or does not fit the
card; with a fill model it may not be needed, and the benchmark should say so.

### §PB110 Reframe through an edit model with a reference

A fill model (§PB106) is one way to outpaint; an edit model that takes a reference image
is another. FLUX.2 klein 4B is already in `generation-sources.json`, Apache-2.0 and
small (about 5.3 GB with its encoder), and edit models are trained to keep a reference's
style and subjects while changing the frame. FLUX.1 Kontext does the same under the
FLUX.1 [dev] license. Reframe only drives the init-and-mask path, so neither can be
tried for it.

What it takes:

- `reframe --via edit`: the padded canvas as the init, the original as `--reference`, and a
  prompt such as "extend this image to a 16:9 frame, same style, continue the scene to the
  left and right", built from the caption (§PB107) when there is one.
- The original pasted back outside the band afterwards, as `Compose` does now, so an edit
  model that reinterprets the art in the middle still leaves the source pixels intact.
- The `references` input PB94 already defines (`GenerationModels.Refusal`), so the CLI
  refuses `--via edit` on a model that cannot take one before anything loads; no new input.
- FLUX.2 klein's `inputs` written out, since `build-manifest.py` defaults every model to
  init and mask, and checked against what the pinned engine accepts;
  Kontext added to the catalog if the reframe benchmark that closes this block shows it is worth its size.

### §PB111 Upscale the generated result

Ideogram returned Jogarei's channel backgrounds at 2560x1440 and its reframes at
1312x736. Revelei generates near one megapixel: 1280x720 for the backgrounds, and a
reframe keeps the original's resolution along its fixed side, so a 600x738 capsule
becomes about 1312x738 and the new margins are drawn at the model's size and scaled up.
That is enough for a 1280x720 thumbnail but not for the 2560x1440 YouTube recommends for
a sharp result on large screens, and margins scaled up beside crisp original pixels are
part of why the seam shows.

What it takes:

- `--upscale 2|4` on `generate`, `edit` and `reframe`, running Real-ESRGAN, which Revelei
  already ships, on the result before it is written.
- For reframe, upscale the generated frame before compositing, so the original is pasted
  over margins of matching sharpness, or upscale the composed frame when the original is
  smaller than the target.
- `--size` accepting the final size and choosing the model size and the upscale factor itself.
- The JSON answer naming the model size, the upscaler and the final size.
- `--size` already takes up to 4096; the limit is the model's trained size and
  `Reframe.Plan`'s fixed megapixel. Tests: the upscaler runs after the generation host exits,
  so its video memory is free, and the benchmark checks Real-ESRGAN x4plus, trained on photos,
  on painted art.

### §PB112 Generation when video memory is short

On 2026-11-27 the RTX 4060 (8 GB) had 6.6 to 7.5 GB taken by another program's Python
processes (VoiceStudio, a local TTS app). The first Z-Image Turbo run finished in 637 s
instead of about 64 s, and the next four failed within seconds with exit code 3: two
with "qwen3 ... failed during workspace capacity check" while encoding the prompt, one
with "vae encode compute failed" on reframe's init image. Nothing said that video memory
was the cause, how much was needed or how much was free, and nothing fell back. Closing
the other program fixed every run.

What it takes:

- Before loading, read the adapter's free video memory (DXGI) and compare it with the
  model's verdict (PB72): if it does not fit, say how much is needed and how much is free,
  and name the processes holding it where Windows allows.
- `FittingGeneration` already retries on memory (PB81), but `GenerationMemoryFailures` does not
  know "workspace capacity check" or "compute failed", and `Reframe.ExtendAsync` calls the
  client directly, so reframe gets no retry, no progress and a `ModelInRam` that echoes the
  request. Teach the classifier those words and send reframe through `FittingGeneration`;
  then add the CPU-only step, and report which one ran.
- `--json` carrying `model_in_ram`, `vae_tiling` and the device actually used, which the
  answer already has fields for.
- Exit code 3 kept for a failure after every retry, with the memory figures in the message.

### §PB113 Reframe benchmark against Ideogram

Whether Revelei can replace Ideogram for Jogarei's thumbnails is a comparison over
several choices at once: the model (Z-Image Turbo, FLUX.2 klein through edit, FLUX.1
Fill, maybe Kontext), the prompt (none, the automatic caption, a written one), the seam
handling and the harmonisation pass, and the upscale. On 2026-11-27 it was done by hand:
five jobs, a Python runner, an HTML page with Ideogram's results beside Revelei's, and
an eye to judge them.

What it takes:

- `tools/Revelei.Bench reframe`: a fixed set of inputs (portrait capsules and 3:1 heroes
  with a painted, a cartoon and a 3D style, the Jogarei cases among them, licensed for
  testing) run over a matrix of the options above with fixed seeds.
- A seam score per result: the gradient discontinuity along the band compared with the
  same measure inside the original, plus time, peak video memory and device.
- An HTML report with every result side by side and the inputs, the prompt and the command
  line for each, so a person can confirm what the score says.
- The defaults for `reframe` chosen from it, and the table in the README, as the FP16
  versus FP32 table was.

The seam score is the bench's own measure; nothing here calls or stores Ideogram. The
side-by-side with Ideogram's outputs stays in Jogarei, which owns those files.
