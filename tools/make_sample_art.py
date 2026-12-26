"""UI 개발용 샘플 앨범아트 생성 (실제 음원의 앨범아트가 연결되면 불필요)."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

N = 720


def fbm(rng, w, h, octaves=6, base=3):
    out, amp = np.zeros((h, w)), 1.0
    for o in range(octaves):
        c = base * 2 ** o
        im = Image.fromarray(rng.random((c + 1, c * 2 + 1)).astype("f4"))
        out += amp * np.asarray(im.resize((w, h), Image.BICUBIC))
        amp *= 0.5
    return (out - out.min()) / (out.max() - out.min())


def make(seed, sky, sun, sun_col, ridge_far, ridge_near, water, cloud=0.35, trees=0.0):
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:N, 0:N] / N
    stops = np.array(sky, float)
    pos = np.linspace(0, 0.75, len(stops))
    img = np.stack([np.interp(y, pos, stops[:, i]) for i in range(3)], -1)
    d = np.hypot(x - sun[0], (y - sun[1]) * 1.1)
    glow = np.exp(-d * 5)[..., None] * 0.75 + np.clip(1 - d / 0.035, 0, 1)[..., None]
    img += (np.array(sun_col) - img) * np.clip(glow, 0, 1)
    c = np.clip((fbm(rng, N, N) - 0.45) * 2.4, 0, 1) * cloud * np.clip(1.3 - y * 1.4, 0, 1)
    img = img * (1 - c[..., None]) + (np.array(sun_col) * 0.55 + 105) * c[..., None]
    horizon = 0.68 if water else 1.0
    layers = 5
    for k in range(layers):
        t = k / (layers - 1)
        line = fbm(rng, N, 1, 7, 2)[0]
        top = (0.36 + 0.30 * t) - (0.24 - 0.10 * t) * (line - 0.35)
        if trees:
            top -= trees * t * np.abs(((np.arange(N) * (0.045 - 0.015 * t) + rng.random()) % 1) - 0.5) * (0.5 + rng.random(N // 12 + 1).repeat(12)[:N])
        m = np.clip((y - top[None, :]) * N / 1.6, 0, 1) * (y < horizon)
        col = np.array(ridge_far) * (1 - t) + np.array(ridge_near) * t
        mist = np.clip((y - top[None, :]) * 3.2, 0, 1) * (1 - t) * 0.55
        shade = col[None, None] * (1 - mist[..., None]) + img.mean((0, 1)) * mist[..., None]
        img = img * (1 - m[..., None]) + shade * m[..., None]
    if water:
        h0 = int(N * horizon)
        ys = np.arange(N - h0)
        ripple = (np.sin(ys[:, None] * 0.9 + fbm(rng, N, N - h0, 5, 4) * 16) * (1 + ys[:, None] * 0.05)).astype(int)
        src = np.clip(h0 - 1 - (ys[:, None] * 1.7).astype(int) + ripple, 0, h0 - 1)
        img[h0:] = img[src, np.arange(N)[None, :]] * 0.78 + np.array(sky[0]) * 0.08
    img *= 1 - 0.35 * np.clip(np.hypot(x - 0.5, y - 0.5) - 0.35, 0, 1)[..., None]
    img += rng.normal(0, 2.0, (N, N, 1))
    return Image.fromarray(np.clip(img, 0, 255).astype("u1")).filter(ImageFilter.GaussianBlur(0.6))


SCENES = {
    "cloudy_no_autumn": dict(seed=11, sky=[(92, 118, 160), (190, 150, 185), (255, 170, 165)], sun=(0.62, 0.46), sun_col=(255, 205, 185), ridge_far=(120, 115, 140), ridge_near=(22, 26, 38), water=True, cloud=0.75),
    "forest_path": dict(seed=22, sky=[(120, 160, 90), (190, 205, 120), (235, 230, 160)], sun=(0.5, 0.35), sun_col=(250, 250, 190), ridge_far=(95, 135, 75), ridge_near=(12, 32, 16), water=False, cloud=0.2, trees=0.45),
    "sunset_melody": dict(seed=33, sky=[(105, 70, 130), (230, 100, 105), (255, 175, 90)], sun=(0.55, 0.55), sun_col=(255, 235, 170), ridge_far=(170, 80, 100), ridge_near=(40, 20, 40), water=True, cloud=0.5),
    "mist_and_light": dict(seed=44, sky=[(170, 195, 210), (215, 220, 225), (245, 225, 215)], sun=(0.4, 0.3), sun_col=(255, 245, 235), ridge_far=(165, 185, 195), ridge_near=(35, 58, 68), water=False, cloud=0.5, trees=0.25),
    "river_reflection": dict(seed=55, sky=[(85, 145, 170), (165, 195, 195), (250, 195, 165)], sun=(0.5, 0.52), sun_col=(255, 220, 185), ridge_far=(95, 130, 140), ridge_near=(14, 38, 42), water=True, cloud=0.25, trees=0.3),
    "echoes": dict(seed=66, sky=[(60, 35, 20), (185, 110, 35), (255, 200, 90)], sun=(0.35, 0.4), sun_col=(255, 240, 180), ridge_far=(140, 80, 30), ridge_near=(18, 10, 8), water=False, cloud=0.7),
    "tranquil_flow": dict(seed=77, sky=[(20, 35, 95), (60, 95, 185), (165, 165, 225)], sun=(0.7, 0.3), sun_col=(225, 225, 255), ridge_far=(65, 85, 150), ridge_near=(8, 16, 40), water=True, cloud=0.2),
    "golden_hour": dict(seed=88, sky=[(150, 125, 110), (240, 180, 110), (255, 220, 150)], sun=(0.45, 0.42), sun_col=(255, 245, 205), ridge_far=(205, 145, 90), ridge_near=(50, 28, 16), water=False, cloud=0.6, trees=0.2),
}

out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
for name, kw in SCENES.items():
    make(**kw).save(out / f"{name}.jpg", quality=90)
sheet = Image.new("RGB", (1200, 600))
for i, name in enumerate(SCENES):
    sheet.paste(Image.open(out / f"{name}.jpg").resize((300, 300)), (i % 4 * 300, i // 4 * 300))
if len(sys.argv) > 2:
    sheet.save(sys.argv[2])