"""파일 타입별 아이콘과 앱 아이콘(.ico) 생성. 비치는 색 유리판 + 파형 + 포맷 이름.

사용: python tools/make_icons.py src/MusicPlayer/Assets/Icons [비교 이미지.png]
필요: numpy, Pillow, Windows 기본 글꼴 Bahnschrift

작은 크기는 큰 그림을 줄이지 않고 크기마다 배치를 따로 정한다(LAYOUT). 16px은 글자만 남긴다.
"""
import io
import struct
import sys
from multiprocessing import Pool
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

SIZES = [16, 20, 24, 32, 48, 64, 256]
APP = "app"

# 포맷: (짙은 색, 옅은 색)
COLORS = {
    "mp3": (0x4C8FFF, 0xA6D4FF),
    "flac": (0xFF9A2E, 0xFFE09A),
    "m4a": (0xFF62AE, 0xFFC2DF),
    "aac": (0xF2454F, 0xFFB0A8),
    "wav": (0x14B8AE, 0xA4F0E6),
    "wma": (0x4DB84E, 0xC4F0A8),
    "ogg": (0x8E6BFF, 0xD8C0FF),
    "opus": (0x6E82A8, 0xD5E1F8),
    APP: (0x6C8FE0, 0xFFB690),
}
APP_WAVE = [0x7FB0FF, 0xDCE9FF, 0xFFFFFF, 0xFFB08A, 0xD6B4F0]

# 그림은 격자 단위로 그린다. 64px과 256px은 같은 격자를 쓴다.
# 크기: (격자, 격자 한 칸의 렌더 픽셀)
GRID = {16: (16, 48), 20: (20, 40), 24: (24, 40), 32: (32, 24), 48: (48, 16), 64: (64, 12), 256: (64, 8)}
# 격자: 유리판 (왼쪽, 위, 폭, 모서리 반지름)
TILE = {16: (0, 0, 16, 4), 20: (1, 1, 18, 4.5), 24: (1, 1, 22, 5.5), 32: (1, 1, 30, 7), 48: (2, 2, 44, 10.5), 64: (3, 2.5, 58, 14)}
# 격자: 파형 (가운데 y, 막대 수, 막대 폭, 틈, 가장 높은 막대)
WAVE = {20: (6, 7, 1, 1, 5), 24: (7, 9, 1, 1, 7), 32: (10, 11, 1, 1, 11), 48: (17.8, 15, 1, 1, 15), 64: (23.4, 18, 1.5, 0.95, 21)}
# 격자: 픽셀 글자 (위쪽 y, 높이)
PIXEL_TEXT = {16: (5, 5), 20: (10, 6), 24: (12, 7)}
# 격자: 글꼴 글자 (기준선 y, 대문자 높이, 최대 폭)
FONT_TEXT = {32: (26, 9, 26), 48: (38.5, 12, 36), 64: (49.8, 14.5, 45)}
# 격자: 앱 아이콘의 재생 모양 막대 (막대 수, 폭, 틈, 가장 높은 막대)
PLAY = {16: (4, 2, 1, 10), 20: (4, 2, 1, 12), 24: (5, 2, 1, 14), 32: (5, 2, 2, 18), 48: (6, 3, 2, 26), 64: (6, 3.8, 2.6, 33)}

WAVE_SHAPE = [.10, .22, .14, .42, .30, .62, .36, .80, .46, 1, .58, .74, .34, .50, .26, .34, .16, .10]
PLAY_SHAPE = [1, .86, .7, .54, .38, .2]

# 작은 크기용 글자. 한 줄이 가로 한 행
GLYPHS = {
    "M": "10001 11011 10101 10001 10001", "P": "110 101 110 100 100", "3": "111 001 011 001 111",
    "F": "111 100 110 100 100", "L": "10 10 10 10 11", "A": "010 101 111 101 101", "C": "011 100 100 100 011",
    "O": "111 101 101 101 111", "G": "0111 1000 1011 1001 0111", "U": "101 101 101 101 111",
    "S": "111 100 111 001 111", "W": "10001 10001 10101 11011 10001", "V": "101 101 101 101 010",
    "4": "101 101 111 001 001",
    "m": "101 111 111 101 101", "p": "11 11 11 10 10",      # 16px에 다 들어가게 좁힌 M, P
}
NARROW = {"WMA": "WmA", "OPUS": "OpUS"}
GLYPH_ROWS = {5: [0, 1, 2, 3, 4], 6: [0, 1, 1, 2, 3, 4], 7: [0, 0, 1, 2, 3, 3, 4]}


def rgb(h):
    return np.array([h >> 16 & 255, h >> 8 & 255, h & 255], "f4") / 255


def mix(a, b, t):
    return a + (b - a) * t


