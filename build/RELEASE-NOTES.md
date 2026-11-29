The first release under the Revelei name, and the first that makes images as well as restoring
them. It installs over PhotoBoost 0.3.0 in the same folder.

## For a person

- **Create**: type a prompt and get an image from a model that runs on your own PC. The Models
  panel offers Z-Image Turbo, FLUX.2 klein and Qwen-Image, each with the quantisation that fits
  your GPU, and says how fast it runs here once it has.
- **Reframe**: widen a picture to another aspect, such as a portrait to 16:9. Through an edit model
  like FLUX.2 klein it needs no prompt and leaves no seam where the original ends.
- **Out of video memory**: when another program holds the GPU, Revelei says how much is free and
  runs the model from RAM instead of failing.
- On an NVIDIA GPU, the CUDA engine downloads like a model and generates several times faster.

## For a script

- `revelei-cli` stands beside `Revelei.exe`: `generate`, `edit` and `reframe` write the image and
  print its path, or a line of JSON with `--json`. The installer can put it on your PATH (an
  unchecked option), and the Store package answers `revelei-cli` from any shell.
- `revelei-cli models --available` and `models download <name>` list and fetch the models.
- `--upscale 2|4` runs Real-ESRGAN after generation, and a `--size` past about 1.5 megapixels is
  generated smaller and upscaled to it.
- Without `--model`, the default model is used and named on stderr. `models default <name>`
  sets it, and installing another model no longer changes it.
- `reframe` goes through the edit path when the model takes reference images, and says which.

docs/COMMAND-LINE.md has every option.
