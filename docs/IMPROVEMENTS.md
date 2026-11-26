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

### §PB88 PB88 — Naming Modelado as the sibling

From the portfolio review of 30/10/2026 (visibility, `estrategia/portfolio.md`). Revelei
and Modelado form one line, "AI on your PC, nothing leaves it": a better photo, and a
photo turned into a 3D model, both running locally, both with no account and nothing
uploaded. Modelado's README already cites its sibling (under the old PhotoBoost name,
which its own roadmap fixes); Revelei says nothing about Modelado, so a visitor who
liked one never finds the other.

The README gets a short "From the same author" mention near the end, and the site a card
in the place other product sites keep for related tools, naming Modelado with its
one-line promise ("a photo becomes a 3D model you can turn, print and share") and the
link to alegauss.github.io/modelado. The wording is the same shared line on both
products, so the pair reads as a family, and the two pages keep a matching design.

Done when the README and the site link to Modelado with the shared line, and Modelado's
pages link back to Revelei by its current name.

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

### §PB92 PB92 — The GPU backend in a Store build

PB83 ships the Vulkan engine (85 MB) with the app and makes the CUDA backend (914 MB
zipped) a catalog entry of kind `engine`, downloaded like a model. ONNX models are data
and may be downloaded; a DLL is code, and the Store's policy forbids a product from
extending its functionality by including code it fetched after certification. The
installer build keeps PB83's design; the Store build has to differ.

The options, to be measured against the policy text current when this is worked: (1) the
Store build offers no `engine` entries and runs on the bundled Vulkan backend, the
Models panel saying the faster backend comes with the GitHub installer; (2) the CUDA
backend ships as an MSIX optional package of the same publisher, which the Store
installs and updates itself; (3) it goes in the main package, which costs every Store
user close to 1 GB whether or not the GPU can use it. Option 1 is the default unless
option 2 proves workable with an unpackaged native load from the optional package's
folder.

Done when a Store build cannot download an `engine` entry, a test holds that, and the
chosen route is recorded with `--decides`.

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

### §PB76 Measured speed replaces the estimate

Every run already logs its duration (`OperationLog`). For the photo operations
`MeasuredSpeed` reads it: the median of the last few runs per model, variant and
provider, by megapixel. Generation needs its own measure (resolution and steps, peak
memory), logged the same way once its engine reports them.