WHITE = rgb(0xFFFFFF)
DUSK = (rgb(0x6F93BE), rgb(0x8B86A6), rgb(0x2B3852))     # 노을 하늘의 위, 가운데, 아래


class Canvas:
    """크게 그려 줄이는 화면. 모양은 0~1 배열이고, put으로 색을 입혀 쌓는다."""

    def __init__(self, grid, scale):
        self.g, self.k, self.n = grid, scale, grid * scale
        a = (np.arange(self.n, dtype="f4") + .5) / scale
        self.x, self.y = np.meshgrid(a, a)
        self.p = np.zeros((self.n, self.n, 4), "f4")     # 불투명도를 곱해 둔 색

    def distance(self, x, y, w, h, r):
        """둥근 사각형 테두리까지의 거리. 안쪽이 음수."""
        r = min(r, w / 2, h / 2)
        qx, qy = np.abs(self.x - x - w / 2) - w / 2 + r, np.abs(self.y - y - h / 2) - h / 2 + r
        return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r

    def fill(self, d):
        return np.clip(.5 - d * self.k, 0, 1)

    def line(self, d, at, w):
        """테두리에서 at만큼 안쪽에 있는 굵기 w의 선."""
        return np.clip(.5 - (np.abs(d + at) - w / 2) * self.k, 0, 1)

    def blur(self, m, r):
        im = Image.fromarray((np.clip(m, 0, 1) * 255).astype("u1"))
        f = max(1, int(r * self.k / 6))
        im = im.reduce(f).filter(ImageFilter.GaussianBlur(r * self.k / f))
        return np.asarray(im.resize((self.n, self.n), Image.BICUBIC), "f4") / 255

    def put(self, m, color, a=1.):
        m = (m * a)[..., None]
        self.p = np.concatenate([np.broadcast_to(color, (self.n, self.n, 3)) * m, m], -1) + self.p * (1 - m)

    def image(self, size):
        f = self.n // size
        q = self.p.reshape(size, f, size, f, 4).mean((1, 3))
        q[..., :3] /= np.maximum(q[..., 3:], 1e-6)
        return Image.fromarray((np.clip(q, 0, 1) * 255 + .5).astype("u1"), "RGBA")


# ---------------------------------------------------------------- 유리판

def glass(c, d, tile, lo, hi, tint, alpha, deep_color):
    x, y, w, _ = tile
    cx, unit, m = x + w / 2, c.g / 64, c.fill(d)
    if c.g >= 48:
        c.put(np.roll(c.blur(m, 1.5), int(.9 * c.k), 0) * (1 - m), rgb(0x050A18), .30)      # 판 밖에만 지는 그림자

    top, mid, bottom = (mix(q, mix(lo, hi, t), tint) for q, t in zip(DUSK, (.55, .6, 0)))
    if tint > .5:
        bottom = bottom * .78
    t = (c.y - y) / w
    color = np.stack([np.interp(t, [0, .5, 1], [top[i], mid[i], bottom[i]]) for i in range(3)], -1)
    c.put(m * np.interp(t, [0, .5, 1], [alpha * .80, alpha * .92, min(1, alpha * 1.12)]), color)
    sun = np.exp(-(((c.x - cx) / (w * .52)) ** 2 + ((c.y - y - w * .62) / (w * .26)) ** 2))
    c.put(m * sun, mix(lo, hi, .45), .62)

    if c.g >= 32:       # 두꺼운 유리의 안쪽 벽
        c.put(m * np.exp(-(d / (3.4 * unit)) ** 2), mix(lo, rgb(0x1B2740), .55), .42)
        c.put(m * np.exp(-((d + 4.6 * unit) / (1.1 * unit)) ** 2), WHITE, .20)
    shine = np.clip(1 - np.hypot((c.x - cx + w * .25) / (w * .8), (c.y - y + w * .08) / (w * .46)), 0, 1)
    c.put(m * shine, WHITE, .42)

    # 글자 자리를 가라앉혀 흰 배경에서도 읽히게 한다
    c.put(m * np.clip((c.y - y - w * (.34 if c.g >= 32 else .1)) / (w * .42), 0, 1), deep_color, .46)


