"""Renders the AppKeys mark (assets/AppKeys.ico). Run: python assets/make_icon.py"""
from pathlib import Path
from PIL import Image, ImageDraw

START = (0x7C, 0x6C, 0xFF)
END = (0x38, 0xBD, 0xF8)
SIZES = [16, 24, 32, 48, 64, 256]
BASE = 1024
RADIUS = 0.3


def render(size):
    # Draw large and downscale for clean edges.
    gradient = Image.new("RGB", (BASE, BASE))
    px = gradient.load()
    for y in range(BASE):
        for x in range(BASE):
            t = (x + y) / (2 * (BASE - 1))
            px[x, y] = tuple(round(s + (e - s) * t) for s, e in zip(START, END))
    mask = Image.new("L", (BASE, BASE), 0)
    pad = BASE * 0.5 / 16
    ImageDraw.Draw(mask).rounded_rectangle(
        (pad, pad, BASE - pad, BASE - pad), radius=BASE * RADIUS, fill=255)
    gradient.putalpha(mask)
    return gradient.resize((size, size), Image.LANCZOS)


def main():
    out = Path(__file__).parent
    images = [render(s) for s in SIZES]
    images[-1].save(out / "AppKeys.ico", sizes=[(s, s) for s in SIZES], append_images=images[:-1])
    print("wrote", out / "AppKeys.ico")


main()
