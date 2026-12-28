// Using a ready-made set of pages, and getting the old pages back. The presets themselves are in Settings/Presets.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MacroKit
{
    public partial class Engine
    {
        const int KeptPages = 10;

        /// <summary>Puts a preset on the deck. Replacing keeps the old pages, see BringBackPages.</summary>
        public void UsePreset(Preset preset, bool replace)
        {
            var pages = preset.Make(Obs.Now);
            if (!replace && preset.Shape == Presets.Shape && !Config.MyPresets.Any(mine => mine.Name == preset.Name))
            {   // its first page is no longer the home page
                pages[0].Keys[13] = ActionCatalog.New("page.prev");
            }
            if (Board.Shape != preset.Shape)
            {
                pages = Config.RearrangePages(pages, preset.Shape, Board);
            }
            int first = 0;
            if (replace)
            {
                if (!PagesAreUntouchedPreset)
                {   // trying presets one after the other must not push out the user's own pages
                    Config.OldPages.Add(new OldPages { Shape = Board.Shape, Pages = Config.Pages });
                    if (Config.OldPages.Count > KeptPages)
                    {
                        Config.OldPages.RemoveAt(0);
                    }
                }
                Navigation.Fix(pages, Board);
                Config.Pages = pages;
                Config.PresetMark = Mark(pages);
            }
            else
            {
                first = Config.Pages.Count;
                GiveNewNames(pages);
                Config.Pages.AddRange(pages);
            }
            Config.Save();
            ShowNewPages(first);
        }

        // "main" becomes "main 2" if there is one already, and keys that lead there follow
        void GiveNewNames(List<Page> pages)
        {
            var taken = Config.Pages.Concat(pages).Select(page => page.Name).ToHashSet();
            var renamed = new Dictionary<string, string>();
            foreach (var page in pages.Where(page => Config.Pages.Any(other => other.Name == page.Name)).ToList())
            {
                int number = 2;
                while (!taken.Add(page.Name + " " + number))
                {
                    number++;
                }
                var name = page.Name + " " + number;
                renamed[page.Name] = name;
                page.Name = name;
            }
            foreach (var key in pages.SelectMany(page => page.Keys.Values).SelectMany(key => key.AllActions()).Where(key => key.Type is "page.go" or "macro"))
            {
                key["page"] = renamed.GetValueOrDefault(key["page"], key["page"]);
            }
        }

        static List<Page> Copy(List<Page> pages) => JsonSerializer.Deserialize<List<Page>>(JsonSerializer.Serialize(pages));

        /// <summary>Saves all pages as a preset. One with the same name is replaced.</summary>
        public void SaveAsPreset(string name)
        {
            Config.MyPresets.RemoveAll(mine => mine.Name == name);
            Config.MyPresets.Add(new SavedPreset { Name = name, Shape = Board.Shape, Pages = Copy(Config.Pages) });
            Config.PresetMark = Mark(Config.Pages);
            Config.Save();
        }

        /// <summary>The user's own presets, ready to use.</summary>
        public IEnumerable<Preset> MyPresets => Config.MyPresets.Select(mine =>
            new Preset(mine.Name, string.Join(", ", mine.Pages.Select(page => page.Name)), _ => Copy(mine.Pages), mine.Shape));

        public void DeletePreset(string name)
        {
            if (PagesAreUntouchedPreset)
            {
                Config.PresetMark = null;   // these pages may now be the only copy
            }
            Config.MyPresets.RemoveAll(mine => mine.Name == name);
            Config.Save();
        }

        static string Mark(List<Page> pages) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(pages)));

        /// <summary>True if the pages are a preset nobody has changed, so nothing is lost without them.</summary>
        public bool PagesAreUntouchedPreset => Config.PresetMark != null && Config.PresetMark == Mark(Config.Pages);

        /// <summary>The pages from before a preset replaced them, or null.</summary>
        public OldPages PagesToBringBack => Config.OldPages.LastOrDefault(old => old.Shape == Board.Shape && old.Pages.Count > 0);

        public void BringBackPages()
        {
            if (PagesToBringBack is not { } old)
            {
                return;
            }
            Config.OldPages.Remove(old);
            Config.Pages = old.Pages;
            Config.PresetMark = null;
            Config.Save();
            ShowNewPages(0);
        }

        void ShowNewPages(int index)
        {
            ForgetPresses();
            repeatTimer.Stop();
            lastAutoPage = -1;
            previousPage = null;
            GoToPage(index);
        }
    }
}
