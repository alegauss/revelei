# Microsoft Store listing — Revelei (PB91)

What Partner Center asks for when the package is submitted, kept beside the manifest so a submission and
the code it describes are reviewed together. Keep the wording in step with the README and the site: the
pitch, the privacy facts and the model licenses are the same claims.

**This file is the source of the listing's text**, read by `build\store-listing-lib.ps1` (after
claude-tray's T412). The app is reserved in Partner Center as Alegauss.Revelei (Store ID 9PNF6BLN26S8);
the submission API cannot create an app, and the first submission, with the age rating questionnaire,
goes through the Partner Center page. Later ones go through the submission API with the credentials in
the user variables `STORE_TENANT_ID`, `STORE_CLIENT_ID` and `STORE_CLIENT_SECRET`, never in this
repository.

Each language section below must keep its shape — four bold headers (short description, description,
features, captions) and six `**Label:**` lines (keywords, copyright, the badge, then the trailer's
opening, its local claim and its closing line) — or the scripts stop and say which section broke. A
caption is `headline | smaller line`; the words of the headline in `[brackets]` are drawn in the accent,
and the Store's caption is the headline without them. The screenshots come from the winwright cases'
desk, never from the author's own photos.

## Once per submission (not per language)

**Privacy policy URL:** https://alegauss.com/revelei/#privacy

**Website:** https://alegauss.com/revelei/

**Support contact:** https://github.com/alegauss/revelei/issues

### Notes for certification

Revelei is a desktop photo app. Open a photo (or drop one on the window) and run Upscale, Restore
faces, Remove background or Remove noise; Create makes an image from a text prompt once a generation
model is downloaded from the Models panel. Upscaling and noise removal work offline from the first
start; the other operations download their model the first time they are used, after showing its size,
source and license.

Data: the app sends no telemetry, analytics or crash reports, and nothing to the developer. Photos are
processed on the PC and never uploaded. The only network requests are the model downloads the user
starts, from GitHub and Hugging Face, and the signed model catalog.

### Restricted capability: runFullTrust

> Revelei is a classic Win32 desktop application (.NET and WPF) packaged as MSIX with the Desktop
> Bridge, so it runs as Windows.FullTrustApplication. It does not elevate or install services or
> drivers. It needs full trust to run AI models on the GPU through DirectML and Windows ML, to start
> its own generation process (Revelei.Generation.Host.exe, in the package) for text-to-image, and to
> keep downloaded models in a folder the user may choose outside the package's data folder.

---

## English (en-us)

**Short description**

Upscale, restore faces, remove backgrounds and noise, and create images from a prompt, all with AI on
your own PC. Your photos are never uploaded.

**Description**

Revelei improves photos with AI models that run on your own computer. Upscale a photo two or four
times with Real-ESRGAN, restore blurred faces with GFPGAN, cut out the background with RMBG-1.4 and
ViTMatte, or clean up noise with SCUNet, then crop, adjust and export to PNG, JPEG or WebP.

Create turns a text prompt into an image with Z-Image Turbo, FLUX.2 klein or Qwen-Image, downloaded
once from the Models panel, which says beforehand whether each model runs well, slower or not at all on
your PC.

Everything runs on your PC, on the graphics card when there is one and on the processor when there is
not. There is no account, nothing is uploaded and nothing is sent to the developer.

GFPGAN v1.4 has parts under non-commercial licenses, and RMBG-1.4 is licensed by BRIA for
non-commercial use only; the app shows each model's license before it is downloaded.

**Product features**

- Upscale photos 2x or 4x with Real-ESRGAN
- Restore faces with GFPGAN, remove backgrounds with RMBG-1.4 and ViTMatte
- Remove noise with SCUNet
- Create images from a prompt with Z-Image Turbo, FLUX.2 klein or Qwen-Image
- Compare before and after, undo any step, export PNG, JPEG or WebP
- Runs on any DirectX 12 graphics card, or on the processor
- No account, no uploads, no telemetry

