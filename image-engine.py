"""Local diffusion -> native pixel grid. No paid API or project mutation."""
import argparse
import json
import os
import sys
import urllib.request
from collections import deque
from pathlib import Path

ROOT = Path(__file__).resolve().parent
RUNTIME = ROOT / 'runtime'
MODEL = RUNTIME / 'dreamshaper-8'
os.environ['HF_HOME'] = str(RUNTIME / 'hf-cache')
os.environ['HF_HUB_DISABLE_SYMLINKS_WARNING'] = '1'
os.environ['HF_HUB_DISABLE_TELEMETRY'] = '1'
sys.stdout.reconfigure(encoding='utf-8')
sys.stderr.reconfigure(encoding='utf-8')


def progress(text):
    print(text, flush=True)


def download():
    from huggingface_hub import snapshot_download
    progress('이미지 모델 다운로드 중…')
    snapshot_download('Lykon/dreamshaper-8', local_dir=str(MODEL),
                      allow_patterns=['*.json', '*.txt', '*fp16.safetensors', 'README.md'],
                      max_workers=3)
    (RUNTIME / 'image-ready.txt').write_text('DreamShaper 8 / fp16', encoding='utf-8')
    progress('이미지 모델 준비 완료')


def translate(prompt, model):
    if not any(ord(c) > 127 for c in prompt):
        return prompt
    progress('한국어 요청 해석 중…')
    payload = json.dumps({
        'model': model, 'stream': False, 'keep_alive': 0,
        'prompt': 'Translate the following visual description into concise English. '
                  'Preserve the subject, colors and details. Output ONLY the translation, '
                  'without explanations, JSON or code. Description: ' + prompt,
        'options': {'temperature': 0, 'num_predict': 180, 'num_ctx': 2048}
    }).encode()
    try:
        req = urllib.request.Request('http://127.0.0.1:11434/api/generate', data=payload,
                                     headers={'Content-Type': 'application/json'})
        with urllib.request.urlopen(req, timeout=120) as response:
            text = json.load(response).get('response', '').strip().strip('"')
        if not text or any('\uac00' <= c <= '\ud7a3' for c in text):
            raise ValueError('영어 변환 결과를 얻지 못했습니다.')
        return text[:1600]
    except Exception as error:
        raise RuntimeError('한국어 해석에 실패했습니다. Ollama를 실행하거나 영어로 입력하세요. ' + str(error)) from error


def background_mask(image):
    """Remove an edge-connected neutral matte; preserve enclosed highlights/details."""
    import numpy as np
    rgb = np.asarray(image.convert('RGB'), dtype=np.int16)
    corners = np.array([rgb[0, 0], rgb[0, -1], rgb[-1, 0], rgb[-1, -1]])
    matte = np.median(corners, axis=0)
    if matte.max() <= 40 and (corners.max(axis=0) - corners.min(axis=0)).max() <= 24:
        eligible = np.abs(rgb - matte).max(axis=2) <= 20
    else:
        eligible = (rgb.min(axis=2) >= 225) & ((rgb.max(axis=2) - rgb.min(axis=2)) <= 24)
    height, width = eligible.shape
    removed = np.zeros((height, width), dtype=bool)
    queue = deque()
    for x in range(width):
        queue.extend([(x, 0), (x, height - 1)])
    for y in range(height):
        queue.extend([(0, y), (width - 1, y)])
    while queue:
        x, y = queue.popleft()
        if x < 0 or y < 0 or x >= width or y >= height or removed[y, x] or not eligible[y, x]:
            continue
        removed[y, x] = True
        queue.extend([(x-1, y), (x+1, y), (x, y-1), (x, y+1)])
    return removed


def remove_isolated_pixels(opaque):
    """Remove only single pixels with no opaque 8-neighbor; use the original mask."""
    import numpy as np
    padded = np.pad(opaque, 1, constant_values=False)
    neighbors = np.zeros_like(opaque)
    height, width = opaque.shape
    for dy in range(3):
        for dx in range(3):
            if dx != 1 or dy != 1:
                neighbors |= padded[dy:dy + height, dx:dx + width]
    return opaque & neighbors


