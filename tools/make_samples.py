"""Makes the samples of the themes in the README, docs/screenshots/themes, out of the pictures that a test draws.

    $env:GIMMETEN_PICTURES = "$env:TEMP\\samples"; dotnet test -c Release --filter A_sample
    python tools/make_samples.py "$env:TEMP\\samples"        (needs Pillow)
"""
import sys
from pathlib import Path

from PIL import Image

out = Path(__file__).resolve().parent.parent / "docs" / "screenshots" / "themes"
out.mkdir(parents=True, exist_ok=True)
for path in sorted(Path(sys.argv[1]).glob("sample-*.png")):
    name = path.stem.removeprefix("sample-").lower()
    if name.endswith("-real"):  # the same again, for the test
        continue
    file = out / f"{name}.webp"
    Image.open(path).convert("RGB").save(file, quality=90, method=6)
    print(f"{file}: {file.stat().st_size / 1e3:.0f} KB")
