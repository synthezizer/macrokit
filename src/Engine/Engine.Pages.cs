// Moving between pages, by key or because another app came to the front.
using System;

namespace MacroKit
{
    public partial class Engine
    {
        int pageBeforeAuto = -1;

        /// <summary>Opens the page that belongs to the app in front, and goes back afterwards.</summary>
        void FollowForegroundApp()
        {
            var window = readings.Foreground;
            if (window == null || window.ProcessId == Environment.ProcessId)
            {
                return;
            }
            int hit = Config.Pages.FindIndex(page => page.AppId != null && Apps.Matches(window, page.AppId, page.AppTarget));
            if (hit == lastAutoPage)
            {
                return;
            }
            lastAutoPage = hit;
            if (hit >= 0)
            {
                if (hit != PageIndex)
                {
                    int before = PageIndex;
                    GoToPage(hit);
                    pageBeforeAuto = before;
                }
            }
            else if (pageBeforeAuto >= 0 && pageBeforeAuto < Config.Pages.Count)
            {
                GoToPage(pageBeforeAuto);
            }
        }

        int lastAutoPage = -1;

        // every page needs its page keys, see Settings/Navigation.cs
        void FixPageKeys()
        {
            var page = Page;
            if (Navigation.Fix(Config.Pages, Board))
            {
                PageIndex = Math.Max(0, Config.Pages.IndexOf(page));   // a page may have been added before it
                Config.Save();
            }
        }

        /// <summary>Shows a page. Numbers past the end start again at the first page.</summary>
        public void GoToPage(int index)
        {
            pageBeforeAuto = -1;
            PageIndex = ((index % Config.Pages.Count) + Config.Pages.Count) % Config.Pages.Count;
            FixPageKeys();
            heldKey = null;
            SweepIn(24);
            PageChanged?.Invoke();
        }

        /// <summary>Next or previous page, without the ones that are set to be skipped.</summary>
        void TurnPage(int step)
        {
            int index = PageIndex;
            do
            {
                index = (index + step + Config.Pages.Count) % Config.Pages.Count;
            }
            while (Config.Pages[index].Skip && index != PageIndex);
            GoToPage(index);
        }

        Page previousPage;
    }
}
