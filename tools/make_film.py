"""Makes the film in the README, docs/screenshots/break.webp, out of the frames that a test draws.

    $env:GIMMETEN_PICTURES = "$env:TEMP\\film"; dotnet test -c Release --filter A_whole_break
    python tools/make_film.py "$env:TEMP\\film"        (needs Pillow)
"""
import sys
from pathlib import Path

from PIL import Image

PER_SECOND = 25  # as in FilmTests.cs
WIDTH = 960

out = Path(sys.argv[2]) if len(sys.argv) > 2 else Path(__file__).resolve().parent.parent / "docs" / "screenshots" / "break.webp"
width = int(sys.argv[3]) if len(sys.argv) > 3 else WIDTH
frames = []
for path in sorted(Path(sys.argv[1]).glob("movie-*.png")):
    picture = Image.open(path).convert("RGB")
    frames.append(picture.resize((width, round(picture.height * width / picture.width)), Image.LANCZOS))
frames[0].save(out, save_all=True, append_images=frames[1:], duration=1000 // PER_SECOND, loop=0, quality=72, method=4)
print(f"{out}: {len(frames)} frames, {out.stat().st_size / 1e6:.1f} MB")