**Keywords:** photo, upscale, AI, restore faces, remove background, denoise, image generation

**Copyright and trademark:** © Alegauss. Model names belong to their authors.

**Local badge:** Runs on your PC · Nothing uploaded

**Trailer, photo:** Old photo, [new detail] | Upscale, restore faces and remove noise with AI on your own PC

**Trailer, local:** Everything runs [on your PC] | No account, no uploads, nothing sent to the developer

**Trailer end:** Free on the Microsoft Store

**Screenshot captions**

1. Four times the pixels, [with real detail] | Real-ESRGAN upscales on your graphics card, tile by tile
2. Faces [brought back into focus] | GFPGAN restores each face and leaves the rest of the photo as it was
3. The background, [cut out cleanly] | RMBG-1.4 and ViTMatte keep the hair at the edge
4. An image [from a sentence] | Create runs the model on your PC, and every image keeps its prompt and seed

## Português (Brasil) (pt-br)

**Short description**

Amplie, restaure rostos, remova fundos e ruído e crie imagens a partir de um texto, tudo com IA no seu
próprio PC. Suas fotos nunca são enviadas.

**Description**

O Revelei melhora fotos com modelos de IA que rodam no seu computador. Amplie uma foto duas ou quatro
vezes com o Real-ESRGAN, restaure rostos borrados com o GFPGAN, recorte o fundo com o RMBG-1.4 e o
ViTMatte ou limpe o ruído com o SCUNet, e depois recorte, ajuste e exporte em PNG, JPEG ou WebP.

O Criar transforma um texto numa imagem com o Z-Image Turbo, o FLUX.2 klein ou o Qwen-Image, baixados
uma vez no painel Modelos, que diz antes se cada modelo roda bem, mais devagar ou não roda no seu PC.

Tudo roda no seu PC, na placa de vídeo quando houver e no processador quando não houver. Não há conta,
nada é enviado e nada vai para o desenvolvedor.

O GFPGAN v1.4 tem partes sob licenças não comerciais, e o RMBG-1.4 é licenciado pela BRIA só para uso
não comercial; o app mostra a licença de cada modelo antes de baixá-lo.

**Product features**

- Amplie fotos 2x ou 4x com o Real-ESRGAN
- Restaure rostos com o GFPGAN, remova fundos com o RMBG-1.4 e o ViTMatte
- Remova ruído com o SCUNet
- Crie imagens a partir de um texto com o Z-Image Turbo, o FLUX.2 klein ou o Qwen-Image
- Compare antes e depois, desfaça qualquer passo, exporte em PNG, JPEG ou WebP
- Roda em qualquer placa de vídeo com DirectX 12, ou no processador
- Sem conta, sem envio de fotos, sem telemetria

**Keywords:** foto, ampliar, IA, restaurar rostos, remover fundo, remover ruído, gerar imagens

**Copyright and trademark:** © Alegauss. Os nomes dos modelos pertencem aos seus autores.

**Local badge:** Roda no seu PC · Nada é enviado

**Trailer, photo:** Foto antiga, [detalhe novo] | Amplie, restaure rostos e remova ruído com IA no seu próprio PC

**Trailer, local:** Tudo roda [no seu PC] | Sem conta, sem envio de fotos, nada vai para o desenvolvedor

**Trailer end:** Grátis na Microsoft Store

**Screenshot captions**

1. Quatro vezes os pixels, [com detalhe de verdade] | O Real-ESRGAN amplia na sua placa de vídeo, bloco a bloco
2. Rostos [de volta ao foco] | O GFPGAN restaura cada rosto e deixa o resto da foto como estava
3. O fundo, [recortado com capricho] | O RMBG-1.4 e o ViTMatte preservam o cabelo na borda
4. Uma imagem [a partir de uma frase] | O Criar roda o modelo no seu PC, e cada imagem guarda o texto e a semente