def detect_grid(image, max_cell=64):
    """Detect exact repeated pixel blocks; return 1 for ambiguous/noisy images."""
    import numpy as np
    rgba = np.array(image.convert('RGBA'))
    rgba[rgba[:, :, 3] == 0] = 0
    h, w = rgba.shape[:2]
    xs = np.flatnonzero(np.any(rgba[:, 1:] != rgba[:, :-1], axis=(0, 2))) + 1
    ys = np.flatnonzero(np.any(rgba[1:] != rgba[:-1], axis=(1, 2))) + 1
    if len(xs) < 2 or len(ys) < 2:
        return 1
    for cell in range(min(max_cell, w, h), 1, -1):
        if w % cell == 0 and h % cell == 0 and np.all(xs % cell == 0) and np.all(ys % cell == 0):
            return cell
    return 1


def clean_color_speckles(rgba, opaque, tolerance=48):
    """Replace isolated near-color speckles surrounded by one dominant color."""
    import numpy as np
    rgb = rgba[:, :, :3].astype(np.int16)
    result = rgba.copy()
    h, w = opaque.shape
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if not opaque[y, x]:
                continue
            neighbors = rgb[y-1:y+2, x-1:x+2].reshape(-1, 3)
            valid = opaque[y-1:y+2, x-1:x+2].reshape(-1).copy()
            valid[4] = False
            colors, counts = np.unique(neighbors[valid], axis=0, return_counts=True)
            if not len(counts):
                continue
            i = counts.argmax()
            if counts[i] >= 7 and 0 < np.abs(colors[i] - rgb[y, x]).max() <= tolerance:
                result[y, x, :3] = colors[i]
    return result


