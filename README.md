<p align="center">
  <img src="src/GimmeTen/Assets/GimmeTen.png" width="96" alt="Gimme Ten icon">
</p>

<h1 align="center">Gimme Ten</h1>

<p align="center">
  A Windows app that covers your screen every 45 minutes and only lets go after ten squats.
</p>

<p align="center">
  <a href="https://github.com/SreckoIvanovic/gimme-ten/actions/workflows/ci.yml"><img src="https://github.com/SreckoIvanovic/gimme-ten/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI status"></a>
</p>

<p align="center">
  <img src="docs/screenshots/break.webp" alt="A blind comes down over the desktop. Somebody steps back and does three squats, and a number made of daylight squats along on the bottom rail. Then the blind goes up again." width="800">
  <br><sub>A short break with three squats, drawn by the app itself. The desktop and the person are stand-ins.</sub>
</p>

---

Reminders to stand up are easy to click away. Gimme Ten uses your camera to see whether you actually stood up: the screen
comes down like a blind, you do ten squats, and it goes back up.

## Download

**[Get Gimme Ten from the Microsoft Store](https://apps.microsoft.com/detail/9MWLZSPQSG1D)**: the easiest way. It installs and updates
automatically, with no SmartScreen warning.

Or **[download GimmeTen.exe](https://github.com/SreckoIvanovic/gimme-ten/releases/latest)** for Windows 10 (19041+) or Windows 11, x64. It is a
single file of about 170 MB with everything in it, so nothing else has to be installed. Put it where it can stay, and run it.

The app is not code-signed, so Windows may say *"Windows protected your PC"*. Click **More info**, then **Run anyway**. The file was built
by GitHub from the code in this repository, and `gh attestation verify GimmeTen.exe -R SreckoIvanovic/gimme-ten` checks that.

Or install it with [winget](https://learn.microsoft.com/windows/package-manager/winget/), which is part of Windows. Then open a new terminal and
start it with `gimmeten`:

```powershell
winget install SreckoIvanovic.GimmeTen
```

Or with [Scoop](https://scoop.sh):

```powershell
scoop bucket add sreckoivanovic https://github.com/SreckoIvanovic/scoop-bucket
scoop install gimme-ten
```

The app never goes online, so it doesn't look for updates either. The Microsoft Store brings a new version by itself. Without the Store,
quit the app, then replace the file or run `winget upgrade SreckoIvanovic.GimmeTen` or `scoop update gimme-ten`.

## Features

- **Counts for real.** The camera follows your head. Half squats, leaning towards the screen and sitting down don't count.
- **Never out of the blue.** A small card announces every break 30 seconds ahead, with "Start now" and "In 5 minutes" (once per break).
- **Waits while you're busy.** During calls, films, games and presentations it holds the break back until a minute after you're done.
  The menu says which program it is waiting for. Some never let go of the microphone, so you can tell it not to wait for one again.
- **Knows when you were away.** Five minutes without mouse and keyboard, or with the screen locked or off, is a break already. Watching
  a film or a lecture without touching anything is not: the break then comes with your next touch.
- **Leaves an empty room alone.** Before every break it waits until you touch the mouse or the keyboard. If you got up just then, the
  camera goes off after a minute and a half. It never wakes a screen that is off.
- **Pauses what you watch.** If a video is playing when the cover comes down, it waits and goes on after the break. Music just goes on.
- **Always a way out.** Hold `Esc` for three seconds, in any situation. Nothing is locked: Alt+Tab and the Task Manager keep working.
- **Works without a camera too.** If there is none, or another app is using it, you do the squats on your honor. The
  number squats ahead of you at an easy pace.
- **Private.** The camera is on only during a break. Pictures are looked at on your computer, never saved, never sent: the app has
  no network code at all. If you don't want to see yourself, turn the picture off. The number squats along with you either way.
- **Made to be read from two metres.** One big number and a few words. It can also be used without a mouse and with a
  screen reader, and it follows the contrast themes and the text size of Windows.
- **Twelve themes.** Eight are blinds, each of another kind and with something else behind it. In the other four your squats do
  something else: they take a lift up, make the sun set and rise, pump up a balloon, or get you under low bridges on the roof of a train.

| Lift | Sun |
|:---:|:---:|
| <img src="docs/screenshots/scenes/lift.webp" width="370" alt="The doors of a lift close over the desktop. It goes down with the person and stops one floor higher after every squat. Each floor has another colour, and at the top the doors open."> | <img src="docs/screenshots/scenes/sun.webp" width="370" alt="A dark cliff and the sea. The sun, with the number on it, sinks into the water with every squat and rises again. The sky changes from day to night with it."> |
| **Balloon** | **Bridges** |
| <img src="docs/screenshots/scenes/balloon.webp" width="370" alt="An air pump and a red balloon with the number on it. Every squat pushes the handle down and makes the balloon bigger. After the last one it bursts."> | <img src="docs/screenshots/scenes/bridges.webp" width="370" alt="On the roof of a train through red rocks. Before every squat it waits at a low bridge that says which one is next, and drives under it when the person is down. It ends in a tunnel."> |

The blinds follow the day, all except the neon sign: the light behind the shutter is cold at night, nearly white at noon and orange in
the evening.

| Shutter | Lagoon | Riad | Neon |
|:---:|:---:|:---:|:---:|
| <img src="docs/screenshots/themes/shutter.webp" width="176" alt="Dark metal with the light of day behind it"> | <img src="docs/screenshots/themes/lagoon.webp" width="176" alt="Deep teal with round holes and water behind them"> | <img src="docs/screenshots/themes/riad.webp" width="176" alt="Deep blue with stars and a brass lantern behind them"> | <img src="docs/screenshots/themes/neon.webp" width="176" alt="Black lacquer with a neon sign across the street"> |
| **Shoji** | **Reed** | **Trellis** | **Blossom** |
| <img src="docs/screenshots/themes/shoji.webp" width="176" alt="Paper in a dark wooden frame"> | <img src="docs/screenshots/themes/reed.webp" width="176" alt="Pale reeds with a garden behind them"> | <img src="docs/screenshots/themes/trellis.webp" width="176" alt="A white lattice with the blue sky behind it"> | <img src="docs/screenshots/themes/blossom.webp" width="176" alt="Pale pink with holes like cherry blossoms"> |

You choose one of the twelve in the settings, and everything changes at once: the cover, the card, the windows and the menu.

| The card | Settings |
|:---:|:---:|
| ![The card that announces a break](docs/screenshots/card.png) | ![The settings. The last four weeks are at the top, the themes on the right](docs/screenshots/settings.png) |

## Usage

The app lives next to the clock. Its icon is a small window, and the blind in it comes down until the next break.

| Action | How |
|---|---|
| Start a break right away | Right-click the icon, **Start now** |
| Get out of a break | Hold `Esc` for three seconds, or hold the button at the bottom |
| Leave me alone for a while | Right-click the icon, **Pause for 1 hour** or **Pause until tomorrow** |
| Turn it off completely | Right-click the icon, **Quit and stay off**. It doesn't come back until you start it yourself |
| Settings | Click the icon, or start the app again |
| Something that breaks should never wait for | Right-click the icon while the break is waiting, **Never wait for this again** |

For the camera to see you, stand 1.5 to 2 metres away with your face towards the screen. One metre is enough too, if the screen is
tilted just right. The app tells you when to step back, which way to tilt the screen or to turn on a light, and when your squat fits
the picture. There is no need to wait for that: a squat you begin right after stepping back counts too.

You can set the time between breaks (25, 45, 60 or 90 minutes), the number of squats (5, 10, 15 or 20) and the theme. At the top of the
settings you see your last four weeks: a column for every day and a light for every ten squats. Point at a day, with the mouse or with
the arrow keys, to read what happened. The settings are stored in `%APPDATA%\GimmeTen\settings.json`, the number of breaks and squats per
day in `stats.json` next to it.

A squat wasn't counted? `log.txt` in the same folder says how deep each one was, how much bigger your face got (you lean forward), how
much room the picture had and how light it was. With `"RecordBreaks": true` in `settings.json` the app also keeps where your head was
during the last 20 breaks, as numbers. Such a file shows exactly what the counter saw, so it helps a lot in an
[issue](https://github.com/SreckoIvanovic/gimme-ten/issues).

## How it works

- **WPF on .NET 10**, without any NuGet packages in the app.
- **Finding the head:** `Windows.Media.FaceAnalysis.FaceDetector`, which is part of Windows, looks at up to 15 pictures a second. A head that
  moves fast in little light is only a smear, and one far away is too small for it. So when there is no face, the
  [finder](src/GimmeTen/Camera/FaceFinder.cs) looks a second time: from closer up, where the head was, with some of the smear taken back.
  [Tests](tests/GimmeTen.Tests/SquatPictureTests.cs) make a portrait squat in a made-up dark room and count along.
- **Counting:** [`SquatCounter`](src/GimmeTen/Core/SquatCounter.cs) measures in face heights, so the same numbers work near and far. You stand
  still, it remembers where your head is; the head goes down by more than 1.4 face heights and comes back up: that's one. A head also gets
  lower in the picture when you step back or lean towards the screen. But then the face shrinks or grows more than it does in a squat, so
  that doesn't count. If you begin without standing still first, it looks back over the last seconds as soon as it knows where you stand,
  so nothing is lost. [Tests](tests/GimmeTen.Tests/WalkTests.cs) let a thousand invented people at a time walk around in front of a
  camera, once on a desk and once on top of a monitor.
- **More than one face:** the [picker](src/GimmeTen/Core/FacePicker.cs) follows all of them and counts for the one who does the squats, not for
  someone on the sofa or a portrait on the wall.
- **The blind:** [`Blind`](src/GimmeTen/UI/Blind.cs) repeats one small picture with holes in it. Behind it lies the [light](src/GimmeTen/Core/SlotLight.cs), a
  picture with only a pixel or a few for every hole. From one frame to the next, that is all that changes.
- **The themes of the blind:** each is a few [colours](src/GimmeTen/Core/Themes.cs) and a [shape for the holes](src/GimmeTen/Core/Weave.cs). [Tests](tests/GimmeTen.Tests/ThemeTests.cs)
  measure whether the letters have enough contrast at every time of the day, and whether the number still stands out when the holes blur
  into each other, as they do from afar.
- **The other four themes:** each is a [scene](src/GimmeTen/UI/SceneView.cs) made of flat shapes and drawn anew for every frame. All it is told is how
  many squats are done and how deep you are in the next one. [Tests](tests/GimmeTen.Tests/SceneTests.cs) look at every point behind the words, to be sure
  that nothing in the picture makes them hard to read.
- **The schedule:** [`BreakScheduler`](src/GimmeTen/Core/BreakScheduler.cs) knows nothing about Windows. Once a second it is told what is going on and
  answers what to do, so hours of work are tested in milliseconds.
- **Calls:** it asks Windows which programs are using the microphone ([audio sessions](src/GimmeTen/Services/AudioSessions.cs)) or the camera
  ([sensor activity](src/GimmeTen/Services/CameraWatch.cs)) at the moment. It opens neither of them for that.
- **Videos:** a player or a browser doesn't let the screen turn off while there is sound. That is how the app knows that you are watching
  and not away. [Pausing](src/GimmeTen/Services/Videos.cs) works like with the media keys: Windows passes it on to every player that
  listens to them.
- **The keyboard:** the cover takes it within a fraction of a second, so what you were typing doesn't end up in the app underneath.
- **If something goes wrong:** the break ends at once, and the cover goes away. If the app hangs, a watchdog on its own thread closes it after
  ten seconds, and the cover with it. Then the app starts again, but if it hangs once more, it stays closed. No break takes longer than
  five minutes. As long as the screen is covered, the app goes before other programs, so it isn't stuck on a computer that is busy.

## Build from source

Requirements: Windows 10 (19041+) or Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/SreckoIvanovic/gimme-ten.git
cd gimme-ten
.\Install.cmd
```

`Install.cmd` builds a single self-contained `GimmeTen.exe`, installs it to `%LOCALAPPDATA%\Programs\GimmeTen` (no admin rights needed), adds a
Start menu shortcut and an entry in **Settings > Apps > Installed apps**, and starts it. Run it again to update.

To try it without installing:

| Command | What it does |
|---|---|
| `dotnet run --project src/GimmeTen -c Release -- --demo` | One break after 5 seconds, three squats, gone after 90 seconds at the latest |
| `dotnet run --project src/GimmeTen -c Release -- --demo --no-camera` | The same with recorded squats, the camera stays off |
| `dotnet run --project src/GimmeTen -c Release -- --camera-check` | A window that shows what the counter sees and records it, as numbers only |

To run the tests (they never turn on the camera):

```powershell
dotnet test
```

They also draw every state of a break on screens from 800x600 to 4K, all themes, contrast themes and larger text. To look at the pictures,
set `GIMMETEN_PICTURES` to a folder first. A few of them run whole breaks in the app itself, on a desktop that Windows doesn't show, so
your screen stays free.

After every push GitHub also tries the finished app on two versions of Windows: a day with its breaks, an empty room and a dark screen, the
ways out of a break with real keys and clicks, installing, updating and removing it, the package for the Microsoft Store, and a screen that
gets another size, scaling or other colours in the middle of a break. Most of the [scripts](tools) for that take over the whole computer, so they refuse to run anywhere else.

## Known limits

- **One person, one camera.** So far the counting was only tried by one person on one laptop: ten out of ten from 1, 1.5 and 2 metres at
  night with the lights on, and three out of three by day. If it counts wrong for you, please open an
  [issue](https://github.com/SreckoIvanovic/gimme-ten/issues).
- **Dark rooms.** A head that moves fast in little light is only a smear. The app looks a second time and asks you to turn on a light, but a
  squat can still get lost. That second look was tuned with a photo in made-up light.
- **Very small rooms.** At one metre the screen has to be tilted just right, and a deep squat can still leave the picture.
- **Deep bows.** Bending far down towards the screen can count as a squat, above all with a camera on top of a monitor.
- **The themes from two metres.** Real squats in front of the camera were done with Shutter, Lift and Blossom. The other nine were measured,
  and tried with recorded squats.
- **Several screens.** The cover is made for them, also with different scaling. So far it was only tried on one that was cut in two.

Planned: more exercises and more languages.

## Not medical advice

If something hurts, skip the break.

## License

[MIT](LICENSE) © 2026 Srecko Ivanovic
