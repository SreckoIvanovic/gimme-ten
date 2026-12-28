# Microsoft Store listing (en-US)

What goes into Partner Center → the app → Submission → Store listings → English (United States).

## Description

Reminders to stand up are easy to click away. Gimme Ten checks whether you actually stood up.

Every 45 minutes your screen comes down like a blind. You step back and do ten squats, your camera counts them, and the blind goes up again.

• Counts for real: the camera follows your head. Half squats, leaning towards the screen and sitting down don't count.
• Never out of the blue: a small card announces every break 30 seconds ahead. Once per break you can put it off for five minutes.
• Waits while you're busy: during calls, films, games and presentations it holds the break back until you're done.
• Knows when you were away: five minutes away from the computer is a break already, and then the time starts over.
• Always a way out: hold Esc for three seconds, in any situation. Nothing is locked.
• Works without a camera too: then the number squats ahead of you, and you do them on your honor.
• Twelve themes: eight kinds of blinds, a lift, the sun at the sea, a balloon, and a train that goes under low bridges.
• Your last four weeks at a glance: a column for every day, a light for every ten squats.

YOUR CAMERA, YOUR COMPUTER
The camera is on only during a break. Pictures are looked at on your computer, never saved and never sent: the app has no network code at all. If you don't want to see yourself, turn the picture off.

GOOD TO KNOW
Stand 1.5 to 2 metres away, with your face towards the screen. The app tells you when to step back, how to tilt the screen or to turn on a light. You choose the time between breaks (25, 45, 60 or 90 minutes) and the number of squats (5, 10, 15 or 20).

Gimme Ten is free and open source, with no account, no ads and no tracking.

It is not medical advice. If something hurts, skip the break.

## What's new in this version

Leave it empty for the first version.

## Product features (one per line)

Covers the screen until you have done your squats
Counts them with the camera, on your computer
Pictures are never saved and never sent
Works without a camera too
Announces every break 30 seconds ahead
Waits for calls, films, games and presentations
Hold Esc for three seconds to get out at any time
Pauses a video during the break
Twelve themes, from a window blind to a balloon
Your last four weeks at a glance
Can be used without a mouse and with a screen reader
Follows the contrast themes and the text size of Windows

## Short description

Your screen comes down like a blind every 45 minutes and only goes up again after ten squats. The camera counts them on your computer: pictures are never saved and never sent. It works without a camera too.

## Search terms (max 7)

break reminder
squats
stand up
posture
exercise
screen break
fitness

## Other fields

- Category: Health & fitness
- Does it access, collect or transmit personal information? Yes, because it uses the camera. Nothing of that is stored or sent, and the privacy policy says so.
- Privacy policy URL: https://github.com/SreckoIvanovic/gimme-ten/blob/main/PRIVACY.md
- Website: https://github.com/SreckoIvanovic/gimme-ten
- Support contact: https://github.com/SreckoIvanovic/gimme-ten/issues
- Copyright: © 2026 Srecko Ivanovic
- Pricing: Free · Markets: all
- System requirements: camera recommended, not required
- Age rating questionnaire: no violence, no content from other users, no purchases, nothing is shared

## Screenshots

In [screenshots](screenshots), 1920 x 1080. The app drew them itself, only the desktop and the person are stand-ins.

| File | Caption |
|---|---|
| `1-blind.png` | The blind is down. Ten squats, and it goes up again. |
| `2-card.png` | Every break is announced 30 seconds ahead. |
| `3-lift.png` | Lift: every squat takes you one floor up. |
| `4-balloon.png` | Balloon: every squat pumps it up a little more. |
| `5-trellis.png` | Trellis, one of the three bright blinds. |
| `6-sun.png` | Sun: it sets and rises with you. |
| `7-without-a-camera.png` | No camera, or it is busy? Squat along with the number. |
| `8-settings.png` | Your last four weeks, a few settings and twelve themes. |

To draw them again, see [make_store_pictures.py](../tools/make_store_pictures.py).

The app tile icon (1:1, 300 x 300) is [Tile.png](Tile.png).

## Restricted capabilities (Submission options)

runFullTrust:

> Gimme Ten is a Win32 desktop app (WPF, .NET). It covers all screens with its own windows during a break, shows an icon next to the clock, and checks how long the mouse and keyboard were not used and whether another app fills the screen. That needs full trust.

globalMediaControl, if Partner Center asks about it too:

> When a break begins while a video is playing, the app pauses the video, and lets it go on after the break. It uses the media controls of Windows for that. It doesn't read or store what is being played.

## Notes for certification (Submission options)

> HOW TO TEST WITHOUT WAITING 45 MINUTES
> 1. Start the app. In the first window, choose "Try it with 3 squats": a short break begins at once.
> 2. For a normal break, right-click the icon next to the clock (it may be behind the arrow) and choose "Start now".
> 3. To get out of a break at any time, hold Esc for three seconds, or hold the button at the bottom of the screen.
>
> WITHOUT A CAMERA
> The app works without one. If there is no camera, if another app is using it, or if access is denied, the screen says so and the number squats at an easy pace. The break ends by itself after the last squat. No break takes longer than five minutes.
>
> COVERING THE SCREEN
> This is what the app is for. Every break is announced 30 seconds ahead. Nothing is locked: Alt+Tab, Ctrl+Alt+Del and the Task Manager keep working, and "Quit" is in the menu of the icon.
>
> CAPABILITIES
> - runFullTrust: a Win32 desktop app (WPF, .NET).
> - webcam: counts the squats by the position of the head. The camera is on only during a break. Pictures are processed on the computer, never saved and never sent. The app doesn't recognize who somebody is.
> - globalMediaControl: pauses a video during a break and lets it go on afterwards.
> There is no internetClient: the app has no network code.
>
> No account is needed. The app is not medical advice, and says "If something hurts, skip the break".
