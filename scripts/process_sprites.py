"""
Chroma-key background remover + green despill + tight alpha crop
for Catty's photorealistic tabby cat sprites.

Usage:
    python scripts/process_sprites.py
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

RAW_DIR = Path(__file__).resolve().parent.parent / "Assets" / "raw"
OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "sprites"


def remove_green_screen(img: Image.Image) -> Image.Image:
    rgba = img.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)

    r = arr[..., 0]
    g = arr[..., 1]
    b = arr[..., 2]

    # Sample border pixels to estimate the exact chroma-key green color
    h, w, _ = arr.shape
    border = np.concatenate([
        arr[0, :, :3],
        arr[-1, :, :3],
        arr[:, 0, :3],
        arr[:, -1, :3],
    ], axis=0)
    bg = np.median(border, axis=0)
    bg_r, bg_g, bg_b = bg[0], bg[1], bg[2]

    # Green dominance metric works cleanly on orange/brown/cream tabby fur
    green_excess = g - np.maximum(r, b)
    dist_to_bg = np.sqrt((r - bg_r) ** 2 + (g - bg_g) ** 2 + (b - bg_b) ** 2)

    # Soft alpha ramp for natural fur edges
    alpha = np.ones((h, w), dtype=np.float32)

    # Pixels strongly close to green background become fully transparent
    bg_mask = (green_excess > 48) | (dist_to_bg < 68)
    alpha[bg_mask] = 0.0

    # Transitional fringe zone (fur whiskers & soft edges)
    fringe_mask = (~bg_mask) & ((green_excess > 12) | (dist_to_bg < 115))
    t_green = np.clip((48.0 - green_excess) / (48.0 - 12.0), 0.0, 1.0)
    t_dist = np.clip((dist_to_bg - 68.0) / (115.0 - 68.0), 0.0, 1.0)
    alpha[fringe_mask] = np.minimum(t_green[fringe_mask], t_dist[fringe_mask])

    # Despill green bounce light on remaining visible pixels
    spill = np.maximum(0.0, g - np.maximum(r, b))
    g_despilled = np.where(spill > 0, g - spill * 0.85, g)
    # Slightly warm up extreme fringe pixels so no green halo remains
    r_despilled = np.where((alpha < 0.95) & (spill > 6), np.minimum(255.0, r + spill * 0.15), r)

    out = np.empty_like(arr)
    out[..., 0] = np.clip(r_despilled, 0, 255)
    out[..., 1] = np.clip(g_despilled, 0, 255)
    out[..., 2] = np.clip(b, 0, 255)
    out[..., 3] = np.clip(alpha * 255.0, 0, 255)

    result = Image.fromarray(out.astype(np.uint8), mode="RGBA")

    # Gentle alpha erosion/smoothing to remove 1px chroma speckling
    a_chan = result.split()[3].filter(ImageFilter.MedianFilter(3))
    result.putalpha(a_chan)
    return result


def tight_crop(img: Image.Image, pad: int = 8) -> Image.Image:
    alpha = np.array(img)[..., 3]
    ys, xs = np.where(alpha > 20)
    if len(xs) == 0 or len(ys) == 0:
        return img
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(img.width, int(xs.max()) + pad + 1)
    y1 = min(img.height, int(ys.max()) + pad + 1)
    return img.crop((x0, y0, x1, y1))


def resize_max(img: Image.Image, max_dim: int = 420) -> Image.Image:
    w, h = img.size
    scale = min(max_dim / max(w, h), 1.0)
    if scale >= 1.0:
        return img
    return img.resize((max(1, int(w * scale)), max(1, int(h * scale))), Image.Resampling.LANCZOS)


def process_all() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    raw_files = sorted(RAW_DIR.glob("*.png"))
    if not raw_files:
        print(f"No PNG files found in {RAW_DIR}")
        return

    for path in raw_files:
        print(f"Processing {path.name}...")
        img = Image.open(path)
        cleaned = remove_green_screen(img)
        cropped = tight_crop(cleaned, pad=8)
        resized = resize_max(cropped, max_dim=420)
        out_path = OUT_DIR / path.name
        resized.save(out_path, "PNG", optimize=True)
        print(f"  -> saved {out_path.name} ({resized.width}x{resized.height})")


if __name__ == "__main__":
    process_all()
