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
  line for each, so a person can confirm what the score says; its first run also confirms that the pinned engine takes FLUX.2 klein's reference image (PB110 listed it untried), and judges --upscale's Real-ESRGAN, trained on photos, on painted art (PB111).
- The defaults for `reframe` chosen from it, and the table in the README, as the FP16
  versus FP32 table was.

The seam score is the bench's own measure; nothing here calls or stores Ideogram. The
side-by-side with Ideogram's outputs stays in Jogarei, which owns those files.

### §PB114 A default model that stays put

Without `--model`, `generate`, `edit` and `reframe` use the first installed generation
model (`installed[0]` in `Cli.cs`), and "first" is the ordinal order of the folders in
the models folder (`GenerationModels.Installed`). The app's Create screen picks the same
way (`FillCreate` selects `models.FirstOrDefault()`) and forgets the choice between
sessions. Installing a model therefore changes what every script that left `--model` out
runs, and what Create opens on, with nothing said.

Jogarei hit it on 2026-11-27: a batch of Z-Image Turbo jobs was running while
`revelei-cli models download flux-2-klein-4b` finished, and from the second job on every
result came from FLUX.2 klein. Only the JSON answer's `model` field showed it.

What it takes, at one seam in `GenerationModels` that the CLI and the app both call:

- A default the person sets once wins: `revelei-cli models default <name>`, stored in the
  setting Create writes when a model is picked there.
- With none set, the default is `GenerationModels.Recommend`'s pick among the installed
  models that can do the operation (a reference-taking model for `reframe --via edit`),
  never folder order.
- When the default is used, stderr names it on the first line ("using z-image-turbo, the
  default; pass --model to choose").
- `--model` behaves exactly as today.
- Tests: installing a second model leaves the default unchanged; the CLI and Create pick
  the same default from the same folder.

### §PB115 Reframe defaults to the edit path

On 2026-11-27 Jogarei ran two key arts through every reframe path, Vulkan, RTX 4060,
fixed seeds:

- Fill path, Z-Image or FLUX.2 klein, with or without harmonising (PB108, PB109): a
  blurred band still marks the original's edge, and Z-Image's second pass smeared one
  tree. 22 to 274 s.
- Edit path (PB110), FLUX.2 klein, written prompt: no seam, but the margins repeat what the
  prompt names on both sides. About 95 s.
- Edit path, FLUX.2 klein, **no prompt**: the owner's pick. The model continues what is in
  the reference. No seam, no captioner (PB107).

What it takes:

- The CLI chooses the path, not the record: `ReframeOptions.Default` keeps `Via = Fill`,
  because the bench builds its `default` and `edit` presets from it (`ReframeBench.Presets`)
  and moving it would make the two the same run.
- Without `--via`, `reframe` takes the edit path when the model it uses takes reference
  images, and the fill path otherwise, saying which on stderr. A `--model` that takes no
  reference falls back to fill with that note instead of the refusal `--via edit` gives.
- `--via fill` and `--via edit` behave as today. The JSON answer gains `via`.
- The docs recommend the empty prompt, and warn it can invent elements, so check each result.
- With no `--model`, the model is PB114's default.
- Tests: no `--via` with a reference-taking model goes edit; with a fill-only model goes
  fill with the note; the bench presets are unchanged.

### §PB116 The engine beside a source build

`revelei-cli` and the app look beside themselves for what the installer puts there: the
generation engine in `engine` (`Options.BundledEngine`) and the bundled photo models in
`models` (`Options.BundledModels`), Real-ESRGAN among them. Only `build/publish.cmd`
fills those, through `stage-engine.ps1` and `stage-models.ps1`. A `dotnet build` leaves
`src/Revelei.Cli/bin/<config>/.../win-x64/` with neither, so every generation is refused
with "No generation engine: there is no stable-diffusion.dll in ...", and a large size
loses its Real-ESRGAN pass (PB117 is how that was met).

A script that uses Revelei today, such as Jogarei's `tv-thumbnail.mjs`, points at a
source build, unpacks `.cache/engine/sd-master-77b72a2-bin-win-vulkan-x64.zip` by hand
and passes `--engine <folder>` on every call. Jogarei did exactly that on 2026-11-27.

What it takes:

- The CLI and app projects stage the pinned engine beside their output on build, from
  `.cache/engine`, downloading and verifying the archive the way `stage-engine.ps1` does
  when it is not there yet (once; the cache keeps it).
- They also copy the bundled model set from `.cache/models` when it is present. When it is
  not, the build prints one warning naming `revelei-cli models download <name>`, and does not
  download the models on every build.
- Staging is incremental: an unchanged engine or model is not copied again.
- A test: a fresh Release build of the CLI generates with the real engine found beside it
  and no `--engine`.
- Until a Revelei release ships the CLI, the README says how a script uses a source build.

### §PB117 Upscaler misses that name the way out

Jogarei passed `--models` on 2026-11-27 and `generate --size 2560x1440` said
"realesrgan-x2plus is not installed, so 2560x1440 is generated directly, beyond the size
the model was trained for", then drew three backgrounds straight from FLUX.2 klein, 170
s each: the case PB111 exists to avoid. The upscaler was copied into the models folder
by hand.

The filed cause, that `--models` hides the bundled folder, is not what happened: the CLI
looks for the upscaler in `Options.BundledModels` and then in `--models` (`Cli.cs`, the
`upscalers` library). Jogarei ran a source build, which has no bundled `models` folder
at all (PB116 stages it), and Real-ESRGAN normally ships bundled, so nothing had ever
downloaded it into the downloads folder either.

What is left once PB116 stages it is that the miss reads as a dead end:

- The automatic-upscale warning names the folders it looked in and the command that fetches
  the model: `revelei-cli models download realesrgan-x2plus`.
- The `--upscale` refusal names that command, not only the app's Models panel.
- `models --available` lists the upscalers too; today `Offered` keeps diffusion models and
  engines only, so the command that works is one no listing shows.
- Tests: with no upscaler anywhere, the warning and the refusal both carry the download
  command; `--available` lists `realesrgan-x2plus` and `realesrgan-x4plus`.

### §PB118 revelei-cli on PATH after an install

Block K made `revelei-cli` good enough to replace Ideogram in Jogarei TV's thumbnails,
and Jogarei now calls it on every one. The release itself is already built to carry it:
`build/publish.cmd` publishes `revelei-cli.exe` beside `Revelei.exe` (PB97) with the
engine and models staged, so the next installer has it. Cutting and publishing that
release under the Revelei name is PB86's step, set aside until the owner publishes.

What no build does is make the CLI reachable. `installer.iss` never touches PATH, and
the MSIX manifest declares only `Revelei.exe`, with no execution alias. So even an
installed copy is found through a path someone typed into an environment variable, which
is how Jogarei's scripts find the source build today.

What it takes:

- The installer offers, as an opt-in task, to put the install folder on the user's PATH;
  the uninstaller takes it off, and an upgrade does not add it twice.
- The MSIX declares an `AppExecutionAlias` for `revelei-cli.exe`, so a Store install
  answers `revelei-cli` from any shell. The Store package still refuses
  `models download engine-cuda12`.
- The release notes `build\update-release.cmd` drafts name what changed since 0.3.0 for a
  person and for a script: Create, reframe through an edit model, `models download`,
  `--upscale`, the memory fallback.
- Checked on a fresh machine: after installing, `revelei-cli models download
  flux-2-klein-4b` and a reframe run from a new shell with no other setup.
