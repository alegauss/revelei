"""PB12: build-manifest.py turns meta.json folders into a manifest and flat release assets."""

from __future__ import annotations

import hashlib
import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPTS = Path(__file__).resolve().parent.parent


def _load():
    spec = importlib.util.spec_from_file_location("build_manifest", SCRIPTS / "build-manifest.py")
    module = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = module
    spec.loader.exec_module(module)
    return module


bm = _load()


class BuildManifestTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        root = Path(temporary.name)
        self.models, self.stage = root / "models", root / "stage"
        self.payload = b"onnx bytes"
        folder = self.models / "tiny-x4"
        folder.mkdir(parents=True)
        (folder / "fp32.onnx").write_bytes(self.payload)
        self.meta = {
            "name": "tiny-x4",
            "task": "upscale",
            "variants": {
                "fp32": {"file": "fp32.onnx", "bytes": len(self.payload), "sha256": hashlib.sha256(self.payload).hexdigest()}
            },
            "upstream": {"license": "BSD-3-Clause", "license_url": "https://example.org/LICENSE"},
        }
        (folder / "meta.json").write_text(json.dumps(self.meta), encoding="utf-8")

    def test_manifest_lists_urls_sizes_and_hashes(self):
        manifest = bm.build(self.models, self.stage, "https://host/models/v1/", "1")
        model = manifest["models"][0]
        self.assertEqual("https://host/models/v1/tiny-x4-fp32.onnx", model["variants"]["fp32"]["url"])
        self.assertEqual(hashlib.sha256(self.payload).hexdigest(), model["variants"]["fp32"]["sha256"])
        self.assertEqual("https://host/models/v1/tiny-x4-meta.json", model["meta"]["url"])
        self.assertEqual("BSD-3-Clause", model["license"])
        self.assertEqual(manifest, json.loads((self.stage / "manifest.json").read_text(encoding="utf-8")))

    def test_files_are_staged_under_flat_asset_names(self):
        bm.build(self.models, self.stage, "https://host", "1")
        self.assertEqual(self.payload, (self.stage / "tiny-x4-fp32.onnx").read_bytes())
        self.assertTrue((self.stage / "tiny-x4-meta.json").is_file())

    def test_a_file_that_differs_from_meta_json_is_refused(self):
        (self.models / "tiny-x4" / "fp32.onnx").write_bytes(b"changed!!!")
        with self.assertRaises(bm.ManifestError):
            bm.build(self.models, self.stage, "https://host", "1")

    def test_the_catalog_is_schema_2_with_weights_by_quantisation(self):
        # PB70: the same models, each with a version, a kind and its variants as weights files.
        manifest = bm.build(self.models, self.stage, "https://host", "1")
        catalog = bm.catalog(manifest, 3, versions={"tiny-x4": "2"})
        model = catalog["models"][0]
        self.assertEqual((2, 3), (catalog["schema"], catalog["sequence"]))
        self.assertEqual(("2", "onnx", False), (model["version"], model["kind"], model["non_commercial"]))
        self.assertEqual([{"role": "weights", "file": manifest["models"][0]["variants"]["fp32"]}], model["quantisations"]["fp32"]["files"])

    def test_the_generation_models_are_pinned_upstream_by_role(self):
        # PB79: each quantisation is its transformer plus the shared text encoder and VAE.
        sources = json.loads((SCRIPTS / "generation-sources.json").read_text(encoding="utf-8"))
        entries = bm.diffusion(sources)
        self.assertEqual(["z-image-turbo", "flux-2-klein-4b", "qwen-image"], [e["name"] for e in entries])
        for entry in entries:
            self.assertEqual(("diffusion", False), (entry["kind"], entry["non_commercial"]))
            for quantisation in entry["quantisations"].values():
                self.assertEqual(["transformer", "text-encoder", "vae"], [f["role"] for f in quantisation["files"]])
                for listed in quantisation["files"]:
                    self.assertRegex(listed["file"]["url"], r"^https://huggingface\.co/.+/resolve/[0-9a-f]{40}/")
                    self.assertRegex(listed["file"]["sha256"], r"^[0-9a-f]{64}$")
        qwen = entries[2]["quantisations"]["q4_0"]
        self.assertEqual(11852773920 + (2 << 30), qwen["memory"]["video_bytes"])
        self.assertEqual(4683072512 + 253806246 + (1 << 30), qwen["memory"]["system_bytes"])

    def test_a_flux_model_lists_clip_l_and_t5xxl_and_counts_both_in_its_ram(self):
        # PB95: FLUX.1 takes two encoders, named by role.
        sha = "a" * 64
        commit = "b" * 40

        def pinned(path: str, size: int) -> dict:
            return {"repo": "owner/flux", "commit": commit, "path": path, "bytes": size, "sha256": sha}

        sources = {"models": [{
            "name": "flux-1-schnell", "version": "1", "task": "text-to-image", "license": "Apache-2.0",
            "license_url": "https://host", "defaults": {"steps": 4, "guidance": 1.0},
            "shared": {"clip-l": pinned("clip_l.safetensors", 100), "t5xxl": pinned("t5xxl.gguf", 200), "vae": pinned("ae.safetensors", 50)},
            "quantisations": {"q4_0": pinned("flux1-schnell-q4_0.gguf", 1000)},
        }]}
        entry = bm.diffusion(sources)[0]["quantisations"]["q4_0"]
        self.assertEqual(["transformer", "clip-l", "t5xxl", "vae"], [f["role"] for f in entry["files"]])
        self.assertEqual(100 + 200 + 50 + (1 << 30), entry["memory"]["system_bytes"])
        del sources["models"][0]["shared"]["t5xxl"]
        with self.assertRaises(bm.ManifestError):
            bm.diffusion(sources)

    def test_a_generation_file_not_pinned_to_a_commit_is_refused(self):
        sources = json.loads((SCRIPTS / "generation-sources.json").read_text(encoding="utf-8"))
        sources["models"][0]["quantisations"]["q4_k"]["commit"] = "main"
        with self.assertRaises(bm.ManifestError):
            bm.diffusion(sources)

    def test_the_catalog_appends_the_generation_models(self):
        manifest = bm.build(self.models, self.stage, "https://host", "1")
        sources = json.loads((SCRIPTS / "generation-sources.json").read_text(encoding="utf-8"))
        names = [m["name"] for m in bm.catalog(manifest, 1, generation=sources)["models"]]
        self.assertEqual(["tiny-x4", "z-image-turbo", "flux-2-klein-4b", "qwen-image"], names)

    def test_a_generation_model_takes_an_init_image_and_a_mask_unless_it_lists_its_inputs(self):
        # PB94: reference images only where generation-sources.json says the model edits.
        sources = json.loads((SCRIPTS / "generation-sources.json").read_text(encoding="utf-8"))
        entries = {e["name"]: e for e in bm.diffusion(sources)}
        self.assertEqual(["init", "mask"], entries["z-image-turbo"]["inputs"])
        # PB110: FLUX.2 klein edits, so reframe --via edit may give it the original as a reference.
        self.assertEqual(["init", "mask", "references"], entries["flux-2-klein-4b"]["inputs"])
        sources["models"][0]["inputs"] = ["init", "mask", "references"]
        self.assertEqual(["init", "mask", "references"], bm.diffusion(sources)[0]["inputs"])

    def test_the_embedded_catalog_is_what_embed_writes(self):
        # PB104: models-manifest.json is --embed's output over itself, so a source changed without
        # re-running --embed fails here, and the generation models are all in it.
        committed = bm.EMBEDDED.read_text(encoding="utf-8")
        document = json.loads(committed)
        sources = json.loads(bm.GENERATION.read_text(encoding="utf-8"))
        self.assertEqual(committed, json.dumps(bm.embedded(document, sources), indent=2) + "\n")
        self.assertEqual((2, bm.EMBEDDED_SEQUENCE), (document["schema"], document["sequence"]))
        diffusion = [m["name"] for m in document["models"] if m["kind"] == "diffusion"]
        self.assertEqual([m["name"] for m in sources["models"]], diffusion)
        self.assertNotIn("engine", {m["kind"] for m in document["models"]})

    def test_embed_takes_a_published_schema_1_manifest_and_keeps_its_onnx_models(self):
        manifest = bm.build(self.models, self.stage, "https://host", "1")
        sources = json.loads(bm.GENERATION.read_text(encoding="utf-8"))
        first = bm.embedded(manifest, sources)
        self.assertEqual(["tiny-x4", "z-image-turbo", "flux-2-klein-4b", "qwen-image"], [m["name"] for m in first["models"]])
        self.assertEqual(first, bm.embedded(first, sources))
        path = self.stage / "embedded.json"
        self.assertEqual(first, bm.write_embedded(manifest, path))
        self.assertEqual(first, json.loads(path.read_text(encoding="utf-8")))

    def test_a_catalog_sequence_below_1_is_refused(self):
        manifest = bm.build(self.models, self.stage, "https://host", "1")
        with self.assertRaises(bm.ManifestError):
            bm.catalog(manifest, 0)

    def test_no_models_is_refused(self):
        with self.assertRaises(bm.ManifestError):
            bm.build(self.stage, self.stage, "https://host", "1")


if __name__ == "__main__":
    unittest.main()
