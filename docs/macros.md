# Code your own macros

A macro is a list of things to do, one per line. Press the key and it runs from top to bottom:

```
open spotify
wait until app == "spotify"
volume 30
```

**Be careful!** Code can do anything you can do on your PC, so don't run code you don't understand (especially if someone else wrote it).
It's also saved as plain text, so no passwords.

## Your first macro

1. Tick "advanced" in the settings
2. Click a key and pick "code a macro" on the right
3. Hit "write code". There's help and examples on the right side of the window
4. Try this one, then hit "save and run":

```
set count = count + 1
show {count}
note presses
```

Your key now counts how often you press it! If you make a typo, the window tells you which line is wrong.

**Want to stop a macro?** Press the key again, or hit "stop running code" in the tray menu.

## The basics

- One command per line. Capitals don't matter in commands
- Lines that start with `#` are notes to yourself. They need their own line
- `if`, `repeat`, `while`, `every`, `when` and `at start` all need an `end`
- `{ }` puts a value into a text: `show {time}`. Need a real `{`? Write `{{`
- Texts need quotes when you compare or `set` them (`app == "discord"`), but not after commands like `show` or `open`

## Do things

| Write | What it does |
| --- | --- |
| `open spotify` | Opens an app, file, folder or website. If the app is already open, it comes to the front |
| `press ctrl+shift+m` | Presses a hotkey |
| `type hello\n` | Types text. `\n` is enter |
| `volume 30` | Sets the volume. Also `+5`, `-5`, `mute` and `unmute` |
| `mic mute` | Also `unmute` and `toggle` |
| `page main` | Goes to a page |
| `scene gameplay` | Switches to a scene in OBS |
| `effect rain` | Changes the moving effect: `off`, `flow`, `rain`, `fire`, `stars`, `pulse`, `cover`, `picture` |
| `brightness 50` | From 10 to 100 |
| `do lock pc` | Does another MacroKit action, [names are below](#names-for-do) |
| `run <PowerShell>` | Runs a PowerShell line and waits until it's done |

## Show stuff on the key

| Write | What it does |
| --- | --- |
| `show {time}` | Big text. `\n` starts a new line |
| `note hours left` | Small text |
| `bar 40` | A level bar, 0 to 100 |
| `icon heart` | Another icon, [names are here](sprite-sheets.md#names-of-the-built-in-icons) |

Write one with nothing after it (just `show`) to clear it.

## Wait

```
wait 2s
wait until app == "notepad"
```

Times are `500ms`, `2s`, `5m` or `1h`. A number by itself is milliseconds.

`wait until` waits as long as it takes, so press the key again if you change your mind.

## Decide

```
if volume > 50
  volume 20
else if volume > 20
  volume 10
else
  volume 60
end
```

- **Compare:** `==`, `!=`, `<`, `>`, `<=`, `>=`, `contains`
- **Combine:** `and`, `or`, `not`, and `( )`

Capitals don't matter when you compare texts.

## Repeat

```
repeat 3
  press volumeup
  wait 200ms
end

while playing
  show {song}
  wait 1s
end
```

- `repeat forever` keeps going until you stop it
- `stop` ends the code right there

## Remember stuff

```
set name = "world"
set number = 5 * 2 + 1
show {name} {number}
```

- Something you haven't set yet counts as 0 or as empty text. The name still needs a `set` or `read` somewhere in your code
- Values stick around until you close MacroKit or change the code. Every key has its own
- Names can have letters, numbers and `_`, and can't start with a number
- **Math:** `+`, `-`, `*`, `/` and `%` (what's left after dividing). `+` also glues texts together

## Run by itself

These run without a press, even if you're on another page:

```
every 10s
  show {cpu}%
end

when app == "discord"
  volume 20
end

at start
  volume 30
end
```

- **`every`** runs right away and then again each time. 1 second is the shortest. If the last round is still busy, it skips one
- **`when`** runs once at the moment something becomes true, and again the next time it does
- **`at start`** runs when MacroKit starts

Want something at a certain time?

```
when time == "08:00" and day != "sunday"
  open spotify
end
```

These three can't go inside another block. Everything outside of them runs when you press the key, so one key can do both!

## Values you can use

| Value | What it is |
| --- | --- |
| `time`, `date`, `day` | `"08:00"`, `"2026-01-31"`, `"monday"` |
| `hour`, `minute`, `second` | Numbers, 24 hour clock |
| `app` | The app in front, by the name of its exe: `"chrome"`, `"discord"` |
| `volume`, `muted`, `mic_muted` | Your sound |
| `cpu`, `ram` | How busy they are, 0 to 100 |
| `song`, `artist`, `playing` | From Spotify |
| `live`, `recording`, `scene` | From OBS |

And four helpers:

| Write | What you get |
| --- | --- |
| `random(1, 6)` | A random whole number from 1 to 6 |
| `round(x)` | A whole number |
| `length(x)` | How many letters are in a text |
| `lower(x)` | The text in small letters |

## PowerShell

`run` does something, `read` gets an answer back:

```
read free from [math]::Round((Get-PSDrive C).Free / 1GB)
show {free}
note GB free
```

Use your own values in there with a `$`, not with `{ }`:

```
set title = song
run Set-Clipboard $title
```

Only values you made with `set` or `read` work like that. That's why `song` goes into `title` first.

`read` gives up after 30 seconds.

## Names for `do`

`now playing`, `play / pause`, `previous`, `next`, `shuffle`, `repeat`, `spotify louder`, `spotify quieter`, `mute spotify`, `volume up`, `volume down`, `mute sound`, `mute mic`, `go live`, `record`, `pause recording`, `save clip`, `virtual camera`, `screenshot`, `clipboard history`, `show desktop`, `task manager`, `lock pc`, `sleep pc`, `next page`, `previous page`, `back to the page before`, `next effect`, `lights out`, `brighter`, `dimmer`

`do go live` starts or ends your stream right away, without asking you to press twice!

## Examples

**Focus timer**, 25 minutes. Press again to stop it:

```
set left = 25
repeat 25
  show {left}
  note min left
  wait 1m
  set left = left - 1
end
show done
note
```

**Live CPU use**, and a press opens the task manager:

```
every 2s
  show {cpu}%
  note CPU
  bar {cpu}
end
do task manager
```

**Roll a dice:**

```
repeat 8
  show {random(1, 6)}
  wait 80ms
end
```

**Turn it down when Discord comes to the front**, and press to put it back:

```
when app == "discord"
  set before = volume
  volume 20
end
if before > 0
  volume {before}
end
```

There are more in the "write code" window!

## Something's off?

- **The key says "error"**: hit "write code", it says what's wrong and on which line
- **The key is dimmed and does nothing**: "advanced" is off in the settings
- **`nothing is called "discord"`**: you forgot the quotes, write `"discord"`
- **Keys get pressed too early**: the app isn't ready yet. Put a `wait until` and a short `wait 300ms` before it

Made something cool? [Show me!](https://github.com/synthezizer/macrokit/issues)