def rim(c, d, lo, hi):
    """빛이 군데군데 끊기며 반짝이는 테두리."""
    turn = (np.arctan2(c.x - c.g / 2, c.g / 2 - c.y) / (2 * np.pi)) % 1      # 위에서 시계 방향으로 0~1

    def spot(at, w):
        return np.exp(-((np.abs((turn - at + .5) % 1 - .5)) / w) ** 2)

    hot = np.clip(.55 * spot(.875, .11) + .75 * spot(.36, .09) + .4 * spot(.12, .03) + .35 * spot(.62, .03), 0, 1)
    if c.g < 32:
        edge = c.line(d, .5, 1)
        c.put(edge, mix(lo, rgb(0x24304A), .45), .55)
        c.put(edge, WHITE, .30 + .55 * hot)
        return
    unit, outer = c.g / 64, .45 if c.g < 48 else .3
    c.put(c.line(d, outer / 2, outer), mix(lo, rgb(0x1A2438), .6), .75)      # 흰 배경에서도 윤곽이 남게
    w = max(1.15 * unit, .8) if c.g >= 48 else .9
    edge = c.line(d, outer + w / 2, w)
    c.put(edge, mix(rgb(0xA9C6FF), WHITE, .35), .42 + .58 * hot)
    if c.g >= 48:
        c.put(edge * spot(.27, .035), rgb(0xFFC9A6), .95)
        c.put(edge * spot(.56, .03), mix(lo, hi, .5), .95)
        c.put(edge * (spot(.06, .012) + spot(.69, .016) + spot(.44, .012)), rgb(0x22304C), .7)
        c.put(c.line(d, 3.3 * unit, .55 * unit), WHITE, .16 + .6 * hot)


# ---------------------------------------------------------------- 막대와 글자

def sample(shape, n):
    return np.interp(np.linspace(0, len(shape) - 1, n), range(len(shape)), shape)


def color_at(stops, t):
    return np.array([np.interp(t, [0, .35, .52, .78, 1], [s[i] for s in stops]) for i in range(3)], "f4")


def bars(c, cy, n, w, gap, heights, stops, radius, glows):
    """가운데 줄에서 위아래로 뻗는 막대. 64 미만의 격자에서는 픽셀에 맞춘다."""
    snap = c.g < 64
    x0 = c.g / 2 - (n * w + (n - 1) * gap) / 2
    if snap:
        x0 = int(x0)
    shapes = []
    for i, h in enumerate(heights):
        top = int(cy) - h // 2 if snap else cy - h / 2
        shapes.append(c.fill(c.distance(x0 + i * (w + gap), top, w, h, radius)))
    for color, r, a in glows:
        c.put(c.blur(np.maximum.reduce(shapes), r), color, a)
    for i, m in enumerate(shapes):
        c.put(m, color_at(stops, i / (n - 1)))


