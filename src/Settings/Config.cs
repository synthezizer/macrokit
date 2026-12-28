// All settings. Saved as deck.json in %APPDATA%\MacroKit. Property names are the names in that file, so renaming one loses people's settings.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MacroKit
{
    /// <summary>All settings.</summary>
    public partial class Config
    {
        public List<Page> Pages { get; set; } = new();
        public string Shape { get; set; } = "5x3";   // the deck shape Pages is laid out for, see Board.Shape
        public Dictionary<string, List<Page>> Layouts { get; set; } = new();   // the pages for other deck shapes
        public List<OldPages> OldPages { get; set; } = new();   // from before a preset replaced them, newest last
        public List<SavedPreset> MyPresets { get; set; } = new();
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string PresetMark { get; set; }   // to tell whether the pages are still exactly the preset
        public string LastDeck { get; set; }   // USB id
        public Dictionary<string, string> Decks { get; set; } = new();   // USB id -> kind picked by hand, see Boards.Kinds
        public int Brightness { get; set; } = 80;
        public bool Mono { get; set; } = true;
        public string Theme { get; set; } = "mono";
        public bool Animate { get; set; } = true;
        public bool LedBar { get; set; }
        // effect behind the icons, see Effects.Names
        [JsonPropertyName("Fx")]   // the name in deck.json
        public string Effect { get; set; } = "flow";
        public string Picture { get; set; }
        public string Pack { get; set; }   // look of the built-in icons, see Draw.Packs
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string OwnIcons { get; set; }   // the set of own icons that is drawn over the pack, see Drawing/OwnIcons.cs
        // from before there were packs, only read
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? Blocky { get; set; }
        public bool FlipRows { get; set; }
        public bool Online { get; set; }   // website icons and covers
        public bool CheckUpdates { get; set; }   // once a day. With this and Online off, the app only uses the internet when "check now" is pressed

        public bool Advanced { get; set; }   // off = no code on any key runs

        public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MacroKit");
        static string FilePath => Path.Combine(Folder, "deck.json");
        static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        /// <summary>Reads the settings. If the file is damaged it tries the backup, and keeps the damaged file. Null = nothing usable found.</summary>
        public static Config Load()
        {
            foreach (var path in new[] { FilePath, FilePath + ".bak" })
            {
                try
                {
                    var config = JsonSerializer.Deserialize<Config>(File.ReadAllText(path));
                    if (config?.Pages.Count > 0)
                    {
                        return config;
                    }
                }
                catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { }
                catch (Exception error)
                {   // unreadable: keep a copy, the next save would overwrite it
                    Program.LogError(error);
                    try
                    {
                        File.Copy(path, FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + (path == FilePath ? "" : ".bak"));
                    }
                    catch { }
                }
            }
            return null;
        }

        public static bool ReadOnly;

        /// <summary>Writes a new file first and then swaps it in, so a crash can't leave half a file.</summary>
        public void Save()
        {
            if (ReadOnly)
            {
                return;
            }
            Directory.CreateDirectory(Folder);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            if (File.Exists(FilePath))
            {
                File.Replace(tmp, FilePath, FilePath + ".bak");
            }
            else
            {
                File.Move(tmp, FilePath);
            }
        }
    }
}
