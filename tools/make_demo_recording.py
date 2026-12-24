"""Draws up the head movement that is played with --no-camera (src/GimmeTen/Assets/demo-squats.csv).

    python tools/make_demo_recording.py

Someone sits at the computer, gets up, steps back, stands still for a moment and then squats at a steady pace.
The numbers are invented, not recorded from a person.
"""
import math
import random
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "src" / "GimmeTen" / "Assets" / "demo-squats.csv"
FPS, WIDTH, HEIGHT = 15, 1280, 720
FACE = 84                      # pixels, about 2 m from a laptop camera
SQUATS, PERIOD = 20, 3.0       # as many as anyone can choose in the settings
FIRST = 7.0

rnd = random.Random(7)


def ease(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def sample(t):
    away = ease((t - 2.2) / 2.2)                    # 0 = at the desk, 1 = two metres back
    size = FACE * (2.6 - 1.6 * away)
    x = 640 + 46 * math.sin(t * 0.7) * away
    y = 420 - 205 * away
    k = (t - FIRST) / PERIOD
    if 0 <= k < SQUATS:
        depth = 2.05 + 0.15 * math.sin(int(k) * 2.1)
        y += FACE * depth * (1 - math.cos(2 * math.pi * (k % 1))) / 2
    size *= 1 + rnd.uniform(-0.03, 0.03)
    return x + rnd.uniform(-2, 2), y + rnd.uniform(-2, 2), size


lines = ["# squats: %d" % SQUATS, "# note: invented, see tools/make_demo_recording.py",
         "seconds,face_x,face_y,face_width,face_height,frame_width,frame_height"]
for i in range(int((FIRST + SQUATS * PERIOD + 3) * FPS)):
    t = i / FPS
    x, y, s = sample(t)
    # turning around while stepping back: the camera sees no face for a moment
    face = ",,," if 2.6 < t < 3.4 or rnd.random() < 0.03 else "%.1f,%.1f,%.1f,%.1f" % (x - s / 2, y - s / 2, s, s)
    lines.append("%.3f,%s,%d,%d" % (t, face, WIDTH, HEIGHT))
OUT.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")
print(OUT, len(lines) - 3, "frames")