def wave(c, lo, hi):
    cy, n, w, gap, tallest = WAVE[c.g]
    heights = sample(WAVE_SHAPE, n) * tallest
    if c.g < 64:
        heights = [max(1, int(h) // 2 * 2 + 1) for h in heights]
        heights = [min(h, tallest) for h in heights]
    else:
        heights = np.maximum(heights, w)
    side, near = mix(lo, hi, .35), mix(hi, WHITE, .45)
    glow = [(lo, 1.6 * c.g / 64 + .3, {32: .5, 48: .8, 64: .9}[c.g])] if c.g >= 32 else []
    bars(c, cy, n, w, gap, heights, [side, near, WHITE, near, side], w / 2 if c.g == 64 else 0, glow)


def play(c):
    n, w, gap, tallest = PLAY[c.g]
    heights = sample(PLAY_SHAPE, n) * tallest
    if c.g < 64:
        heights = [max(2, round(h / 2) * 2) for h in heights]
    unit = c.g / 64
    _, y, size, _ = TILE[c.g]
    bars(c, y + size / 2, n, w, gap, heights, [rgb(v) for v in APP_WAVE], w * .45 if c.g >= 32 else .4,
         [(rgb(0x1C2A4A), 1.6 * unit + .3, .75), (rgb(0xCFE0FF), unit, .35)])


def pixel_text(c, text, top, height):
    if c.g == 16:
        text = NARROW.get(text, text)
    rows = [GLYPHS[ch].split() for ch in text]
    x = int((c.g - sum(len(r[0]) for r in rows) - len(rows) + 1) / 2 + .5)
    m, k = np.zeros((c.n, c.n), "f4"), c.k
    for r in rows:
        for j, i in enumerate(GLYPH_ROWS[height]):
            for u, bit in enumerate(r[i]):
                if bit == "1":
                    m[(top + j) * k:(top + j + 1) * k, (x + u) * k:(x + u + 1) * k] = 1
        x += len(r[0]) + 1
    return m


def font_text(c, text, base, cap, widest):
    """대문자 높이를 cap에 맞추고, 넘치면 폭만 줄인다."""
    font = ImageFont.truetype("bahnschrift.ttf", 400)
    font.set_variation_by_axes([600, 80 if len(text) > 3 else 94])
    im = Image.new("L", (2600, 700))
    ImageDraw.Draw(im).text((60, 520), text, font=font, fill=255, anchor="ls")
    left, _, right, _ = im.getbbox()
    full = -font.getbbox("H", anchor="ls")[1]
    sy = cap * c.k / full
    w = round(min((right - left) * sy, widest * c.k))
    top, bottom = 520 - full - 12, 532
    im = im.crop((left, top, right, bottom)).resize((w, round((bottom - top) * sy)), Image.LANCZOS)
    out = Image.new("L", (c.n, c.n))
    out.paste(im, (round((c.n - w) / 2), round(base * c.k - (520 - top) * sy)))
    return np.asarray(out, "f4") / 255


def label(c, text, lo):
    dark = mix(lo, rgb(0x101A30), .72)
    if c.g in PIXEL_TEXT:
        m = pixel_text(c, text, *PIXEL_TEXT[c.g])
        c.put(np.roll(m, c.k, 0), dark, .55)
        c.put(c.blur(m, .6), dark, .5)
    else:
        m = font_text(c, text, *FONT_TEXT[c.g])
        c.put(c.blur(m, 1.9 * c.g / 64 + .2), dark, .75)
        c.put(c.blur(m, .4), dark, .35)
    c.put(m, WHITE)


def make(name, size):
    c = Canvas(*GRID[size])
    lo, hi = map(rgb, COLORS[name])
    x, y, w, r = tile = TILE[c.g]
    d = c.distance(x, y, w, w, r)
    app = name == APP
    # 작은 크기는 덜 비치게 해서 모양이 남게 한다
    glass(c, d, tile, lo, hi, .18 if app else .80, .66 if c.g >= 32 else .82, mix(lo, rgb(0x14203C), .8 if app else .62))
    if app:
        play(c)
    else:
        if c.g in WAVE:
            wave(c, lo, hi)
        label(c, name.upper(), lo)
    rim(c, d, lo, hi)
    return c.image(size)


# ---------------------------------------------------------------- 파일

def save_ico(path, images):
    """256은 PNG로, 나머지는 어디서나 읽히는 32비트 비트맵으로 담는다."""
    blobs = []
    for im in images:
        n = im.width
        if n >= 256:
            buf = io.BytesIO()
            im.save(buf, "PNG", optimize=True)
            blobs.append(buf.getvalue())
            continue
        px = np.asarray(im)[::-1]
        mask = np.packbits(px[..., 3] == 0, axis=1)
        mask = np.pad(mask, ((0, 0), (0, -mask.shape[1] % 4)))
        head = struct.pack("<IiiHHIIiiII", 40, n, n * 2, 1, 32, 0, n * n * 4 + mask.size, 0, 0, 0, 0)
        blobs.append(head + px[..., [2, 1, 0, 3]].tobytes() + mask.tobytes())
    at = 6 + 16 * len(images)
    out = struct.pack("<HHH", 0, 1, len(images))
    for im, blob in zip(images, blobs):
        out += struct.pack("<BBBBHHII", im.width % 256, im.height % 256, 0, 0, 1, 32, len(blob), at)
        at += len(blob)
    path.write_bytes(out + b"".join(blobs))


def preview(folder, path):
    """저장된 .ico를 다시 읽어 밝은 배경과 어두운 배경에 실제 크기로 늘어놓는다."""
    names = list(COLORS)
    sheet = Image.new("RGB", (1480, 1010), (255, 255, 255))
    sheet.paste((25, 25, 25), (0, 505, 1480, 1010))
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype("malgun.ttf", 13)
    for half, ink in ((0, (40, 40, 40)), (505, (235, 235, 235))):
        for row, name in enumerate(names):
            x, y = 24 + row % 5 * 172, half + 14 + row // 5 * 180
            ico = Image.open(folder / f"{name}.ico")
            big = ico.ico.getimage((256, 256)).resize((156, 156), Image.LANCZOS)
            sheet.paste(big, (x, y), big)
            y = half + 24 + row * 24
            im = ico.ico.getimage((16, 16))
            sheet.paste(im, (900, y), im)
            draw.text((924, y - 1), "CMP" if name == APP else f"노래 제목.{name}", font=font, fill=ink)
            for i, n in enumerate((20, 24)):
                im = ico.ico.getimage((n, n))
                sheet.paste(im, (1050 + row * 46, half + 26 + i * 36), im)
            for n, x, y in ((32, 1050 + row * 46, 102), (48, 1046 + row % 5 * 84, 152 + row // 5 * 60), (64, 24 + row * 84, 400)):
                im = ico.ico.getimage((n, n))
                sheet.paste(im, (x, half + y), im)
            for i, n in enumerate((16, 24)):
                im = ico.ico.getimage((n, n)).resize((48, 48), 0)
                sheet.paste(im, (900 + row * 60, half + 330 + i * 70), im)
    sheet.save(path)


def job(key):
    return key, make(*key)


if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    with Pool(8) as pool:
        done = dict(pool.imap_unordered(job, [(n, s) for s in reversed(SIZES) for n in COLORS]))
    for name in COLORS:
        save_ico(out / f"{name}.ico", [done[name, s] for s in SIZES])
    if len(sys.argv) > 2:
        preview(out, sys.argv[2])
