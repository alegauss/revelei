# Set aside

## Block A — Project foundation

## Block B — Model management

## Block C — Inference and Real-ESRGAN end-to-end flow

## Block D — Editor: comparison, history and quality modes

## Block E — Face restoration and background removal

## Block F — Delivery: README, benchmarks and installers

- ⏸ **PB86** (deps: —) **Every published release is still PhotoBoost, and the README sends people to a Revelei installer that does not exist** — set aside (The owner publishes; needs PhotoBoost 0.3.0): The next release ships under the new name, so the page, the release and the README finally say the same thing. → §PB86
- ⏸ **PB90** (deps: —) **No MSIX package exists, so there is nothing to upload to the Store and nothing to install locally to test that path** — set aside (Needs a person on a desk with a model): The VM gate, then Create's host process and the restart after moving models, seen in the registered package. → §PB90
- ⏸ **PB91** (deps: PB90 ✅) **A Store release means typing the listing, uploading screenshots and the package by hand in Partner Center** — set aside (Waits for the first submission by hand): store-submit.ps1 sending the package and screenshots through the submission API, after the first submission by hand. → §PB91
- ⏸ **PB93** (deps: —) **Create makes whatever image a prompt asks for, with no filter and no way to report a result, which Store review checks** — set aside (Needs a classifier the owner publishes): An on-device classifier that blurs a flagged image, and the listing and About stating what the checks catch. → §PB93
- ⏸ **PB89** (deps: PB90 ✅, PB91 ✅, PB92 ✅, PB93 ✅) **Every first download meets a SmartScreen warning, and the Store, where photo apps are looked for, has no Revelei** — set aside (Owner submits first): claude-tray is in the Store through the same account; the package, listing and policy gaps are PB90 to PB93. → §PB89

## Block G — Phase 2: denoising

## Block H — Editor: basic edits and toolbar

- ⏸ **PB68** (deps: PB63 ✅) **A photo's colours cannot be inverted, so a scanned negative stays a negative** — set aside (Waits on the owner: colours, or mirroring (PB66).): Asked for as "invert" and read as inverting the colours, since mirroring is PB66; an idea until the owner confirms which was meant. → §PB68

## Block I — Model manager: catalog, updates and hardware fit

- ⏸ **PB84** (deps: —) **No signed catalog is published and the app trusts no key, so a refresh always keeps the embedded copy** — set aside (Needs the owner's key and upload.): The signing key is the owner's to create and keep, and publishing to Hugging Face is theirs; the code on both sides is in place. → §PB84

## Block J — Generate an image from a prompt

- ⏸ **PB95** (deps: PB79 ✅) **A model has exactly one text encoder, so FLUX (CLIP-L plus T5-XXL), Fill and Kontext included, cannot be listed or run** — set aside (Fill and Kontext are gated): FLUX.1 schnell, Fill and Kontext listed in generation-sources.json, pinned, with their licenses and offload verdicts. → §PB95
- ⏸ **PB96** (deps: PB94 ✅, PB95 ✅) **No operation widens a picture to another shape, so a portrait key art cannot become a 16:9 thumbnail locally** — set aside (Waits for FLUX.1 Fill (PB95)): Extend as an operation on an open image, run with a fill model once FLUX.1 Fill is in the catalog. → §PB96
- ⏸ **PB99** (deps: PB83 ✅) **On an NVIDIA card generation runs on the bundled Vulkan engine, 12 times slower at 1024 px than CUDA** — set aside (Needs the owner's signed catalog and an NVIDIA check): The engine-cuda12 entry in the catalog and its card, offered only when an NVIDIA GPU is found. → §PB99

## Block K — Reframe that matches Ideogram

- ⏸ **PB106** (deps: PB104 ✅) (from: jogarei) **No fill model is in the catalog, so reframe runs on text-to-image and leaves a hard seam on each side** — set aside (Needs owner's HF license, a desk): FLUX.1 Fill pinned in generation-sources.json, the engine checked to load it, and the app asking for the token. → §PB106
- ⏸ **PB107** (deps: —) (from: jogarei) **Reframe with no prompt fills the margins with an unrelated photo, a street or a car park around the art** — set aside (Owner publishes a captioner): A local captioner (Florence-2, ONNX) writes the description when --prompt is empty, and --json returns it. → §PB107
- ⏸ **PB113** (deps: PB106 ✅, PB107 ✅, PB108 ✅, PB109 ✅, PB110 ✅, PB111 ✅) (from: jogarei) **Whether a reframe beats Ideogram is judged by eye over hand-run jobs, so no default is backed by a measurement** — set aside (Needs the RTX desk, inputs): A run on the RTX desk with licensed inputs sets the defaults. → §PB113
- ⏸ **PB118** (deps: —) (from: jogarei) **An installed revelei-cli is not on PATH, so a script finds it through a path set by hand** — set aside (Needs PB86's release, a fresh PC): No fresh machine has yet installed the release and run models download and a reframe from a new shell with no other setup. → §PB118
