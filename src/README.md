# How the code is laid out

You don't need to read this to use MacroKit. It is for anyone who wants to look inside or change something.

## Where to look

| Folder | What it does |
| --- | --- |
| `Program.cs` | Starts everything: settings, tray icon, deck |
| `Helper.cs` | The background helper that starts MacroKit again after a crash |
| `Deck/` | The list of decks, and talking to them over USB |
| `Code/` | The macro language: reading it, running it, and its help and examples |
| `Engine/` | The middle of the app: pages, key presses, what actions do, what each key shows |
| `Drawing/` | Key pictures, icons and moving effects |
| `Settings/` | What is saved, the colour themes, the list of actions and the presets |
| `Computer/` | Everything asked of Windows: apps, sound, Spotify, OBS, hotkeys, website icons, updates |
| `Window/` | The window you set your keys up in |
| `Assets/` | Icons and the logo |

Some classes are spread over several files. `Engine.Pages.cs` and `Engine.Sleep.cs` are both parts of `Engine`.

## What happens when you press a key

1. `Deck/DeckDevice.cs` gets a message from the deck, and `Deck/Board.Reader.cs` works out which key it was.
2. `Engine/Engine.KeyPresses.cs` decides: tap, double tap or hold.
3. `Engine/Engine.Actions.cs` does what the key is set to do.
4. `Engine/Engine.KeyFaces.cs` works out what the keys should show now.
5. `Drawing/` makes the pictures, and `DeckDevice` sends them back to the deck.

## Common changes

- **Add a colour theme:** copy a line in `Settings/Theme.cs` and change the colours.
- **Add an action:** add a line to the list in `Settings/ActionCatalog.cs`, then a `case` with the same id in `Engine/Engine.Actions.cs`.
- **Change the rule for page keys:** see `Settings/Navigation.cs`.
- **Add or change a preset:** see `Settings/Presets.cs`.
- **Add a macro command:** add its name to `TextCommands` in `Code/MacroProgram.cs`, what it does to `Do` in `Engine/CodeKey.cs`, and a line of help in `Code/MacroGuide.cs`.
- **Add a deck:** add its USB id to `All` in `Deck/Boards.cs`.

After a change, run `build.ps1` in the folder above this one.

## Words used in the code

- **board**: one kind of deck. **deck**: the one that is plugged in.
- **face**: everything one key shows.
- **grid**: the normal keys. **extras**: knobs and buttons without a screen.
- **slot**: tap, double tap or hold.

## Careful with

- **Names in `Settings/Page.cs` and `Settings/Config.cs`.** They are the names in the saved `deck.json`. Renaming one loses people's settings, unless you keep the old name with `[JsonPropertyName]`.
- **The `WindowsCalls` files.** Those names and their order come from Windows.
