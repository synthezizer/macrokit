<p align="center"><img src="src/Assets/logo.png" width="128" alt="MacroKit logo"></p>

<h1 align="center">MacroKit</h1>
<p align="center">
A replacement for the slow, obnoxious control applications that come with most Stream Deck dupes
</p>

Most budget key decks are good hardware stuck with a bad app. MacroKit replaces that app. It talks to the deck directly, so you don't
need the maker's software at all.

- **No account, no telemetry, no plugin store**
- **Offline** until you switch something on that needs the internet
- **One window**: click a key, pick what it does, done
- **Quick keys**: MacroKit runs at high priority, so keys keep working while a game is busy

**[Download MacroKit](https://github.com/synthezizer/macrokit/releases/latest)** for Windows 10 (2004 or newer) and Windows 11, 64-bit. Free and open source.

## What it does

- **Opens things**: apps, websites, files, folders and commands
- **Controls your PC**: volume, microphone, hotkeys, typing text, screenshots, lock and sleep
- **Shows things**: clock, timer, cpu and memory use
- **Spotify**: play, skip, shuffle, volume, and what is playing right on the key
- **OBS**: go live, record, save clips, switch scenes, mute
- **Three actions per key**: tap, double tap and hold
- **Pages** that can open by themselves when you use a certain app
- **Ready-made presets**: normal, developer, streamer, gamer, music, office and creator
- **Your look**: colour themes, moving effects behind the keys, and your own icons
- **Your own code**, if you want it: small macros that can also run by themselves

## Switch to MacroKit

1. **Quit or uninstall the deck's own app.** Two apps drawing on one deck get in each other's way
2. **Run the `Setup` exe** from the [download page](https://github.com/synthezizer/macrokit/releases/latest). It doesn't need an administrator, and .NET is inside.
   Rather not install? The `Portable` exe is the whole app in one file
3. **Windows may show "Windows protected your PC"**, because the exe is not signed. "More info" > "Run anyway" starts it
4. **Click a key, then an action on the right.** Or drag an action onto a key. Ctrl+Z takes back the last key you replaced or cleared

Closing the window keeps MacroKit running in the tray. Right-click the tray icon to quit.
To have it ready every time, tick "start with windows" under "settings".

## Does it work with my deck?

**Only the fifine D6 (USB id 3142:0060) has been tested on real hardware.** The others follow published drivers and SDKs, but nobody has
tried them with MacroKit yet. If you do, [tell me how it went](https://github.com/synthezizer/macrokit/issues).

| Brand | Decks |
| --- | --- |
| **fifine** | D6, both versions |
| **Mirabox** | 293, 293V3, 293S, N3, N4, N4 Pro, M3, M18, XL, Mini |
| **Ajazz** | AKP153, AKP153E, AKP153R, AKP03, AKP03E, AKP03R |
| **Same decks, other names** | Mars Gaming MSD-ONE and MSD-TWO, Mad Dog GK150K, Risemode Vision 01, Soomfon, TMICE, Womier D15, MonstarDeck TS115, Exibel XF-A3503A, Streonor S15, Anko Shortcut Dock, TreasLin N3, Redragon SS-551 |
| **Elgato** | Stream Deck (all versions), MK.2, XL, Mini, Neo, +, + XL, Pedal, and the 6, 15 and 32 key modules |

**Not in the list?** Many decks are a Mirabox inside. MacroKit then says "unknown deck": pick what it looks like under "settings".

<details>
<summary><b>What to know about some decks</b></summary>

- Knobs and buttons without a screen are keys too. They are under the grid in the window: turn left, press, turn right
- Every deck size has its own pages. A new size starts with a copy of yours, spread over more pages if it has fewer keys
- Not used yet: the touch strips of the Stream Deck + and N4, the small info screen of the Neo, and the lights of the M18
- Old decks (first AKP153 and 293, D6 with id 3142:0007) have no moving effects. Hold actions don't work on those, nor on the first AKP03 and N3
- One deck at a time

</details>

## Guide

<details>
<summary><b>Keys and pages</b></summary>

- **Tap, double tap and hold** are each optional. A key with a double tap runs its single tap a quarter second later, because it has to
  wait for a possible second one
- **Previous and next page** sit side by side in one corner of every page, so you can always get to the others. The first page only has
  "next". Drag them to another corner if you like. They can only be removed if there is a single page. MacroKit puts them back if they
  are missing, and moves the key that was there to another place
- **"Mode" pages** are skipped by next and previous page. Open one with a "go to page" key, and leave it with its "back" key

</details>

<details>
<summary><b>Presets</b></summary>

A preset is all your pages together. "presets" on the left of the window has ready-made ones: normal, developer, streamer, gamer,
music, office and creator. Type a name and press "save" to keep your own pages as a preset.
They use the apps you have installed. "use" replaces your pages, and "bring back my old pages" undoes that.
"add to mine" keeps your pages and puts the new ones after them.

</details>

<details>
<summary><b>Your own icons</b></summary>

Under "look", "import icons". Your icons are drawn over the icon pack you picked, and the ones you didn't replace stay as they are.

- **One by one**: click an icon and choose a picture for it. Or drop a picture from a folder on a key in the window, for that key only
- **Sprite sheet**: one picture with all icons on it. "save template" gives you one to draw over, together with its spec.
  Any other sheet works too: MacroKit guesses the size of the icons, and you click the ones that should replace a built-in icon
- **Extra icons**, the ones that don't replace anything, are under "pick icon" on a key
- **Colours**: in a grey icon, white and middle grey become the two colours of the theme. Icons with colours keep them if "full colour" is on

**The spec** is a JSON file with the same name as the sheet, next to it (`mine.png` and `mine.json`). For icons in rows, name them
from left to right, row by row, and use `""` to leave one out:

```
{ "cell": 32, "gap": 0, "margin": 0, "transparent": "#ff00ff", "icons": ["play", "pause", "", "my-logo"] }
```

Only `cell` and `icons` are needed. `"cell": [32, 48]` is for icons that are not square. For icons of different sizes, give
left, top, width and height:

```
{ "icons": { "play": [0, 0, 32, 32], "my-logo": [32, 0, 64, 64] } }
```

Sheets from TexturePacker and Aseprite work with the JSON file they make. The names of all built-in icons are in the template's spec.
Every set is a folder with PNG files in `%APPDATA%\MacroKit\icons`, so you can also share it or change it there. SVG files don't work yet.

</details>

<details>
<summary><b>Streaming with OBS</b></summary>

Works with [OBS](https://obsproject.com) 28 or newer, installed the normal way (not the portable version). One time, in OBS:
Tools > WebSocket Server Settings > tick "Enable WebSocket server" > OK. Then "add a stream page" under "settings" in MacroKit
makes a page with your own scenes on it. You can also pick the keys yourself, under "stream":

- **go live**: shows how long you are live. Press twice to start or end, so a slip of the finger does nothing
- **record**, **pause recording**, **virtual camera**
- **save clip**: saves what just happened. Set up the replay buffer in OBS first (Settings > Output)
- **switch scene**, **mute in obs**, **show / hide source**: click the name instead of typing it
- **stream health**: how many frames never reached your viewers

MacroKit talks to OBS on your own PC only. It reads the port and password from OBS's settings and doesn't store them.
In code: `scene gameplay`, `do go live`, and the values `live`, `recording` and `scene`.

</details>

<details>
<summary><b>Code your own keys</b></summary>

Tick "advanced" under "settings" and a new action appears: "code a macro". "write code" opens a window with help and examples,
and it tells you which line is wrong while you type. Code runs from top to bottom when you press the key:

```
open spotify
wait until app == "spotify"
volume 30
if hour >= 22
  volume 15
end
```

A key can also work without being pressed, and show the result:

```
every 1m
  read free from [math]::Round((Get-PSDrive C).Free / 1GB)
  show {free}
  note GB free
end

when app == "discord"
  volume 20
end
```

- **Do**: `open`, `press`, `type`, `volume`, `mic`, `page`, `scene`, `effect`, `brightness`, `do` (any other action by its name), `run` (PowerShell)
- **Show on the key**: `show`, `note`, `bar`, `icon`
- **Decide and repeat**: `if`, `else`, `repeat`, `while`, `wait`, `stop`
- **By itself**: `every 10s`, `when ...`, `at start`. These also run while another page is showing
- **Remember**: `set count = count + 1`, `read x from <PowerShell>`. Values last until MacroKit closes or the code changes
- **Stopping**: press the key again, or "stop running code" in the tray menu. Turning "advanced" off stops everything

Code can do anything you can do on your PC. Only use code you understand, above all code from someone else. It is stored as plain text, so no passwords.

</details>

<details>
<summary><b>Updates</b></summary>

Under "settings", "check now" looks for a new version, or tick "check every day". Nothing is installed until you press "install", and your
pages stay. The portable exe opens the download page instead: replace the exe with the new one.

</details>

## Good to know

- **Your layout** is in `%APPDATA%\MacroKit\deck.json`. "Type text" keys are stored there as plain text, so no passwords
- **Network** is off until you switch something on. "Use the internet" asks the websites on your keys for their icons,
  and Spotify for playlist covers. "Check every day" and "check now" ask GitHub for new versions. Nothing else. PowerShell in your own code can still go online if you tell it to
- **Two MacroKits in Task Manager** is normal. The small one is a helper that starts MacroKit again if it crashes, at most 3 times
  in 10 minutes. "End task" counts as a crash, so use "quit" in the tray menu: that stops both
- **Priority**: MacroKit runs at high priority, so keys react at once while a game is busy. The moving effects run at low priority
- **LED bar** (fifine D6): hold the LED button on the deck for 3 s to turn it off. Double click it to let MacroKit set the colour
- **Top and bottom rows swapped?** Tick "rows are flipped" in settings
- **Pictures turned or missing?** "wrong keys or pictures?" in settings lets you pick another kind of deck
- **Problems?** Look at `error.log` and `deck.log` in `%APPDATA%\MacroKit`

## Remove

Installed: uninstall MacroKit in Windows' settings, under "Installed apps". It asks if your pages and settings should go too.
Portable: untick "start with windows", quit MacroKit, delete the exe and `%APPDATA%\MacroKit`.
Windows unpacks a few parts of the exe into `%TEMP%\.net\MacroKit`; that folder can go too.

## Build it yourself

Needs the .NET 10 SDK, either installed or unpacked into `.sdk\`.

- `build.ps1` builds into `app\` for your own PC
- The code is in `src\`. `src\README.md` explains how it is laid out
- `release.ps1` makes the installer and the portable exe, both with .NET inside, in `release\`. It also needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)

Icons: [Phosphor](https://phosphoricons.com) (MIT) and hand-drawn pixel icons.

## License

MacroKit is unofficial: not made or endorsed by any of the brands named here.

Copyright (c) 2026 MacroKit contributors

This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy of the MPL was not distributed with
this file, You can obtain one at https://mozilla.org/MPL/2.0/.

This goes for all files of MacroKit in this repository. In short: use it, change it and share it, also inside other software.
If you hand out a version with changes to these files, share those changes under the same license. `LICENSE` has the full text.
The source code is at https://github.com/synthezizer/macrokit.

The bundled .NET runtime and the icons have their own licenses, in `licenses.txt`.
