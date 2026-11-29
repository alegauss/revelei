# Roadmap (active backlog)

## Block A — Project foundation

## Block B — Model management

## Block C — Inference and Real-ESRGAN end-to-end flow

## Block D — Editor: comparison, history and quality modes

## Block E — Face restoration and background removal

## Block F — Delivery: README, benchmarks and installers

- 🛠 **PB87** (deps: PB83 ✅, PB86 ⏸, PB104 ✅) **The README and the site describe four photo operations and never say Revelei can create an image from a prompt** — Generation changes what the product is and who it reaches, and the author decided it is part of what Revelei is announced as. → §PB87

## Block G — Phase 2: denoising

## Block H — Editor: basic edits and toolbar

## Block I — Model manager: catalog, updates and hardware fit

## Block J — Generate an image from a prompt

## Block K — Reframe that matches Ideogram

- 📋 **PB114** (deps: —) (from: jogarei) **Installing a model changes the model every call without --model runs, with nothing said** — The default is the first folder in alphabetical order, so a download mid-batch moved six Jogarei jobs to another model. → §PB114
- 📋 **PB115** (deps: PB110 ✅) (from: jogarei) **Reframe defaults to the fill path, which still leaves a blurred band where the original ends** — FLUX.2 klein through edit with no prompt measured best on both Jogarei key arts, with no seam and no prompt to write. → §PB115
- 📋 **PB116** (deps: —) (from: jogarei) **A source build of revelei-cli has no engine beside it, so every call must pass --engine** — No release ships the CLI yet, so a script uses a source build and unpacks the pinned engine by hand. → §PB116
- 📋 **PB117** (deps: PB111 ✅) (from: jogarei) **With --models set, the upscaler is not found and a 2560x1440 image is drawn straight from the model** — --models replaces the bundled folder too, so the Real-ESRGAN pass PB111 relies on silently drops out. → §PB117
- 📋 **PB118** (deps: PB116, PB86 ⏸) (from: jogarei) **No published release carries revelei-cli, so a script runs a source build found through a hand-set path** — Jogarei TV now draws every thumbnail with the CLI, and the newest installer is PhotoBoost 0.3.0, older than the CLI. → §PB118

## Done when — PB90

- **The registered package generates an image and restarts after a models move** In the
  VM, once it is free: run-tests.cmd green with MsixTests and PackageIdentityTests, then
  the -Register package creates one image (Revelei.Generation.Host.exe starts from the
  package folder) and comes back up with package identity after the models folder is
  moved.

## Done when — PB91

- **A release reaches the Store through store-submit.ps1** With the user's STORE_*
  variables, store-submit.ps1 -Package uploads artifacts/Revelei.msix, refusing a
  version not above the published one, and -Screenshots replaces each language's
  captures from the listing.

## Done when — PB93

- **A flagged generated image is blurred and the measures are stated** An on-device
  safety classifier runs over each generated image and blurs a flagged one instead of
  showing it; the Store listing and About say what the prompt check and the classifier
  catch and miss.

## Done when — PB95

- **FLUX.1 schnell, Fill and Kontext are in the catalog with their licenses**
  generation-sources.json pins each to a commit with size and SHA-256; dev, Fill and
  Kontext carry non_commercial, schnell Apache-2.0, and an 8 GB card's verdict says it
  runs only with offload.

## Done when — PB96

- **Extend widens an open image with a fill model from the editor** The editor offers
  Extend with an aspect and anchor on an open image; it runs Reframe with an installed
  fill model and adds the result to the history, with the seed shown.

## Done when — PB99

- **An NVIDIA PC is offered the CUDA engine in the Models panel** The catalog lists
  engine-cuda12 with the pinned release's two archives; its card shows only with a
  0x10DE adapter, with the spike's gain, and other PCs never see it.

## Done when — PB106

- **FLUX.1 Fill is pinned in generation-sources.json** Q4_K and Q8_0 with CLIP-L, T5-XXL
  and ae, each with size and SHA-256 from Hugging Face's API, inputs init and mask, and
  the license; --embed puts it in the embedded catalog.
- **The pinned engine loads Fill and reframes without a seam** Checked on the RTX 4060
  desk with the token of an account that accepted the license: a Jogarei key art
  reframed to 16:9, its time reported, and the pin moved if master-1024-77b72a2 cannot
  load it.
- **The app asks for the token when a gated download is refused** The card that failed
  offers a field for the token and the license page, saves it with HuggingFaceToken.Save
  and retries; a UI case covers it with a served gate.

## Done when — PB107

- **An empty prompt is described by a local captioner** Florence-2 (MIT) exported to
  ONNX, published by the owner and listed in the catalog, writes style, palette, setting
  and each extended edge ending in "no text, no letters"; checked on both Jogarei key
  arts.
- **reframe --json returns the prompt it used** A script keeps the caption with the
  image; a CLI test reads it from the answer.

## Done when — PB113

- **The bench has run on the RTX 4060 desk over licensed inputs** Portrait capsules and
  3:1 heroes in painted, cartoon and 3D styles, the Jogarei cases among them; the report
  confirms FLUX.2 klein takes a reference and judges Real-ESRGAN on painted art.
- **Each result reports the host's peak video memory** Sampled from the generation
  host's process, not the bench's, so the report says what each model and preset needed.
- **Reframe's defaults and the README table come from the report**
  ReframeOptions.Default and the harmonise strength set from the best-scored rows a
  person confirmed by eye, and the table added to the README as the FP16 against FP32
  one was.

## Non-goals

- **Cloud inference or external APIs** Every model runs locally; the network is used
  only to download model files on first launch.
- **Models committed to the repository** Weights are fetched and generated by scripts
  and stored in userData/models, never in git.
- **Builds for macOS, Linux, web or mobile** Revelei is Windows-only, so it can use
  DirectX, DirectML and the WPF stack shared with the sibling apps.
- **A WinUI 3 user interface** claude-tray, quickshell, pportal and winwright's in-app
  package are all WPF with the Fluent ThemeMode, so WPF reuses their design and tests as
  they are.