The Models card then shows "Measured here: 14 s per 1024x1024 image" instead of the
estimate, and the verdict is recomputed from it. A Test speed button runs the model once
on a fixed input (the model's own test image, or a fixed prompt and seed for generation)
so a person can measure before relying on it; the bench tool (`tools/Revelei.Bench`)
uses the same code path.

An idea for now: its shape depends on what the generation engine reports per step, which
the engine spike in block J settles.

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

### §PB85 A quantisation picker on each card

PB75's card shows the quantisation `HardwareFit.Recommend` picked (or the one installed)
and its verdict, and Download fetches that one. A person who wants the larger, slower
one on an 8 GB card, or the smaller one to save disk, cannot choose it.

Add a picker to each card that lists every quantisation the catalog gives the model,
each with its size and its own `HardwareFit.Judge` verdict, the recommended one first
and marked. `ModelCardRow` carries the choice; Download enqueues it
(`DownloadQueue.Enqueue` already takes the quantisation). A model already installed in
one quantisation shows the others as a switch: download the new one, then remove the old
(for a diffusion model the shared files the two have in common stay,
`ModelDownloads.Remove`).

Today's ONNX models list fp32 alone in the catalog, so the picker only appears where the
catalog lists more than one; the winwright case needs a schema 2 fixture catalog with
two quantisations, served by the existing fixture server.

## Block J — Generate an image from a prompt

### §PB81 Running out of memory during generation

`MemoryFailures` already recognises out-of-memory from the ONNX side. The generation
layer gets the same classification for the engine's errors, and an ordered fallback,
each step logged and named in the status bar:

The engine already does the first two on its own (spike/diffusion/README.md): auto-fit
streams what does not fit from RAM, and a VAE decode that runs out retries in tiles; the
layer names them when the log says so.

1. Full GPU fails: retry with the transformer offloaded to RAM.
2. Offload fails at this size: retry with VAE tiling (decoding in tiles), which is where most 8 GB cards run out at 1024 px and above.
3. Still failing: say which memory ran out and offer the next quantisation down, or a smaller size, rather than switching to the CPU silently, since a 20B model on the CPU takes many minutes per image.

System RAM is checked before loading against the catalog's figures (PB72), so a model
that cannot fit is refused with the reason before anything loads, instead of Windows
paging the whole machine to a halt. What worked is remembered per model and size, so the
next run starts from it.

### §PB82 From Create into the editor

Each result has Edit, which opens it in the editor as if it were a photo, with the
history starting from the generated image, so Upscale, Restore faces, Remove background,
the basic edits and Export all apply as they do today.

The prompt, negative prompt, model and quantisation, size, steps, guidance, sampler and
seed are written into the exported file: a PNG `tEXt`/`iTXt` chunk (the convention other
generators use, so their tools can read it), and XMP for JPEG and WebP. Opening a file
that carries them in Create fills the settings back, and the editor shows a small
"Generated with ..." line.

Results are also saved automatically to a Generated folder (in Pictures by default,
changeable), named by date and seed, so closing the app never loses an image; the export
flow stays for choosing format and place.

### §PB83 Shipping the engine

The installer (`build/installer.iss`, `build-installer.cmd`) carries the engine build
that runs everywhere, the Vulkan one, 85 MB unpacked (spike/diffusion/README.md); CUDA,
914 MB zipped and 12 times faster at 1024 px on NVIDIA, is the download below, with its
MIT license collected by `collect-notices.ps1` into the licenses folder and the About
notices.

A faster backend tied to one vendor, such as CUDA for NVIDIA, is too large to put in
every installer. It becomes a catalog entry of kind `engine` (PB70), downloaded through
the same queue (PB73), verified by SHA-256, and offered by the Models panel only when
the detected GPU can use it, with the measured gain from the spike. The generation layer
picks the best installed backend and falls back to the bundled one if the other fails to
load.

`BuildGateTests` and `InstallerTests` check that the bundled engine DLL is present and
its version matches the header the P/Invoke layer was written against, and the README
gains the requirements and the license of each generation model and of the engine.

### §PB94 Image, mask and reference inputs for generation

`GenerationRequest` (src/Revelei.Generation/Generation.cs) carries a prompt, a size,
steps, guidance and a seed, and nothing else reaches stable-diffusion.cpp. The engine
itself takes far more: `SdImgGenParams` in src/Revelei.Generation.Host/Native.cs already
lays out `InitImage`, `MaskImage`, `Strength` and `RefImages`, which are how sd.cpp does
image-to-image, inpainting (an init image plus a mask, white where it may paint) and
reference-image editing (FLUX Kontext, Qwen-Image-Edit). The host leaves them zeroed.

What it takes:

- The request grows optional inputs: an init image, a mask, a strength (0..1, how much of the
  init image is redrawn) and up to a few reference images. Paths in the request, decoded by
  the host with Revelei.Imaging, handed to sd.cpp as `SdImage` (RGB for images, one channel
  for the mask), freed after the call.
- The host message and `GenerationClient` carry them; the progress and cancel paths are
  unchanged.
- A request whose model cannot use an input says so before loading anything (a mask on a
  model with no inpainting, a reference image on one with no edit conditioning), instead of
  sd.cpp ignoring it or failing mid-run.
- Tests: an init image at strength 0 comes back as itself (within the VAE round trip), a
  mask that is all black leaves the init image untouched, on the fake engine and on a real
  model when `.cache/models` has one.

The first caller is Jogarei TV's YouTube thumbnails, which today pay Ideogram's reframe
to widen a game's portrait key art to 16:9 (D:\Git\japode\jogarei,
site/scripts/tv-thumbnail.mjs).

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

### §PB97 A command-line client for generation

Every way into generation goes through the window: `--open`, `--export` and `--engine`
in docs/COMMAND-LINE.md exist so a UI case can reach a state, and they open the app. A
script that wants an image back (Jogarei TV's thumbnails, run unattended by
update-tv.cmd at the end of a production run) has nothing to call. VoiceStudio is the
model this project should follow: its installer puts a `voicestudio.exe` CLI under
resources\cli, which jogarei's site/scripts/tv-voice.mjs runs as `voicestudio speak ...
--out file`, starting the app's backend itself when it is closed and returning when the
file is written.

What it takes:

- A console executable beside Revelei.exe (`revelei-cli.exe`) driving `GenerationClient`
  and the host directly, with no window.
- Verbs: `generate` (prompt to image), `reframe` (PB96: image, target size or aspect,
  anchor, optional prompt), `edit` (PB94: image, mask or reference images, prompt,
  strength), and `models` (what is installed, with each one's hardware verdict). Each takes
  `--model`, `--seed`, `--steps`, `--out`, and `--json` for a machine-readable answer: the
  file written, the seed, the time, where it ran.
- Progress on stderr, one line per step; the answer on stdout; exit codes that tell a
  refused request (bad input, missing model, a model that cannot take this input) from a
  failed run and from a cancelled one (Ctrl+C cancels the host cleanly).
- A missing model is a refusal naming it and how to get it, never a silent download.
- Documented in docs/COMMAND-LINE.md beside the app's flags.
