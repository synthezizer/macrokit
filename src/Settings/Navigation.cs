// The rule for the previous and next page keys, so nobody gets stuck on a page:
// - every page has one pair, side by side in one of the corners
// - the first page (home) only has "next page"
// - with a single page they are not needed
using System;
using System.Collections.Generic;
using System.Linq;

namespace MacroKit
{
    /// <summary>Keeps the page keys where they belong.</summary>
    public static class Navigation
    {
        const string Previous = "page.prev", Next = "page.next", Back = "page.back";

        /// <summary>Two keys side by side in a corner. Outer is the one right in the corner.</summary>
        public record Corner(int Left, int Right, int Outer);

        /// <summary>The corners of a deck, the usual one (bottom right) first.</summary>
        public static List<Corner> Corners(Board board)
        {
            var corners = new List<Corner>();
            foreach (int row in new[] { board.Rows - 1, 0 }.Distinct())
            {
                var keys = Enumerable.Range(row * board.Cols, board.Cols).Where(board.CanPress).ToArray();
                if (keys.Length >= 2)
                {
                    corners.Add(new(keys[^2], keys[^1], keys[^1]));
                    corners.Add(new(keys[0], keys[1], keys[0]));
                }
            }
            return corners;
        }

        public static bool IsPageKey(KeyDef key) => key?.Type is Previous or Next;

        static HashSet<string> MacroPages(List<Page> pages) =>
            pages.SelectMany(page => page.Keys.Values).SelectMany(key => key.AllActions()).Where(key => key.Type == "macro").Select(key => key["page"]).ToHashSet();

        // what a page needs. A page that next and previous skip needs a way back instead. Pages that are run as a macro are only a list
        static string[] Needed(List<Page> pages, Page page, HashSet<string> macros)
        {
            var turning = pages.Where(other => !other.Skip).ToList();
            if (macros.Contains(page.Name))
            {
                return Array.Empty<string>();
            }
            if (page.Skip)
            {
                return page.Keys.Values.SelectMany(key => key.AllActions()).Any(key => key.Type == "page.go") ? Array.Empty<string>() : new[] { Back };
            }
            return turning.Count < 2 ? Array.Empty<string>() : turning[0] == page ? new[] { Next } : new[] { Previous, Next };
        }

        /// <summary>True if this key can't be removed or replaced.</summary>
        public static bool MustStay(List<Page> pages, Page page, int index, Board board) =>
            index < board.GridCount && page.Keys.TryGetValue(index, out var key) && Needed(pages, page, MacroPages(pages)).Contains(key.Type);

        // which key goes where if the page keys are in this corner
        static Dictionary<int, string> Places(Corner corner, string[] needed) => needed.Length == 1 ?
            new() { [corner.Outer] = needed[0] } :
            new() { [corner.Left] = needed[0], [corner.Right] = needed[1] };

        /// <summary>Puts missing or misplaced page keys right on all pages. No other key is ever lost. True = something changed.</summary>
        public static bool Fix(List<Page> pages, Board board)
        {
            var corners = Corners(board);
            if (corners.Count == 0 || Enumerable.Range(0, board.GridCount).Count(board.CanPress) < 3)
            {
                return false;
            }
            bool changed = false;
            var macros = MacroPages(pages);
            for (int i = 0; i < pages.Count; i++)
            {
                var needed = Needed(pages, pages[i], macros);
                if (needed.Length == 0)
                {
                    continue;
                }
                // stay in the corner that already has them
                var keys = pages[i].Keys;
                bool HasPageKey(int cell) => keys.GetValueOrDefault(cell)?.Type is Previous or Next or Back;
                var corner = corners.MaxBy(option => 10 * Places(option, needed).Count(place => keys.GetValueOrDefault(place.Key)?.Type == place.Value)
                    + (HasPageKey(option.Outer) ? 2 : 0) + (HasPageKey(option.Left) || HasPageKey(option.Right) ? 1 : 0));
                changed |= Place(pages, i, corner, needed, board);
            }
            return changed;
        }

        /// <summary>Moves the page keys of one page to the corner this key is in. False = it is not in a corner.</summary>
        public static bool MoveTo(List<Page> pages, Page page, int index, Board board)
        {
            var needed = Needed(pages, page, MacroPages(pages));
            var corner = Corners(board).FirstOrDefault(option => index == option.Outer) ?? Corners(board).FirstOrDefault(option => index == option.Left || index == option.Right);
            if (corner == null || needed.Length == 0)
            {
                return false;
            }
            Place(pages, pages.IndexOf(page), corner, needed, board);
            return true;
        }

        static bool Place(List<Page> pages, int number, Corner corner, string[] needed, Board board)
        {
            var page = pages[number];
            var places = Places(corner, needed);
            // a page that is skipped has "back" instead of the pair. If that changes, one takes the place of the other
            bool hasPair = page.Keys.Any(pair => pair.Key < board.GridCount && IsPageKey(pair.Value));
            bool IsOurs(KeyDef key) => IsPageKey(key) || key.Type == Back && (page.Skip || !hasPair);
            var ours = page.Keys.Where(pair => pair.Key < board.GridCount && IsOurs(pair.Value)).OrderBy(pair => pair.Key).ToList();
            if (ours.Count == places.Count && places.All(place => page.Keys.GetValueOrDefault(place.Key)?.Type == place.Value))
            {
                return false;
            }
            var empty = Enumerable.Range(0, board.GridCount).Where(i => board.CanPress(i) && !page.Keys.ContainsKey(i)).ToList();
            if (page.Skip && ours.Count == 0 && empty.Count == 0)
            {
                return false;   // full, and nothing leads back: that was the user's choice
            }
            var freed = new List<int>();
            foreach (var (i, key) in ours)
            {
                if (places.Values.Any(type => type == key.Type && ours.First(pair => pair.Value.Type == type).Key == i))
                {
                    page.Keys.Remove(i);
                    freed.Add(i);
                }
                else if (key.Double != null || key.Hold != null)
                {
                    key.Type = "none";   // one too many, but it can do something else as well
                }
                else
                {
                    page.Keys.Remove(i);
                    freed.Add(i);
                }
            }
            // whatever is in the way takes the place the page keys came from, or the first empty one
            var room = new Queue<int>(freed.Concat(empty).Where(i => !places.ContainsKey(i)));
            var tooMany = new List<KeyDef>();
            foreach (var (i, type) in places)
            {
                if (page.Keys.Remove(i, out var inTheWay))
                {
                    if (room.Count > 0)
                    {
                        page.Keys[room.Dequeue()] = inTheWay;
                    }
                    else
                    {
                        tooMany.Add(inTheWay);
                    }
                }
                page.Keys[i] = ours.FirstOrDefault(pair => pair.Value.Type == type).Value ?? ActionCatalog.New(type);
            }
            if (tooMany.Count > 0)
            {   // the page was full: what did not fit goes on a page after it, and Fix comes past there next
                string name = page.Name + " 2";
                for (int i = 3; pages.Any(other => other.Name == name); i++)
                {
                    name = page.Name + " " + i;
                }
                var more = new Page { Name = name };
                var cells = Enumerable.Range(0, board.GridCount).Where(board.CanPress).ToArray();
                for (int i = 0; i < tooMany.Count; i++)
                {
                    more.Keys[cells[i]] = tooMany[i];
                }
                pages.Insert(number + 1, more);
            }
            return true;
        }
    }
}
