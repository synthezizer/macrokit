# Make your own icons with a sprite sheet

A sprite sheet is one picture with all of your icons on it, in rows. You draw it, MacroKit cuts it up, and your icons show up on your keys!

Only want to change one or two icons? You don't need a sheet, skip to [one by one](#just-a-few-icons).

## The easy way: draw over the template

1. In MacroKit, go to "look" and hit "import icons"
2. Hit "save template". You get two files: `macrokit-icons.png` (every built-in icon) and `macrokit-icons.json` (their names)
3. Open the PNG in any drawing app and draw over the icons you want to change. Each one sits in a 64 x 64 square, so stay inside of it!
4. Save it as a PNG with the same size and the same name
5. Back in MacroKit, hit "import sheet" and pick your PNG

That's it! Keep both files together, because the JSON tells MacroKit which icon is which.

**Don't want to redraw all of them?** Leave the rest as they are, they get imported looking like they do now. Or delete them from the
picture and put `""` instead of their names in the JSON. MacroKit then keeps using its own.

**Careful:** the template's background is `#202024`, and MacroKit makes that color see-through. Don't use it inside your icons!

## Start from scratch

Here's a tiny sheet with four icons, each 16 x 16 pixels (it's blown up here so you can see it):

![Four pixel icons in a row: play, pause, heart and a robot](example-sheet-preview.png)

Want to try it? Download [example-sheet.png](example-sheet.png) and [example-sheet.json](example-sheet.json) into the same folder, then import the PNG.

**1. Pick a size.** Every icon gets a square of the same size. 16 or 32 is great for pixel art, 64 or 128 for anything smoother.
Bigger than 256 gets shrunk down.

**2. Make the picture.** Icon size times how many you want: four 16 pixel icons in a row is 64 x 16. A second row makes it 64 x 32.

**3. Draw.** Keep the background see-through. Can't do that in your app? Use one flat color that isn't in any of your icons.

**4. Save it as a PNG.** JPGs smear the edges, so your background won't come off cleanly.

**5. Write the spec.** That's a text file with the same name as your picture, but ending in `.json`:

```json
{
  "cell": 16,
  "icons": ["play", "pause", "heart", "my-robot"]
}
```

The names go left to right, then on to the next row.

- **The name of a built-in icon** (like `play`) replaces that icon everywhere. [All the names are down here](#names-of-the-built-in-icons)
- **Any other name** (like `my-robot`) is an extra icon. Find it under "pick icon" on a key
- **`""`** skips a square

**6. Import it.** "look" > "import icons" > "import sheet". Done!

### Don't feel like writing a spec?

Then don't! Import the picture by itself and MacroKit opens a window where it guesses the icon size. Fix the numbers if the guess is off,
click an icon, then click the built-in one it should replace. The ones you skip are imported as extra icons.

## Colors

- **Grey icons follow your theme.** White turns into the light theme color, middle grey (`#707070`) into the accent color, and black stays black
- **Icons with colors** get repainted in your theme too, unless you tick "full colour" under "look"

So draw in white and `#707070` if you want your icons to match every theme!

## Everything the spec can do

| Setting | What it does |
| --- | --- |
| `cell` | Size of one icon. `32`, or `[32, 48]` for width and height. At least 4 |
| `icons` | The names, left to right, row by row |
| `gap` | Empty pixels between icons. 0 if you leave it out |
| `margin` | Empty pixels before the first icon, from the left and the top. 0 if you leave it out |
| `transparent` | The background color to remove, like `"#ff00ff"` |

With all of them:

```json
{ "cell": 32, "gap": 2, "margin": 4, "transparent": "#ff00ff", "icons": ["play", "pause", "", "my-logo"] }
```

**All different sizes?** Skip `cell` and give each icon its left, top, width and height:

```json
{ "icons": { "play": [0, 0, 32, 32], "my-logo": [32, 0, 64, 64] } }
```

**Using TexturePacker or Aseprite?** Export the sheet with its JSON and import that. Turn off "allow rotation" in TexturePacker first.

A sheet can be up to 8192 pixels wide and high, with up to 1024 icons.

## Just a few icons?

- **Replace one everywhere:** "look" > "import icons", click the icon and pick your picture. Click it again to go back
- **Add a bunch:** hit "add several pictures". One called `play.png` replaces the play icon, the rest are extras
- **Only on one key:** drop the picture right on that key, or hit "use image"

## Something's off?

- **"the spec is not right, look at line 4"**: usually a missing comma or quote on that line, or the one above it
- **"the spec names 12 icons, but only 10 fit on the picture"**: `cell`, `gap` or `margin` is wrong, or you've got too many names
- **"... is outside the picture"**: check that icon's four numbers
- **Icons are cut in half**: the size is off, check `cell` and `gap`
- **There's a box behind my icons**: the background isn't one flat color. Make it see-through, or set `transparent`
- **Parts of my icon are gone**: you used the background color inside of it. Pick another background

## Share your set

A set is just a folder of PNGs in `%APPDATA%\MacroKit\icons`. Zip it, send it to someone, and they drop the folder in the same place.
Then they pick it under "look".

## Names of the built-in icons

`activity`, `arrow-u-up-left`, `arrows-out`, `bell`, `broadcast`, `browser`, `calendar`, `camera`, `caret-left`, `caret-right`, `chat-circle`, `clipboard-text`, `clock`, `code`, `coffee`, `copy`, `cpu`, `crown`, `cube`, `desktop`, `envelope`, `eye`, `file`, `film-strip`, `fire`, `folder`, `game-controller`, `gear`, `ghost`, `globe`, `headphones`, `heart`, `house`, `image`, `keyboard`, `lightning`, `list-checks`, `lock`, `magnifying-glass`, `memory`, `microphone`, `microphone-slash`, `minus`, `monitor`, `moon`, `music-notes`, `paint-brush`, `pause`, `pencil-simple`, `play`, `playlist`, `plus`, `power`, `record`, `redo`, `repeat`, `repeat-once`, `rocket`, `save`, `scissors`, `shuffle`, `skip-back`, `skip-forward`, `skull`, `speaker-high`, `speaker-low`, `speaker-none`, `speaker-x`, `squares-four`, `stack`, `star`, `stop`, `sun`, `sun-dim`, `sword`, `terminal-window`, `text-t`, `timer`, `trash`, `undo`, `x`
