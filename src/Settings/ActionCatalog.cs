// The list of actions a key can have. What an action does is in Engine/Engine.Actions.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace MacroKit
{
    /// <summary>One thing to fill in for an action, such as a web address.</summary>
    public record ActionField(string Key, string Name, string Kind, string Default = "", string Hint = "");

    /// <summary>One action in the list.</summary>
    public record ActionInfo(string Id, string Category, string Name, string Glyph, string Color, params ActionField[] Fields)
    {
        public Color Accent => (Color)ColorConverter.ConvertFromString(Color);
    }

    /// <summary>All actions a key can have.</summary>
    public static class ActionCatalog
    {
        const string Green = "#1ED760", Blue = "#3D8BFF", Orange = "#FF8A3D", Red = "#FF4D5E", Violet = "#8F6BFF", Yellow = "#FFC83D", Teal = "#25C9B8";
        static readonly ActionField StepField = new("step", "step %", "text", "5");
        public static readonly ActionInfo[] All =
        {
            new("app", "open", "app", "squares-four", Blue, new ActionField("id", "app", "app"), new ActionField("new", "always open a new window", "bool")),
            new("web", "open", "website", "globe", Blue, new ActionField("url", "address", "text", "", "youtube.com")),
            new("path", "open", "file or folder", "folder", Yellow, new ActionField("path", "path", "path")),
            new("cmd", "open", "run command", "terminal-window", Blue, new ActionField("cmd", "command", "text", "", "notepad C:\\notes.txt")),

            new("sp.now", "spotify", "now playing", "music-notes", Green, new ActionField("text", "show song name", "bool", "1")),
            new("sp.play", "spotify", "play / pause", "play", Green),
            new("sp.prev", "spotify", "previous", "skip-back", Green),
            new("sp.next", "spotify", "next", "skip-forward", Green),
            new("sp.shuffle", "spotify", "shuffle", "shuffle", Green),
            new("sp.repeat", "spotify", "repeat", "repeat", Green),
            new("sp.up", "spotify", "spotify louder", "speaker-high", Green, StepField),
            new("sp.down", "spotify", "spotify quieter", "speaker-low", Green, StepField),
            new("sp.mute", "spotify", "mute spotify", "speaker-x", Green),
            new("sp.list", "spotify", "open playlist", "playlist", Green, new ActionField("url", "playlist, album or artist link", "text", "", "open.spotify.com/playlist/...")),

            new("vol.up", "sound", "volume up", "speaker-high", Orange, StepField),
            new("vol.down", "sound", "volume down", "speaker-low", Orange, StepField),
            new("vol.mute", "sound", "mute sound", "speaker-high", Orange),
            new("mic", "sound", "mute mic", "microphone", Red),

            // need OBS, see Computer/Obs.cs and Engine/Engine.Stream.cs
            new("obs.live", "stream", "go live", "broadcast", Red, new ActionField("ask", "press twice to start or end", "bool", "1")),
            new("obs.record", "stream", "record", "record", Red),
            new("obs.pause", "stream", "pause recording", "pause", Red),
            new("obs.clip", "stream", "save clip", "save", Red),
            new("obs.scene", "stream", "switch scene", "desktop", Red, new ActionField("scene", "scene", "obs.scene")),
            new("obs.mute", "stream", "mute in obs", "microphone", Red, new ActionField("source", "sound", "obs.sound")),
            new("obs.source", "stream", "show / hide source", "eye", Red, new ActionField("source", "source", "obs.source")),
            new("obs.camera", "stream", "virtual camera", "camera", Red),
            new("obs.health", "stream", "stream health", "activity", Red),

            new("snip", "windows", "screenshot", "scissors", Violet),
            new("clip", "windows", "clipboard history", "clipboard-text", Violet),
            new("hotkey", "windows", "hotkey", "keyboard", Violet, new ActionField("keys", "press the keys", "hotkey")),
            new("text", "windows", "type text", "text-t", Violet, new ActionField("text", "text (stored unencrypted, no passwords)", "text")),
            new("desktop", "windows", "show desktop", "desktop", Violet),
            new("taskmgr", "windows", "task manager", "activity", Violet),
            new("lock", "windows", "lock pc", "lock", Violet),
            new("sleep", "windows", "sleep pc", "power", Violet),

            new("clock", "info", "clock", "clock", Teal),
            new("cpu", "info", "cpu load", "cpu", Teal),
            new("ram", "info", "memory use", "memory", Teal),
            new("timer", "info", "timer", "timer", Teal, new ActionField("min", "minutes", "text", "5")),

            new("page.next", "deck", "next page", "caret-right", Yellow),
            new("page.prev", "deck", "previous page", "caret-left", Yellow),
            new("page.go", "deck", "go to page", "stack", Yellow, new ActionField("page", "page", "page")),
            new("page.back", "deck", "back to the page before", "x", Yellow),
            new("none", "deck", "nothing", "minus", Yellow),
            new("macro", "deck", "run a page as macro", "lightning", Yellow, new ActionField("page", "page to run, key by key", "page"), new ActionField("ms", "wait between keys (ms)", "text", "150")),
            new("fx", "deck", "next effect", "star", Violet),
            new("dark", "deck", "lights out", "moon", Yellow),
            new("br.up", "deck", "brighter", "sun", Yellow),
            new("br.down", "deck", "dimmer", "sun-dim", Yellow),

            // only offered while "advanced" is on, see Code/
            new("code", "advanced", "code a macro", "code", Teal, new ActionField("code", "code", "code")),
        };
        public static ActionInfo Get(string id) => All.FirstOrDefault(action => action.Id == id);

        public static KeyDef New(string id)
        {
            var key = new KeyDef { Type = id };
            foreach (var field in Get(id).Fields)
            {
                if (field.Default != "")
                {
                    key[field.Key] = field.Default;
                }
            }
            return key;
        }

        public static KeyDef AppKey(AppEntry app)
        {
            var key = New("app");
            key["id"] = app.Id;
            key["target"] = app.Target ?? "";
            key["name"] = app.Name;
            return key;
        }
    }
}
