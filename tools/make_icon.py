"""Draws the app icon: src/GimmeTen/Assets/GimmeTen.ico and GimmeTen.png.

    python tools/make_icon.py        (needs Pillow)

The figure from the break screen, at the bottom of a squat. Small sizes get thicker lines, so it stays readable.
"""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

ASSETS = Path(__file__).resolve().parent.parent / "src" / "GimmeTen" / "Assets"


def icon(size: int) -> Image.Image:
    s = size * 8                       # drawn big and scaled down for smooth edges
    k = s / 256
    # The blue to purple of NotchWin's icon, so the two look related.
    vertical = Image.linear_gradient("L")
    horizontal = vertical.transpose(Image.Transpose.ROTATE_90)
    slope = ImageChops.add(vertical, horizontal, scale=2.0).resize((s, s), Image.Resampling.BICUBIC)
    body = Image.composite(Image.new("RGB", (s, s), (52, 38, 128)), Image.new("RGB", (s, s), (82, 125, 232)), slope)
    mask = Image.new("L", (s, s), 0)
    edge = 10 if size > 32 else 2
    ImageDraw.Draw(mask).rounded_rectangle([edge * k, edge * k, (256 - edge) * k, (256 - edge) * k], radius=(52 if size > 32 else 44) * k, fill=255)
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    img.paste(body, (0, 0), mask)

    d = ImageDraw.Draw(img)
    thick = (17 if size > 48 else 20 if size > 24 else 25) * k
    white = (255, 255, 255)

    def line(*points):
        pts = [(x * k, y * k) for x, y in points]
        d.line(pts, fill=white, width=round(thick), joint="curve")
        for x, y in pts:
            d.ellipse([x - thick / 2, y - thick / 2, x + thick / 2, y + thick / 2], fill=white)

    line((92, 210), (70, 160), (128, 148), (186, 160), (164, 210))   # legs
    line((128, 104), (128, 148))                                     # back
    if size > 24:
        line((62, 118), (128, 106), (194, 118))                      # arms, stretched out for balance
    r = 25 if size > 24 else 30
    d.ellipse([(128 - r) * k, (64 - r) * k, (128 + r) * k, (64 + r) * k], fill=(30, 215, 96))
    return img.resize((size, size), Image.Resampling.LANCZOS)


sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
images = [icon(n) for n in sizes]
images[-1].save(ASSETS / "GimmeTen.png")
images[-1].save(ASSETS / "GimmeTen.ico", sizes=[(n, n) for n in sizes], append_images=images[:-1])
print("saved", ", ".join(map(str, sizes)))
