"""Draws the app icon: src/GimmeTen/Assets/GimmeTen.ico and GimmeTen.png, and a large one for the Store, store/Logo.png.

    python tools/make_icon.py        (needs Pillow, and Windows for the font)

A blind with a ten of light behind it. Up to 48 pixels every slat is a whole number of pixels high, so that even the
smallest icon is sharp.
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "src" / "GimmeTen" / "Assets"
FONT = "C:/Windows/Fonts/bahnschrift.ttf"

SLAT_TOP, SLAT_BOTTOM, EDGE = (45, 64, 71), (30, 44, 50), (66, 88, 96)
RAIL_TOP, RAIL_BOTTOM = (92, 118, 126), (66, 88, 96)
LIGHT_TOP, LIGHT_BOTTOM = (255, 243, 214), (255, 188, 118)

# Icon size: pixels from slat to slat, how many of them let light through, how high the ten is in slats, pixels for the rail.
SIZES = {16: (3, 2, 4, 2), 20: (3, 2, 5, 2), 24: (4, 3, 5, 2), 32: (4, 3, 6, 4), 40: (5, 3, 6, 4), 48: (6, 4, 6, 5)}
BIG = 1024, (128, 84, 6, 108)  # drawn once and scaled down


def fade(size, top, bottom):
    column = Image.new("RGB", (1, size[1]))
    for y in range(size[1]):
        part = y / max(1, size[1] - 1)
        column.putpixel((0, y), tuple(round(a + (b - a) * part) for a, b in zip(top, bottom)))
    return column.resize(size)


def ten(width, height):
    """The digits as a mask that fills the whole rectangle."""
    font = ImageFont.truetype(FONT, 600)
    font.set_variation_by_name("Bold")
    mask = Image.new("L", (1600, 1000))
    ImageDraw.Draw(mask).text((100, 100), "10", font=font, fill=255)
    return mask.crop(mask.getbbox()).resize((width, height), Image.Resampling.BOX)


def draw(size, pitch, lit, rows, rail):
    floor, high = size - rail, pitch * rows
    wide = min(size - 2, round(high * 1.07))
    left, top, line = (size - wide) // 2, floor - high, pitch // 40

    img = Image.new("RGB", (size, size))
    light, digits = Image.new("L", (size, size)), ten(wide, high)
    for y in range(floor - pitch, -pitch, -pitch):
        img.paste(fade((size, pitch), SLAT_TOP, SLAT_BOTTOM), (0, y))
        img.paste(EDGE, (0, y, size, y + line))
        if y >= top:
            stripe = (0, y - top + pitch - lit, wide, y - top + pitch)
            light.paste(digits.crop(stripe), (left, y + pitch - lit))
    shine = Image.new("RGB", (size, size), LIGHT_TOP)
    shine.paste(fade((size, high), LIGHT_TOP, LIGHT_BOTTOM), (0, top))
    if line:
        img.paste(shine, (0, 0), light.filter(ImageFilter.GaussianBlur(size / 22)).point(lambda v: v * 0.45))
    img.paste(shine, (0, 0), light)
    img.paste(fade((size, rail), RAIL_TOP, RAIL_BOTTOM), (0, floor))

    corners = Image.new("L", (size * 4, size * 4))
    ImageDraw.Draw(corners).rounded_rectangle([0, 0, size * 4 - 1, size * 4 - 1], radius=size * 0.72, fill=255)
    out = Image.new("RGBA", (size, size))
    out.paste(img, (0, 0), corners.resize((size, size), Image.Resampling.LANCZOS))
    return out


def icon(size):
    if size in SIZES:
        return draw(size, *SIZES[size])
    inner = round(size * 0.94)  # Windows leaves some air around big icons too
    out = Image.new("RGBA", (size, size))
    out.paste(draw(BIG[0], *BIG[1]).resize((inner, inner), Image.Resampling.LANCZOS), ((size - inner) // 2, (size - inner) // 2))
    return out


if __name__ == "__main__":
    sizes = [*SIZES, 64, 128, 256]
    images = [icon(n) for n in sizes]
    images[-1].save(ASSETS / "GimmeTen.png")
    images[-1].save(ASSETS / "GimmeTen.ico", sizes=[(n, n) for n in sizes], append_images=images[:-1])
    icon(BIG[0]).save(ROOT / "store" / "Logo.png", optimize=True)
    print("saved", ", ".join(map(str, [*sizes, BIG[0]])))
