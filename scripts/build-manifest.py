"""Build the manifest the app downloads models from, and stage the files to publish (PB12).

Reads every <models>/<name>/meta.json export-and-quantize.py wrote and writes
<stage>/manifest.json plus, beside it, each file under the flat name a release asset needs:
<name>-<variant>.onnx and <name>-meta.json. Upload the whole stage folder to the location
--base-url names (a GitHub release or a Hugging Face repo); the app pins the manifest version.

    .venv\\Scripts\\python scripts\\build-manifest.py --base-url https://example.org/models/v1 --version 1

PB70: with --sequence it also writes catalog.json, the same models in schema 2 (a version, a kind
and files by role per quantisation), which scripts/sign-catalog.py signs and the app refreshes
from. PB79: it adds the text-to-image models scripts/generation-sources.json pins upstream. The sequence only ever grows: the app refuses a catalog below the one it embeds.

PB104: the app embeds that catalog too (src/Revelei.Inference/models-manifest.json), so a fresh
install lists the generation models without the network and without a signed catalog. --embed
rewrites it from the published ONNX models it already holds plus generation-sources.json:

    .venv\\Scripts\\python scripts\\build-manifest.py --embed

The embedded copy is the floor, not a second source of truth: a signed catalog (PB84) replaces it
once published, and its sequence must reach EMBEDDED_SEQUENCE. It lists no engine: the CUDA
archives are not pinned here yet (PB99), and a Store build drops engines anyway (PB92).

Only the manifest is built here. Publishing is the owner's: the weights' licenses decide what
may be redistributed (RMBG-1.4 is non-commercial under BRIA's terms), see model-sources.json.
Standard library only.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
MODELS = REPO / ".cache" / "models"
STAGE = REPO / ".cache" / "publish"
GENERATION = REPO / "scripts" / "generation-sources.json"
EMBEDDED = REPO / "src" / "Revelei.Inference" / "models-manifest.json"
# PB104: the embedded catalog's sequence, the floor the first signed catalog must reach.
EMBEDDED_SEQUENCE = 1
GIB = 1 << 30
MANIFEST_SCHEMA = 1
# PB95: the text encoders a generation model may take, as the app's GenerationModels reads them.
ENCODER_SETS = (("text-encoder",), ("clip-l", "t5xxl"))
CATALOG_SCHEMA = 2


class ManifestError(Exception):
    """A model folder is not ready to publish."""


def sha256_of(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as f:
        while chunk := f.read(1 << 20):
            digest.update(chunk)
    return digest.hexdigest()


def build(
    models: Path,
    stage: Path,
    base_url: str,
    version: str,
    copy: bool = True,
    only: list[str] | None = None,
    variants_wanted: set[str] | None = None,
    external: dict[tuple[str, str], str] | None = None,
) -> dict:
    """The manifest over every model, or `only` those, with every variant or `variants_wanted`.

    PB12: `external` maps (model, variant) to a URL hosted elsewhere, such as RMBG-1.4's at BRIA's
    own repository: the file is listed at that URL and checked here, but not staged.
    """
    folders = sorted(p.parent for p in models.glob("*/meta.json"))
    if only is not None:
        missing = [name for name in only if not (models / name / "meta.json").is_file()]
        if missing:
            raise ManifestError(f"{', '.join(missing)}: no meta.json under {models}; run scripts/export-and-quantize.py first")
        folders = [models / name for name in only]
    if not folders:
        raise ManifestError(f"no meta.json under {models}; run scripts/export-and-quantize.py first")
    base = base_url.rstrip("/")
    external = external or {}
    stage.mkdir(parents=True, exist_ok=True)
    entries = []
    for folder in folders:
        meta_path = folder / "meta.json"
        meta = json.loads(meta_path.read_text(encoding="utf-8"))
        name = meta["name"]
        variants = {}
        for variant, described in meta["variants"].items():
            if variants_wanted is not None and variant not in variants_wanted:
                continue
            source = folder / described["file"]
            if not source.is_file():
                raise ManifestError(f"{name}: {source} is listed in meta.json but missing")
            if source.stat().st_size != described["bytes"] or sha256_of(source) != described["sha256"]:
                raise ManifestError(f"{name}: {source} differs from meta.json; re-run export-and-quantize.py")
            asset = f"{name}-{variant}.onnx"
            url = external.get((name, variant), f"{base}/{asset}")
            variants[variant] = {"url": url, "bytes": described["bytes"], "sha256": described["sha256"]}
            if copy and (name, variant) not in external:
                shutil.copyfile(source, stage / asset)
        if not variants:
            raise ManifestError(f"{name}: none of {sorted(variants_wanted or [])} is in its meta.json")
        meta_asset = f"{name}-meta.json"
        if copy:
            shutil.copyfile(meta_path, stage / meta_asset)
        entries.append(
            {
                "name": name,
                "task": meta["task"],
                "meta": {"url": f"{base}/{meta_asset}", "bytes": meta_path.stat().st_size, "sha256": sha256_of(meta_path)},
                "variants": variants,
                "license": meta["upstream"]["license"],
                "license_url": meta["upstream"]["license_url"],
            }
        )
    manifest = {"schema": MANIFEST_SCHEMA, "version": version, "base_url": base, "models": entries}
    (stage / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8", newline="\n")
    return manifest


def diffusion(sources: dict) -> list[dict]:
    """PB79: generation-sources.json's text-to-image models as schema 2 catalog entries.

    Each quantisation is its transformer plus the model's shared text encoder and VAE, every file
    a resolve/<commit>/ URL on the upstream repository with its size and SHA-256. Memory follows
    the PB77 spike: video is the transformer plus the engine's 2 GiB compute reserve, system the
    text encoders and VAE plus 1 GiB.

    PB95: the encoders are named by role. Z-Image and the Qwen family take one LLM
    (`text-encoder`); the FLUX.1 family takes CLIP-L and T5-XXL (`clip-l`, `t5xxl`). A model lists
    one set or the other, and every encoder it lists counts toward its RAM.
    """
    entries = []
    for model in sources["models"]:
        shared = model["shared"]
        encoders = next((s for s in ENCODER_SETS if set(s) <= shared.keys()), None)
        if encoders is None or "vae" not in shared:
            raise ManifestError(f"{model['name']}: generation-sources.json needs a vae and a text-encoder, or a vae, clip-l and t5xxl")
        quantisations = {}
        for name, transformer in model["quantisations"].items():
            parts = [("transformer", transformer)] + [(role, shared[role]) for role in encoders] + [("vae", shared["vae"])]
            quantisations[name] = {
                "memory": {
                    "video_bytes": transformer["bytes"] + 2 * GIB,
                    "system_bytes": sum(shared[role]["bytes"] for role in encoders) + shared["vae"]["bytes"] + GIB,
                },
                "files": [{"role": role, "file": _upstream(source)} for role, source in parts],
            }
        entries.append(
            {
                "name": model["name"],
                "version": model["version"],
                "kind": "diffusion",
                "task": model["task"],
                "quantisations": quantisations,
                "license": model["license"],
                "license_url": model["license_url"],
                "non_commercial": "non-commercial" in model["license"].lower(),
                "defaults": model["defaults"],
                # PB94: what a request may give the model besides a prompt. stable-diffusion.cpp
                # starts from an image and inpaints under a mask with any model; reference images
                # need edit conditioning (FLUX Kontext, Qwen-Image-Edit), so a model lists them.
                "inputs": model.get("inputs", ["init", "mask"]),
            }
        )
    return entries


def _upstream(source: dict) -> dict:
    commit = source["commit"]
    if len(commit) != 40 or any(c not in "0123456789abcdef" for c in commit):
        raise ManifestError(f"{source['repo']}/{source['path']}: {commit} is not a full commit, so the file could change")
    url = f"https://huggingface.co/{source['repo']}/resolve/{commit}/{source['path']}"
    return {"url": url, "bytes": source["bytes"], "sha256": source["sha256"]}


def catalog(manifest: dict, sequence: int, versions: dict[str, str] | None = None, generation: dict | None = None) -> dict:
    """PB70: the schema 2 catalog over a schema 1 manifest's models.

    Each ONNX variant becomes a quantisation of one weights file. `versions` names a model's own
    version where it is not "1", so an app can tell a fixed file from the one it has. Memory per
    quantisation is left for the hardware-fit verdict (PB72) to fill.
    """
    if sequence < 1:
        raise ManifestError(f"sequence {sequence}: a catalog's sequence starts at 1 and only grows")
    versions = versions or {}
    models = [
        {
            "name": m["name"],
            "version": versions.get(m["name"], "1"),
            "kind": "onnx",
            "task": m["task"],
            "meta": m["meta"],
            "quantisations": {variant: {"files": [{"role": "weights", "file": f}]} for variant, f in m["variants"].items()},
            "license": m["license"],
            "license_url": m["license_url"],
            "non_commercial": "non-commercial" in m["license"].lower(),
        }
        for m in manifest["models"]
    ]
    if generation is not None:
        models += diffusion(generation)
    return {"schema": CATALOG_SCHEMA, "version": manifest["version"], "sequence": sequence, "models": models}


def published(document: dict) -> tuple[dict, dict[str, str]]:
    """PB104: the schema 1 manifest a document holds, and each ONNX model's version.

    A schema 1 manifest is itself. A schema 2 catalog's ONNX models are read back into schema 1,
    so --embed can run again on its own output; its diffusion and engine entries are dropped, since
    generation-sources.json is where those come from.
    """
    if document["schema"] == MANIFEST_SCHEMA:
        return document, {}
    if document["schema"] != CATALOG_SCHEMA:
        raise ManifestError(f"schema {document['schema']}: the embedded manifest is schema 1 or 2")
    onnx = [m for m in document["models"] if m["kind"] == "onnx"]
    models = [
        {
            "name": m["name"],
            "task": m["task"],
            "meta": m["meta"],
            "variants": {q: next(f["file"] for f in listed["files"] if f["role"] == "weights") for q, listed in m["quantisations"].items()},
            "license": m["license"],
            "license_url": m["license_url"],
        }
        for m in onnx
    ]
    versions = {m["name"]: m["version"] for m in onnx if m["version"] != "1"}
    return {"schema": MANIFEST_SCHEMA, "version": document["version"], "models": models}, versions


def embedded(document: dict, generation: dict, sequence: int = EMBEDDED_SEQUENCE) -> dict:
    """PB104: the catalog the app embeds: the published ONNX models and the generation models."""
    manifest, versions = published(document)
    return catalog(manifest, sequence, versions, generation)


def write_embedded(document: dict, path: Path = EMBEDDED, generation: Path = GENERATION) -> dict:
    """Writes embedded(document) to the file the app compiles in, and returns it."""
    written = embedded(document, json.loads(generation.read_text(encoding="utf-8")))
    path.write_text(json.dumps(written, indent=2) + "\n", encoding="utf-8", newline="\n")
    return written


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Build manifest.json and stage the model files to publish.")
    parser.add_argument("--embed", action="store_true", help="PB104: rewrite the app's embedded catalog and nothing else")
    parser.add_argument("--base-url", help="where the staged files will be served from")
    parser.add_argument("--version", help="the manifest version the app pins")
    parser.add_argument("--models", type=Path, default=MODELS, help="export output (default: .cache/models)")
    parser.add_argument("--stage", type=Path, default=STAGE, help="folder to stage into (default: .cache/publish)")
    parser.add_argument("--manifest-only", action="store_true", help="write manifest.json without copying files")
    parser.add_argument("--sequence", type=int, help="PB70: also write catalog.json (schema 2) with this sequence")
    args = parser.parse_args(argv)
    if args.embed:
        try:
            written = write_embedded(json.loads(EMBEDDED.read_text(encoding="utf-8")))
        except ManifestError as error:
            print(f"ERROR {error}", file=sys.stderr)
            return 1
        print(f"embedded catalog sequence {written['sequence']}: {len(written['models'])} models -> {EMBEDDED}")
        return 0
    if args.base_url is None or args.version is None:
        parser.error("--base-url and --version are required unless --embed")
    try:
        manifest = build(args.models, args.stage, args.base_url, args.version, copy=not args.manifest_only)
        if args.sequence is not None:
            written = catalog(manifest, args.sequence, generation=json.loads(GENERATION.read_text(encoding="utf-8")))
            (args.stage / "catalog.json").write_text(json.dumps(written, indent=2) + "\n", encoding="utf-8", newline="\n")
    except ManifestError as error:
        print(f"ERROR {error}", file=sys.stderr)
        return 1
    files = sum(len(m["variants"]) + 1 for m in manifest["models"])
    print(f"manifest {args.version}: {len(manifest['models'])} models, {files} files -> {args.stage}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
