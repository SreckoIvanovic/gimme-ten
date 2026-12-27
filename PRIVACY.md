# Gimme Ten privacy policy

*Last updated: December 26, 2026*

Gimme Ten runs entirely on your computer. It has no account, no ads, no analytics and no telemetry. It contains no network
code, so nothing it sees or stores is sent anywhere, and the developer does not receive any of your data.

## The camera

- The camera is on only during a break, and in the camera check window after you turn it on there.
- A break doesn't begin in an empty room or while the screen is off: it waits until somebody touches the mouse or the keyboard. If you got
  up just then and nobody is in the picture, the camera goes off after 90 seconds. If the screen is locked or goes off during a break, so
  does the camera.
- Each picture is used to find where your head is and, if you leave that on, to show you to yourself. Then it is thrown away.
  Pictures are never saved.
- The app doesn't recognize who you are. It only looks for the position and size of a face.

## What stays on your computer

These files are in `%APPDATA%\GimmeTen` (or, for a Microsoft Store version, in the app's own folder under `%LOCALAPPDATA%\Packages`):

- `settings.json`: your settings. If you tell the app never to wait for a program again, its name is in there too.
- `stats.json`: how many breaks and squats you did on which day.
- `log.txt`: a small diagnostic log, for example when a break started and how it ended, which program it had to wait for, when the
  screen went off, or that nobody was at the computer for five minutes, which is a break too.
  About the squats it says how deep they were and whether they were counted.
- `recordings`: only if you use the camera check window or write `"RecordBreaks": true` into `settings.json`. Numbers only: the time, and
  the position and size of the face.

## What it looks at to choose a good moment

- How long ago the mouse or keyboard was last used. Not what was typed.
- Whether an app is using the microphone or the camera at the moment. Windows answers that, nothing is opened for it. Not what is
  said or shown.
- Whether an app fills the screen, and whether the screen is locked or off.
- Whether an app keeps the screen on while there is sound, because then you may be watching a video. During a break the video is paused.
  The app doesn't look at what you watch or hear.

## Your choices

- Turn off camera access at any time in **Windows Settings > Privacy & security > Camera**. The app then leaves the squats to you, without checking.
- Uninstalling removes the app together with everything listed above.

## Contact

Questions or concerns: open an issue at <https://github.com/SreckoIvanovic/gimme-ten/issues>.
