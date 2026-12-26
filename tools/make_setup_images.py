"""설치 화면 그림 생성. 노을 하늘과 산, 스펙트럼 위에 앱 아이콘을 얹는다.

사용: python tools/make_setup_images.py
필요: numpy, Pillow, 먼저 만들어 둔 app.ico (make_icons.py)

화면 배율마다 맞는 크기를 Inno Setup이 고르므로 100, 125, 150, 200%를 모두 만든다.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).parent.parent
OUT = ROOT / "tools/setup"
SCALES = [100, 125, 150, 200]
SIDE, LOGO = (203, 387), 56     # 100%에서의 크기 (마지막 화면 왼쪽, 나머지 화면 오른쪽 위)
UP = 3                          # 이만큼 크게 그린 뒤 줄여 가장자리를 매끄럽게 한다

SKY = [(0, 0x5E7FB4), (.38, 0x8B86A6), (.60, 0xD99C93), (.74, 0xF2B58F)]     # 앱 아이콘과 같은 노을색
HILLS = [(.60, .035, 1.1, .4, 0x9A7F9E), (.68, .045, .8, 2.6, 0x66638C), (.78, .035, 1.3, 4.4, 0x39476B)]    # 높이, 굴곡, 물결 수, 시작, 색
BARS = [0x7FB0FF, 0xDCE9FF, 0xFFFFFF, 0xFFB08A, 0xD6B4F0]
SHAPE = [.16, .30, .22, .52, .40, .78, .58, 1, .70, .86, .50, .64, .34, .44, .24, .30, .14]


def rgb(h):
    return np.array([h >> 16 & 255, h >> 8 & 255, h & 255], "f4")


def ramp(stops, t):
    at = [s[0] for s in stops]
    return np.stack([np.interp(t, at, [rgb(s[1])[c] for s in stops]) for c in range(3)], -1)


def app_icon(size):
    icon = Image.open(ROOT / "src/MusicPlayer/Assets/Icons/app.ico")
    icon.size = (256, 256)
    return icon.convert("RGBA").resize((size, size), Image.LANCZOS)


def side(w, h):
    W, H = w * UP, h * UP
    y = np.repeat(np.linspace(0, 1, H)[:, None], W, 1)
    x = np.repeat(np.linspace(0, 1, W)[None], H, 0)
    p = ramp(SKY, y)
    for top, swell, waves, start, color in HILLS:
        edge = top + swell * np.sin(x * waves * 2 * np.pi + start)
        p = np.where((y > edge)[..., None], rgb(color) * (1 - .35 * np.clip(y - edge, 0, 1)[..., None]), p)
    img = Image.fromarray(p.clip(0, 255).astype("u1")).convert("RGBA")

    # 스펙트럼과 물에 비친 모습
    bars = Image.new("RGBA", (W, H))
    draw = ImageDraw.Draw(bars)
    step, base = W * .76 / len(SHAPE), H * .89
    for i, v in enumerate(SHAPE):
        c = tuple(ramp([(k / (len(BARS) - 1), b) for k, b in enumerate(BARS)], np.array(i / (len(SHAPE) - 1))).astype(int))
        left, tall = W * .12 + i * step, v * H * .10
        draw.rounded_rectangle((left, base - tall, left + step * .55, base), step * .27, c + (235,))
        draw.rounded_rectangle((left, base + H * .006, left + step * .55, base + H * .006 + tall * .4), step * .27, c + (60,))
    img.alpha_composite(bars.filter(ImageFilter.GaussianBlur(W * .02)))
    img.alpha_composite(bars)
    img = img.resize((w, h), Image.LANCZOS)

    size = round(w * .56)
    at = ((w - size) // 2, round(h * .21))
    shadow = Image.new("RGBA", (w, h))
    ImageDraw.Draw(shadow).rounded_rectangle((at[0] + size * .07, at[1] + size * .12, at[0] + size * .93, at[1] + size * .98), size * .2, (20, 28, 52, 120))
    img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(size * .07)))
    img.alpha_composite(app_icon(size), at)
    return img.convert("RGB")


OUT.mkdir(exist_ok=True)
for s in SCALES:
    side(SIDE[0] * s // 100, SIDE[1] * s // 100).save(OUT / f"side-{s}.png", optimize=True)
    logo = Image.new("RGBA", (LOGO * s // 100,) * 2)
    logo.alpha_composite(app_icon(logo.width * 3 // 4), (logo.width // 10, logo.width // 8))      # 창 가장자리에 붙지 않게 둘레를 비운다
    logo.save(OUT / f"logo-{s}.png", optimize=True)
