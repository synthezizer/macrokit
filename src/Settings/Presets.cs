// Ready-made sets of pages: normal, developer, streamer and so on. A new user starts with "normal".
// A preset is all pages together. These are written for 5 x 3 keys, Config.RearrangePages makes them fit other decks.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MacroKit
{
    /// <summary>A ready-made set of pages. Make gets what OBS is doing, for the user's own scenes.</summary>
    public record Preset(string Name, string About, Func<ObsState, List<Page>> Make, string Shape = Presets.Shape);

    /// <summary>A preset the user saved: a copy of all pages, and the deck shape they are for.</summary>
    public class SavedPreset
    {
        public string Name { get; set; }
        public string Shape { get; set; }
        public List<Page> Pages { get; set; } = new();
    }

    /// <summary>The presets that come with MacroKit. The key left of "next page" on a first page is one that can be missed: added after other pages, "previous page" goes there.</summary>
    public static class Presets
    {
        public const string Shape = "5x3";
        static readonly string[] Chats = { "Discord", "WhatsApp", "Slack", "Microsoft Teams", "Telegram", "Telegram Desktop" };

        public static readonly Preset[] All =
        {
            new("normal", "your apps, spotify, sound and a few handy tools", _ => Normal()),
            new("developer", "code editor, terminal, debugging keys, github, cpu and memory", _ => Developer()),
            new("streamer", "obs: go live, scenes, clips and mic, with twitch and youtube one press away", Streamer),
            new("gamer", "game launchers, chat, clips with the xbox game bar, fast sound and mic keys", _ => Gamer()),
            new("music", "everything for spotify on one page", _ => Music()),
            new("office", "documents, mail, meetings, copy and paste, and a focus timer", _ => Office()),
            new("creator", "design and video apps, with undo, copy, save and zoom keys", _ => Creator()),
        };

        // ---- the presets ----
        static List<Page> Normal()
        {
            var apps = new AppPicker();
            return new()
            {
                MakePage("main",
                    apps.Pick(1, Browsers()), apps.Pick(4, "File Explorer", "Spotify", "Discord", "Steam", "Visual Studio Code", "Notepad", "Calculator", "Settings"),
                    Row("sp.prev", "sp.now", "sp.next", "sp.shuffle", "sp.repeat"),
                    Row("vol.down", "vol.up", "mic", "snip", "page.next")),
                Tools(),
                MakePage("apps",
                    apps.Pick(13, "Discord", "Steam", "Visual Studio Code", "Terminal", "Obsidian", "Figma", "Blender", "WhatsApp", "Slack", "Outlook", "Word", "Excel", "Photos", "Paint", "Notepad", "Calculator", "Settings"),
                    Row("page.prev", "page.next")),
            };
        }

        static List<Page> Developer()
        {
            var apps = new AppPicker();
            return new()
            {
                MakePage("main",
                    apps.Pick(1, "Visual Studio Code", "Cursor", "Visual Studio 2022", "~IntelliJ IDEA", "~PyCharm", "Rider", "Notepad++"),
                    apps.Pick(1, "Terminal", "Windows Terminal", "Windows PowerShell"), apps.Pick(1, Browsers()),
                    apps.Pick(2, "Docker Desktop", "GitHub Desktop", "Postman", "Figma", "Obsidian", "Discord", "Slack", "File Explorer"),
                    Web("github.com"), Web("stackoverflow.com"), Web("http://localhost:3000", "localhost"), Row("cpu", "ram"),
                    Row("sp.prev", "sp.now", "sp.next", "snip", "page.next")),
                // the usual shortcuts of Visual Studio Code. Many other editors use the same ones
                MakePage("code",
                    Hotkey("Ctrl+Shift+P", "commands", "terminal-window"), Hotkey("Ctrl+P", "find file", "magnifying-glass"), Hotkey("Ctrl+Shift+F", "search all", "magnifying-glass"), Hotkey("F12", "definition", "code"), Hotkey("F2", "rename", "pencil-simple"),
                    Hotkey("F5", "run", "play"), Hotkey("Shift+F5", "stop", "stop"), Hotkey("F9", "breakpoint", "record"), Hotkey("F10", "step over", "skip-forward"), Hotkey("F11", "step into", "caret-right"),
                    Hotkey("Shift+Alt+F", "format", "text-t"), Hotkey("Ctrl+B", "sidebar", "squares-four"), Hotkey("Ctrl+S", "save", "save"), Row("page.prev", "page.next")),
                Tools(),
            };
        }

        static List<Page> Streamer(ObsState obs)
        {
            var apps = new AppPicker();
            var keys = StreamKeys(obs, 12);
            while (keys.Count < 9)
            {
                keys.Add(ActionCatalog.New("obs.scene"));   // says "pick scene" until one is picked
            }
            while (keys.Count < 12)
            {
                keys.Add(ActionCatalog.New(keys.Count == 9 ? "obs.camera" : keys.Count == 10 ? "obs.source" : "obs.pause"));
            }
            return new()
            {
                MakePage("stream", keys.ToArray(), Row("timer", "snip", "page.next")),
                MakePage("main",
                    apps.Pick(1, "OBS Studio", "Streamlabs Desktop", "~Streamlabs"), apps.Pick(1, Browsers()), apps.Pick(1, Chats), Web("dashboard.twitch.tv", "twitch"), Web("studio.youtube.com", "youtube"),
                    Row("sp.prev", "sp.now", "sp.next", "sp.down", "sp.up"),
                    Row("vol.down", "vol.up", "mic", "page.prev", "page.next")),
                Tools(),
            };
        }

        static List<Page> Gamer()
        {
            var apps = new AppPicker();
            return new()
            {
                MakePage("main",
                    apps.Pick(5, "Steam", "Discord", "Epic Games Launcher", "Xbox", "Battle.net", "EA", "EA app", "Ubisoft Connect", "Riot Client", "GOG GALAXY", "Rockstar Games Launcher", "Roblox Player", "Minecraft Launcher"),
                    Row("sp.prev", "sp.now", "sp.next", "sp.down", "sp.up"),
                    Row("vol.down", "vol.up", "mic", "vol.mute", "page.next")),
                // these are Windows' own shortcuts, so they work in any game
                MakePage("clips",
                    Hotkey("Win+Alt+G", "clip that", "save"), Hotkey("Win+Alt+R", "record", "record"), Hotkey("Win+Alt+Snapshot", "photo", "camera"), Hotkey("Win+G", "game bar", "game-controller"), Row("snip"),
                    Row("cpu", "ram", "clock", "timer", "taskmgr"),
                    apps.Pick(1, Browsers()), Row("desktop", "dark", "page.prev", "page.next")),
                Tools(),
            };
        }

        static List<Page> Music()
        {
            var apps = new AppPicker();
            return new()
            {
                MakePage("music",
                    Row("sp.prev", "sp.now", "sp.next", "sp.shuffle", "sp.repeat"),
                    Row("sp.down", "sp.up", "sp.mute", "vol.down", "vol.up"),
                    apps.Pick(1, "Spotify"), Row("sp.list", "fx", "clock", "page.next")),
                Tools(),
            };
        }

        static List<Page> Office()
        {
            var apps = new AppPicker();
            var focus = ActionCatalog.New("timer");
            focus["min"] = "25";
            return new()
            {
                MakePage("main",
                    apps.Pick(5, "Word", "Excel", "PowerPoint", "Outlook", "Outlook (new)", "Microsoft Teams", "Zoom Workplace", "Zoom", "OneNote", "Notion", "Obsidian", "Google Chrome", "Microsoft Edge", "Notepad", "Calculator"),
                    CopyKeys(), Row("clip", "snip"),
                    Row("mic", "vol.mute"), new[] { focus }, Row("lock", "page.next")),
                MakePage("write",
                    Hotkey("Ctrl+Z", "undo", "undo"), Hotkey("Ctrl+Y", "redo", "redo"), Hotkey("Ctrl+F", "find", "magnifying-glass"), Hotkey("Ctrl+S", "save", "save"), Hotkey("Ctrl+P", "print", "file"),
                    Web("mail.google.com", "mail"), Web("calendar.google.com", "calendar"), Web("docs.google.com", "docs"), Web("drive.google.com", "drive"), Web("translate.google.com", "translate"),
                    Row("vol.down", "vol.up", "clock", "page.prev", "page.next")),
                Tools(),
            };
        }

        static List<Page> Creator()
        {
            var apps = new AppPicker();
            return new()
            {
                MakePage("main",
                    apps.Pick(5, "~Adobe Photoshop", "~Adobe Premiere Pro", "~Adobe Illustrator", "~Adobe After Effects", "~Adobe Lightroom", "DaVinci Resolve", "Figma", "~Blender", "Affinity", "Canva", "CapCut", "Krita", "Inkscape", "Audacity", "Photos", "Paint"),
                    Hotkey("Ctrl+Z", "undo", "undo"), Hotkey("Ctrl+Shift+Z", "redo", "redo"), CopyKeys().Skip(1), Hotkey("Ctrl+S", "save", "save"),
                    Row("sp.prev", "sp.now", "sp.next", "snip", "page.next")),
                MakePage("view",
                    Hotkey("Ctrl+Add", "zoom in", "magnifying-glass"), Hotkey("Ctrl+Subtract", "zoom out", "minus"), Hotkey("Ctrl+D0", "fit", "arrows-out"), Hotkey("Ctrl+A", "all", "squares-four"), Hotkey("Ctrl+D", "ctrl+d", "copy"),
                    Web("pinterest.com"), Web("fonts.google.com", "fonts"), Web("unsplash.com"), Web("youtube.com"), Row("clip"),
                    Row("vol.down", "vol.up", "timer", "page.prev", "page.next")),
                Tools(),
            };
        }

        static Page Tools() => MakePage("tools",
            Row("clip", "desktop", "taskmgr", "lock", "dark"),
            Row("clock", "timer", "cpu", "ram", "vol.mute"),
            Row("br.down", "br.up", "fx", "page.prev", "page.next"));

        /// <summary>The usual stream keys, followed by the user's own scenes. Never more than there is room for.</summary>
        public static List<KeyDef> StreamKeys(ObsState obs, int room)
        {
            // the PC's own microphone key if OBS has no microphone, or isn't open
            var microphone = obs.Microphone == null ? ActionCatalog.New("mic") : With("obs.mute", "source", obs.Microphone);
            var keys = new List<KeyDef> { ActionCatalog.New("obs.live"), microphone };
            if (room >= 9)
            {
                keys.Insert(1, ActionCatalog.New("obs.record"));
                keys.Insert(2, ActionCatalog.New("obs.clip"));
                keys.Add(ActionCatalog.New("obs.health"));
            }
            keys.AddRange(obs.Scenes.Select(scene => With("obs.scene", "scene", scene)));
            return keys.Take(room).ToList();
        }

        // ---- building blocks ----
        static Page MakePage(string name, params IEnumerable<KeyDef>[] parts)
        {
            var page = new Page { Name = name };
            int i = 0;
            foreach (var key in parts.SelectMany(part => part))
            {
                if (key != null)
                {
                    page.Keys[i] = key;
                }
                i++;
            }
            return page;
        }

        static KeyDef[] Row(params string[] ids) => ids.Select(ActionCatalog.New).ToArray();

        static KeyDef With(string id, string setting, string value)
        {
            var key = ActionCatalog.New(id);
            key[setting] = value;
            return key;
        }

        static KeyDef[] Hotkey(string keys, string label, string icon)
        {
            var key = With("hotkey", "keys", keys);
            key.Label = label;
            key.Glyph = icon;
            return new[] { key };
        }

        static KeyDef[] Web(string address, string label = null)
        {
            var key = With("web", "url", address);
            key.Label = label;
            return new[] { key };
        }

        static IEnumerable<KeyDef> CopyKeys() => Hotkey("Ctrl+X", "cut", "scissors").Concat(Hotkey("Ctrl+C", "copy", "copy")).Concat(Hotkey("Ctrl+V", "paste", "clipboard-text"));

        static string[] Browsers() => new[] { SystemActions.DefaultBrowserName(), "Google Chrome", "Microsoft Edge", "Firefox" };

        /// <summary>Picks the first apps from a list that are really installed. Every app is used once in a preset.</summary>
        class AppPicker
        {
            readonly HashSet<string> used = new();

            // "~Adobe Photoshop" also finds "Adobe Photoshop 2026". The places that are left over stay empty
            public KeyDef[] Pick(int number, params string[] names)
            {
                var keys = new List<KeyDef>();
                foreach (var name in names)
                {
                    var app = Apps.All.FirstOrDefault(entry => name[0] == '~' ? entry.Name.StartsWith(name[1..], StringComparison.OrdinalIgnoreCase) : entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (app != null && keys.Count < number && used.Add(app.Id))
                    {
                        keys.Add(ActionCatalog.AppKey(app));
                    }
                }
                return keys.Concat(Enumerable.Repeat<KeyDef>(null, number - keys.Count)).ToArray();
            }
        }
    }
}
