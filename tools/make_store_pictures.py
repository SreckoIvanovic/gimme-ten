"""Makes the pictures for the Microsoft Store, store/screenshots and store/Tile.png, out of the pictures that a test draws.

    $env:GIMMETEN_PICTURES = "$env:TEMP\\store"; dotnet test -c Release --filter StorePictureTests
    python tools/make_store_pictures.py "$env:TEMP\\store"        (needs Pillow)
"""
import sys
from pathlib import Path

from PIL import Image

store = Path(__file__).resolve().parent.parent / "store"
out = store / "screenshots"
out.mkdir(exist_ok=True)
for path in sorted(Path(sys.argv[1]).glob("store-*.png")):
    file = out / (path.name.removeprefix("store-"))
    Image.open(path).convert("RGB").save(file, optimize=True)
    print(f"{file}: {file.stat().st_size / 1e3:.0f} KB")
Image.open(store / "Logo.png").resize((300, 300), Image.LANCZOS).save(store / "Tile.png", optimize=True)
