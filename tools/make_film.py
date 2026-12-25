"""Makes the films in the README out of the frames that a test draws: docs/screenshots/break.webp and scenes/*.webp next to it.

    $env:GIMMETEN_PICTURES = "$env:TEMP\\film"; dotnet test -c Release --filter A_whole_break
    python tools/make_film.py "$env:TEMP\\film"        (needs Pillow; another folder for the films may follow)
"""
import re
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

from PIL import Image

PER_SECOND = 25  # as in FilmTests.cs


def make(frames: list[Path], out: Path, width: int, quality: int) -> str:
    pictures = []
    for frame in frames:
        picture = Image.open(frame).convert("RGB")
        pictures.append(picture.resize((width, round(picture.height * width / picture.width)), Image.LANCZOS))
    out.parent.mkdir(parents=True, exist_ok=True)
    pictures[0].save(out, save_all=True, append_images=pictures[1:], duration=1000 // PER_SECOND, loop=0, quality=quality, method=4)
    return f"{out}: {len(pictures)} frames, {out.stat().st_size / 1e6:.1f} MB"


if __name__ == "__main__":
    folder = Path(sys.argv[2]) if len(sys.argv) > 2 else Path(__file__).resolve().parent.parent / "docs" / "screenshots"
    films: dict[str, list[Path]] = {}
    for path in sorted(Path(sys.argv[1]).glob("movie-*.png")):
        films.setdefault(re.fullmatch(r"movie-(?:(\w+)-)?\d+", path.stem)[1] or "", []).append(path)
    with ProcessPoolExecutor(6) as pool:
        # The scenes are smaller, and made of flat shapes that don't need much.
        jobs = [pool.submit(make, frames, folder / "scenes" / f"{scene.lower()}.webp", 480, 70) if scene else pool.submit(make, frames, folder / "break.webp", 960, 84)
                for scene, frames in films.items()]
        for job in jobs:
            print(job.result())