def pixelize(image, width, height, color_count=24, transparent=True, alpha_threshold=128, sampling="box", remove_isolated=False, clean_speckles=False):
    import numpy as np
    from PIL import Image
    if not (2 <= color_count <= 256 and 1 <= alpha_threshold <= 255):
        raise ValueError('색상 수는 2~256, 투명도 기준은 1~255입니다.')
    if sampling not in ('box', 'nearest', 'auto'):
        raise ValueError('지원하지 않는 격자 변환 방식입니다.')
    image = image.convert('RGBA')
    if transparent:
        pixels = np.array(image)
        pixels[background_mask(image), 3] = 0
        image = Image.fromarray(pixels)
    if sampling == 'auto':
        cell = detect_grid(image)
        if cell > 1:
            image = image.resize((image.width // cell, image.height // cell), Image.Resampling.NEAREST)
        sampling = 'nearest' if cell > 1 else 'box'
    # Premultiplied resizing avoids white fringes around the transparent silhouette.
    scale = min(width / image.width, height / image.height)
    fitted = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
    resized = image.convert('RGBa').resize(fitted, Image.Resampling.NEAREST if sampling == 'nearest' else Image.Resampling.BOX).convert('RGBA')
    small = Image.new('RGBA', (width, height))
    small.paste(resized, ((width - fitted[0]) // 2, (height - fitted[1]) // 2))
    rgba = np.asarray(small)
    opaque = rgba[:, :, 3] >= alpha_threshold
    if remove_isolated:
        opaque = remove_isolated_pixels(opaque)
    if not opaque.any():
        raise ValueError('보정 후 남은 픽셀이 없습니다. 배경 제거·고립 픽셀 제거를 끄거나 투명도 기준을 낮추세요.')
    if clean_speckles:
        rgba = clean_color_speckles(rgba, opaque)
    # Derive colors only from visible pixels, without introducing dither speckles.
    visible = Image.fromarray(rgba[:, :, :3][opaque].reshape(1, -1, 3))
    quantized = visible.quantize(colors=color_count, method=Image.Quantize.MEDIANCUT,
                                 dither=Image.Dither.NONE).convert('RGB')
    colors = list(quantized.getdata())
    palette = list(dict.fromkeys('#%02X%02X%02X' % color for color in colors))
    result = Image.new('RGBA', (width, height))
    native = []
    cursor = 0
    for y in range(height):
        for x in range(width):
            if opaque[y, x]:
                color = colors[cursor]
                cursor += 1
                result.putpixel((x, y), color + (255,))
                native.append('#%02X%02X%02X' % color)
            else:
                native.append(None)
    return result, palette, native


def run(request_path):
    import torch
    from diffusers import StableDiffusionPipeline, DPMSolverMultistepScheduler
    from PIL import Image
    request = json.loads(Path(request_path).read_text(encoding='utf-8-sig'))
    width, height = int(request['width']), int(request['height'])
    if not (8 <= width <= 256 and 8 <= height <= 256):
        raise ValueError('지원하는 격자 크기는 8~256입니다.')
    if not torch.cuda.is_available():
        raise RuntimeError('NVIDIA GPU를 사용할 수 없습니다. 드라이버와 이미지 엔진 설치 상태를 확인하세요.')
    prompt = translate(str(request['prompt']), str(request.get('model', 'qwen2.5-coder:7b')))
    transparent = bool(request.get('transparent', True))
    out = Path(request_path).resolve().parent / (Path(request_path).stem + '-images')
    out.mkdir(parents=True, exist_ok=True)
    progress('로컬 이미지 모델 불러오는 중…')
    pipe = StableDiffusionPipeline.from_pretrained(str(MODEL), torch_dtype=torch.float16,
                                                   variant='fp16', use_safetensors=True,
                                                   local_files_only=True)
    pipe.scheduler = DPMSolverMultistepScheduler.from_config(pipe.scheduler.config,
                                                             algorithm_type='dpmsolver++', use_karras_sigmas=True)
    # Only the active model component is kept on GPU, leaving room on 8 GB laptops.
    pipe.enable_model_cpu_offload()
    pipe.enable_vae_slicing()
    pipe.set_progress_bar_config(disable=True)
    style = ('pixel art game sprite, isolated on plain white background, one small centered object, '
             'wide empty margin, full object visible, flat colors, dark outline') if transparent else (
             'pixel art video game environment, clear large shapes, limited harmonious colors, coherent scene')
    negative = 'text, letters, watermark, signature, photo, photorealistic, blurry, cropped, cut off, collage, sprite sheet, multiple views, duplicate, gradient background, halo, circle, black background'
    candidates = []
    seed = int(request.get('seed', 42))
    for index in range(4):
        progress('그림 후보 %d/2 생성 중…' % (len(candidates) + 1))
        generated = pipe(style + ', ' + prompt, negative_prompt=negative,
                         width=512, height=512, num_inference_steps=24, guidance_scale=7,
                         generator=torch.Generator(device='cpu').manual_seed(seed + index))
        if generated.nsfw_content_detected and generated.nsfw_content_detected[0]:
            progress('표시 가능한 다른 후보를 생성합니다…')
            continue
        original = generated.images[0]
        original_path = out / ('original-%d.png' % index)
        original.save(original_path)
        pixel, palette, pixels = pixelize(original, width, height, int(request.get('colors', 24)), transparent,
                                          int(request.get('alphaThreshold', 128)), request.get('sampling', 'box'),
                                          bool(request.get('removeIsolated', False)), bool(request.get('cleanSpeckles', False)))
        preview_path = out / ('pixel-%d.png' % index)
        pixel.resize((width * 8, height * 8), Image.Resampling.NEAREST).save(preview_path)
        candidates.append({'original': str(original_path), 'preview': str(preview_path),
                           'palette': palette, 'pixels': pixels, 'seed': seed + index})
        if len(candidates) == 2:
            break
    if not candidates:
        raise RuntimeError('표시 가능한 생성 결과가 없습니다. 다른 요청으로 다시 시도하세요.')
    result = {'width': width, 'height': height, 'revision': request['revision'],
              'prompt': prompt, 'candidates': candidates}
    Path(str(request_path) + '.result.json').write_text(json.dumps(result), encoding='utf-8')
    progress('후보 %d개 생성 완료 · 미리보기에서 선택하세요' % len(candidates))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--download', action='store_true')
    parser.add_argument('request', nargs='?')
    args = parser.parse_args()
    try:
        if args.download:
            download()
        elif args.request:
            run(args.request)
        else:
            parser.error('request file is required')
    except Exception as error:
        print(str(error), file=sys.stderr, flush=True)
        sys.exit(1)
