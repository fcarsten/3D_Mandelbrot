"""Draws the icon of the program: the dragonfly from above, over the Mandelbrot set as a lake. Needs numpy and Pillow.

python icon.py <folder for icon.png and icon.ico>"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N = 1024
y, x = np.mgrid[0:N, 0:N] / N
# The set lies on its side, its main bay upwards, a little larger than the picture.
c = (-1.95 + 2.55 * (1 - y)) + 1j * (2.55 * (x - 0.5))
z, nu = np.zeros_like(c), np.full(c.shape, 200.0)
for i in range(200):
    live = np.abs(z) < 50
    z[live] = z[live] ** 2 + c[live]
    out = live & (np.abs(z) >= 50)
    nu[out] = i + 1 - np.log2(np.log(np.abs(z[out])) / np.log(50))
inside = nu >= 200
t = np.clip((nu - 1) / 14, 0, 1)[..., None] ** 0.6
stops = [(0.0, (38, 92, 58)), (0.35, (92, 148, 66)), (0.7, (214, 200, 138)), (1.0, (120, 226, 214))]
land = np.stack([np.interp(t[..., 0], [s[0] for s in stops], [s[1][k] for s in stops]) for k in range(3)], -1)
land[inside] = np.array((14, 62, 104)) + np.array((10, 40, 50)) * (1 - y[inside])[:, None]
image = Image.fromarray(land.astype("uint8")).convert("RGBA")


def dragonfly():
    layer = Image.new("RGBA", (N, N))
    d = ImageDraw.Draw(layer)
    for side in (-1, 1):
        for angle, length, width in ((12, 440, 132), (-24, 400, 150)):
            wing = Image.new("RGBA", (N, N))
            w = ImageDraw.Draw(wing)
            box = (N / 2 + 20, 400 - width / 2, N / 2 + 20 + length, 400 + width / 2)
            w.ellipse(box, fill=(40, 200, 190, 235), outline=(184, 122, 58, 255), width=20)
            w.line((N / 2 + 40, 400, N / 2 + length, 400), fill=(235, 250, 245, 255), width=12)
            wing = wing.rotate(angle, Image.BICUBIC, center=(N / 2, 400))
            if side < 0:
                wing = wing.transpose(Image.FLIP_LEFT_RIGHT)
            layer.alpha_composite(wing)
    d.polygon([(N / 2 - 34, 430), (N / 2 + 34, 430), (N / 2 + 17, 850), (N / 2 - 17, 850)], fill=(246, 248, 250, 255))
    for k in range(5):
        d.line((N / 2 - 30, 540 + 62 * k, N / 2 + 30, 540 + 62 * k), fill=(184, 122, 58, 255), width=9)
    d.ellipse((N / 2 - 40, 820, N / 2 + 40, 940), fill=(60, 190, 80, 255))
    d.ellipse((N / 2 - 68, 290, N / 2 + 68, 510), fill=(250, 251, 252, 255))
    for side in (-1, 1):
        d.ellipse((N / 2 + side * 44 - 46, 205, N / 2 + side * 44 + 46, 309), fill=(255, 214, 110, 255), outline=(184, 122, 58, 255), width=10)
    return layer


fly = dragonfly()
shadow = Image.new("RGBA", (N, N), (5, 20, 35, 0))
shadow.putalpha(fly.getchannel("A").point(lambda a: a * 6 // 10))
image.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(16)), (22, 34))
image.alpha_composite(fly)
mask = Image.new("L", (N, N))
ImageDraw.Draw(mask).rounded_rectangle((8, 8, N - 8, N - 8), 190, fill=255)
image.putalpha(mask)
folder = Path(sys.argv[1])
image.resize((256, 256), Image.LANCZOS).save(folder / "icon.png")
sizes = [16, 24, 32, 48, 64, 128, 256]
images = [image.resize((s, s), Image.LANCZOS) for s in sizes]
images[-1].save(folder / "icon.ico", sizes=[(s, s) for s in sizes], append_images=images[:-1])
