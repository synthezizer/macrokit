<p align="center"><img src="src/Assets/logo.png" width="128" alt="MacroKit logo"></p>

<h1 align="center">MacroKit</h1>
<p align="center">
A replacement for the slow, obnoxious control applications that come with most Stream Deck dupes.
</p>

<p align="center"><img src="docs/screenshot.png" width="800" alt="The MacroKit window: pages on the left, the deck's keys in the middle, actions on the right"></p>

Most budget key decks are good hardware stuck with a bad app. So instead of fiddling with an app that opens a Chromium instance for each plugin, I made my own!
- **No account, no telemetry, no plugin store.** Most of what you need already comes with the application! (open an issue ticket if you would like to request a new integration)
- **Offline** until you turn on something that needs the internet
- **Quick keys**: MacroKit runs at high priority, so your keys keep up even when a game is eating your PC
- **Fully customizable**: themes, moving effects, and your own icons. Add them one by one, or [drop in a whole sprite sheet](docs/sprite-sheets.md)!
- **Code your own macros** in a tiny language that reads like English (if you're into that). [Here's how](docs/macros.md)

**[Download MacroKit](https://github.com/synthezizer/macrokit/releases/latest)** for Windows 10 (2004 or newer) and Windows 11, 64-bit. FOSS for life!

## What it does

- **Opens stuff**: apps, websites, files, folders and commands
- **Controls your PC**: volume, mic, hotkeys, typing text, screenshots, lock and sleep
- **Shows stuff**: clock, timer, CPU and memory use
- **Spotify**: play, skip, shuffle, volume, and the song you're playing right on the key!
- **OBS**: go live, record, save clips, switch scenes, mute
- **Three actions per key**: tap, double tap and hold
- **Pages** that can open by themselves when you use a certain app
- **Presets** if you don't want to start from scratch: normal, developer, streamer, gamer, music, office and creator
- **Your look**: color themes, moving effects behind the keys, and your own icons
- **Your own code** (if you're into that): small macros that can even run by themselves

## Switch to MacroKit

1. **Quit or uninstall the deck's own app.**
2. **Run the `Setup` exe** from the [download page](https://github.com/synthezizer/macrokit/releases/latest). 
   Rather not install? The `Portable` exe is the whole app in one file
3. **Windows may show "Windows protected your PC"**, because I haven't signed the exe. Hit "More info" > "Run anyway"
4. **Click a key, then an action on the right.** Or just drag an action onto a key. Messed up? Ctrl+Z brings back the last key you replaced or cleared

Want it starting when you boot? Tick the "start with windows" button inside of the settings page!

## Does it work with my deck?

**I only tested the fifine D6 (USB id 3142:0060) since it's the only deck I own!** The others follow published drivers and SDKs, but nobody has
tried them with MacroKit yet... If you do, [tell me how it went](https://github.com/synthezizer/macrokit/issues).

| Brand | Decks |
| --- | --- |
| **fifine** | D6, both versions |
| **Mirabox** | 293, 293V3, 293S, N3, N4, N4 Pro, M3, M18, XL, Mini |
| **Ajazz** | AKP153, AKP153E, AKP153R, AKP03, AKP03E, AKP03R |
| **Others** | Mars Gaming MSD-ONE and MSD-TWO, Mad Dog GK150K, Risemode Vision 01, Soomfon, TMICE, Womier D15, MonstarDeck TS115, Exibel XF-A3503A, Streonor S15, Anko Shortcut Dock, TreasLin N3, Redragon SS-551 |
| **Elgato** | Stream Deck (all versions), MK.2, XL, Mini, Neo, +, + XL, Pedal, and the 6, 15 and 32 key modules |

**Not in the list?** Many deck dupes share the same insides! (Mirabox). MacroKit then says "unknown deck": pick what it looks like under "settings".

<details>
<summary><b>What to know about some decks</b></summary>

- Got knobs, or buttons without a screen? Those are keys too! They're under the grid in the window: turn left, press, turn right
- Every deck size gets its own pages. A new size starts with a copy of yours, spread over more pages if it has fewer keys
- Stuff I don't use yet: the touch strips on the Stream Deck + and N4, the small info screen on the Neo, and the lights on the M18
- Older decks (first AKP153 and 293, D6 with id 3142:0007) don't get moving effects. Hold actions don't work on those either, or on the first AKP03 and N3
- One deck at a time

</details>

## Guide

<details>
<summary><b>Keys and pages</b></summary>

- **Tap, double tap and hold** are all optional. If a key has a double tap, its single tap runs a quarter second later (it has to wait and
  see if you tap again)
- **Previous and next page** sit side by side in a corner of every page, so you never get stuck. The first page only has "next". Don't like
  the corner? Drag them to another one! You can only remove them if you have a single page. If they go missing, MacroKit puts them back
  and moves whatever key was there
- **"Mode" pages** get skipped by next and previous page. Open one with a "go to page" key, and leave it with its "back" key

</details>

<details>
<summary><b>Presets</b></summary>

A preset is all of your pages in one. Hit "presets" on the left and pick one: normal, developer, streamer, gamer, music, office or creator.
They use the apps you already have installed.

- **"use"** replaces your pages. Changed your mind? "bring back my old pages" undoes it
- **"add to mine"** keeps your pages and puts the new ones after them
- **Want to keep your own setup as a preset?** Type a name and hit "save"!

</details>

<details>
<summary><b>Your own icons</b></summary>

**Making a sprite sheet? [Here's a full tutorial](docs/sprite-sheets.md)**, with an example you can import.

Go to "look", then "import icons". Yours go on top of the icon pack you picked, and anything you didn't replace stays the same.

- **One by one**: click an icon and pick a picture for it. Only want it on one key? Drop the picture right on that key!
- **Sprite sheet**: one picture with all of your icons on it. "save template" gives you one to draw over, with its spec.
  Already have a sheet? That works too! MacroKit guesses the icon size, and you click the ones that should replace a built-in icon
- **Extra icons** (the ones that don't replace anything) are under "pick icon" on a key
- **Colors**: if your icon is grey, the white and middle grey turn into your two theme colors. Icons with colors keep them if "full colour" is on

**What's the spec?** A JSON file next to your sheet with the same name (`mine.png` and `mine.json`). If your icons are in rows, name them
left to right, row by row, and use `""` to skip one:

```
{ "cell": 32, "gap": 0, "margin": 0, "transparent": "#ff00ff", "icons": ["play", "pause", "", "my-logo"] }
```

You only need `cell` and `icons`. Icons not square? Use `"cell": [32, 48]`. All different sizes? Give each one its left, top, width and height:

```
{ "icons": { "play": [0, 0, 32, 32], "my-logo": [32, 0, 64, 64] } }
```

Sheets from TexturePacker and Aseprite work with the JSON they already make. The template's spec has the names of all the built-in icons.
Each set is just a folder of PNGs in `%APPDATA%\MacroKit\icons`, so go ahead and share it or edit it there! No SVGs yet...

</details>

<details>
<summary><b>Streaming with OBS</b></summary>

You need [OBS](https://obsproject.com) 28 or newer, installed the normal way (not the portable version). You only have to do this once:

1. In OBS, go to Tools > WebSocket Server Settings, tick "Enable WebSocket server" and hit OK
2. In MacroKit, go to "settings" and hit "add a stream page". You get a page with your own scenes on it!

Rather pick the keys yourself? They're under "stream":

- **go live**: shows how long you've been live. You have to press it twice to start or end, so you can't do it by accident
- **record**, **pause recording**, **virtual camera**
- **save clip**: saves what just happened. Set up the replay buffer in OBS first (Settings > Output)
- **switch scene**, **mute in obs**, **show / hide source**: just click the name, no typing
- **stream health**: how many frames never made it to your viewers

MacroKit only talks to OBS on your own PC. It reads the port and password from OBS's settings and doesn't store them.
Using code? You've got `scene gameplay`, `do go live`, and the values `live`, `recording` and `scene`.

</details>

<details>
<summary><b>Code your own keys</b></summary>

**Want every command? [Here's the full guide](docs/macros.md)**, with examples you can copy.

Tick "advanced" in the settings and you get a new action: "code a macro". Hit "write code" for a window with help and examples (it even
tells you which line is wrong while you type!). Press the key, and your code runs from top to bottom:

```
open spotify
wait until app == "spotify"
volume 30
if hour >= 22
  volume 15
end
```

Don't want to press anything? A key can run by itself and show you the result:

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
- **By itself**: `every 10s`, `when ...`, `at start`. These keep running even if you're on another page
- **Remember**: `set count = count + 1`, `read x from <PowerShell>`. Values stick around until you close MacroKit or change the code
- **Stopping**: press the key again, or hit "stop running code" in the tray menu. Turning "advanced" off stops everything

**Be careful!** Code can do anything you can do on your PC, so don't run code you don't understand (especially if someone else wrote it). It's also saved as plain text, so no passwords.

</details>

<details>
<summary><b>Updates</b></summary>

Hit "check now" in the settings, or tick "check every day" and forget about it. Nothing installs until you press "install", and your pages stay!
Using the portable exe? You get the download page instead, so just swap the old exe for the new one.

</details>

## Good to know

- **Where's my layout?** In `%APPDATA%\MacroKit\deck.json`. "Type text" keys are saved there as plain text, so don't put passwords in them!
- **When does it go online?** Only when you tell it to. "Use the internet" gets icons from the websites on your keys, and playlist covers
  from Spotify. "Check every day" and "check now" ask GitHub for new versions. That's it! (your own PowerShell code can still go online if you make it)
- **Why are there two MacroKits in Task Manager?** The small one is a helper that restarts MacroKit if it crashes (3 times in 10 minutes at most).
  "End task" counts as a crash, so use "quit" in the tray menu to stop both
- **Will it slow down my game?** Your keys run at high priority so they react right away, but the moving effects run at low priority to stay out of the way
- **LED bar too bright?** (fifine D6) Hold the LED button on the deck for 3 seconds to turn it off. Double click it to let MacroKit pick the color
- **Top and bottom rows swapped?** Tick "rows are flipped" in the settings
- **Pictures turned or missing?** Hit "wrong keys or pictures?" in the settings and pick another kind of deck
- **Something broke?** Check `error.log` and `deck.log` in `%APPDATA%\MacroKit`, then [open an issue](https://github.com/synthezizer/macrokit/issues)

## Remove

Sad to see you go...

- **Used the `Setup` exe?** Uninstall it in Windows' settings, under "Installed apps". It asks if you want your pages and settings gone too
- **Used the `Portable` exe?** Untick "start with windows", quit MacroKit, then delete the exe and `%APPDATA%\MacroKit`

Windows also unpacks a few parts of the exe into `%TEMP%\.net\MacroKit`. You can delete that folder too.

## Build it yourself

You need the .NET 10 SDK, either installed or unpacked into `.sdk\`.

- `build.ps1` builds it into `app\` for your own PC
- `release.ps1` makes the installer and the portable exe in `release\`. You also need [Inno Setup 6](https://jrsoftware.org/isinfo.php) for this one
- The code is in `src\`. Want to know where everything is? Read `src\README.md`!

The icons are from [Phosphor](https://phosphoricons.com) (MIT), plus some hand-drawn pixel ones.

## License

MacroKit is unofficial! None of the brands named here made it or endorse it.

Copyright (c) 2026 MacroKit contributors

This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy of the MPL was not distributed with
this file, You can obtain one at https://mozilla.org/MPL/2.0/.

That covers all of MacroKit's files in this repo. In short: use it, change it, share it, even put it inside other software!
Just share your changes to these files under the same license if you hand out your own version. The full text is in `LICENSE`,
and the source code is at https://github.com/synthezizer/macrokit.

.NET and the icons have their own licenses, which are in `licenses.txt`.
