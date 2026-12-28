// A page and the keys on it, just as they are saved.
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MacroKit
{
    /// <summary>What one key does and how it looks.</summary>
    public class KeyDef
    {
        public string Type { get; set; } = "";
        [JsonPropertyName("S")]   // the name in deck.json: changing it would lose people's saved keys
        public Dictionary<string, string> Settings { get; set; } = new();
        public string Label { get; set; }
        public string Glyph { get; set; }
        public string Image { get; set; }
        public KeyDef Double { get; set; }   // optional second action, on a double tap
        public KeyDef Hold { get; set; }   // optional third action, on a long press

        public IEnumerable<KeyDef> AllActions()
        {
            yield return this;
            if (Double != null)
            {
                yield return Double;
            }
            if (Hold != null)
            {
                yield return Hold;
            }
        }

        public string this[string k] { get => Settings.TryGetValue(k, out var v) ? v : ""; set => Settings[k] = value; }
        public int Number(string setting, int fallback) => int.TryParse(this[setting], out var number) ? number : fallback;
    }

    /// <summary>Pages that were replaced by a preset, and the deck shape they are for.</summary>
    public class OldPages
    {
        public string Shape { get; set; }
        public List<Page> Pages { get; set; } = new();
    }

    /// <summary>One page of keys.</summary>
    public class Page
    {
        public string Name { get; set; } = "page";
        public string AppId { get; set; }   // show this page while that app is in front
        public string AppTarget { get; set; }
        public string AppName { get; set; }
        public bool Skip { get; set; }   // next / previous page pass it by; only a "go to page" key opens it
        public Dictionary<int, KeyDef> Keys { get; set; } = new();
    }
}
