// Keeps separate pages for each size of deck, and rearranges the keys for a size it has not seen before.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MacroKit
{
    public partial class Config
    {
        // Bring out the pages for this deck. A shape seen for the first time gets a copy of the current pages, the old ones stay as they were. True = changed
        public bool UsePagesFor(Board board)
        {
            if (board.Shape == Shape)
            {
                return false;
            }
            var next = Layouts.TryGetValue(board.Shape, out var known) && known?.Count > 0 ? known : RearrangePages(Pages, Shape, board);
            Layouts.Remove(board.Shape);
            Layouts[Shape] = Pages;
            Pages = next;
            Shape = board.Shape;
            return true;
        }

        static KeyDef Copy(KeyDef key) => JsonSerializer.Deserialize<KeyDef>(JsonSerializer.Serialize(key));

        public static List<Page> RearrangePages(List<Page> from, string shape, Board board)
        {
            if (!Enumerable.Range(0, board.GridCount).Any(board.HasScreen))
            {   // a pedal: no pictures to tell pages apart, so it starts with one simple page
                var one = new Page { Name = "main" };
                var ids = new[] { "sp.prev", "sp.play", "sp.next" };
                for (int i = 0; i < ids.Length && i < board.GridCount; i++)
                {
                    one.Keys[i] = ActionCatalog.New(ids[i]);
                }
                return new() { one };
            }
            var parts = shape.Split('x', '+');
            int cols = int.Parse(parts[0]), rows = int.Parse(parts[1]), oldCount = cols * rows;
            var made = new List<Page>();
            var macros = from.SelectMany(page => page.Keys.Values).SelectMany(key => key.AllActions()).Where(key => key.Type == "macro").Select(key => key["page"]).ToHashSet();
            var free = Enumerable.Range(0, board.GridCount).Where(board.CanPress).ToArray();
            foreach (var old in from)
            {
                Page Blank(string name) => new()
                {
                    Name = name,
                    Skip = old.Skip
                };
                var page = Blank(old.Name);
                page.AppId = old.AppId;
                page.AppTarget = old.AppTarget;
                page.AppName = old.AppName;
                made.Add(page);
                bool fits = board.Cols >= cols && board.Rows >= rows && old.Keys.Keys.All(i => i >= oldCount || board.CanPress(i / cols * board.Cols + i % cols));
                if (macros.Contains(old.Name))
                {
                    foreach (var (i, key) in old.Keys)
                    {
                        page.Keys[i] = Copy(key);   // run in order, never looked at: numbers can stay
                    }
                }
                else if (fits)
                {
                    foreach (var (i, keyDef) in old.Keys.Where(pair => pair.Key < oldCount))
                    {
                        page.Keys[i / cols * board.Cols + i % cols] = Copy(keyDef);
                    }
                }
                else
                {   // too many keys: go on on further pages, the last key leads there
                    var remaining = old.Keys.Where(pair => pair.Key < oldCount && pair.Value.Type is not ("page.next" or "page.prev")).OrderBy(pair => pair.Key).Select(pair => Copy(pair.Value)).ToList();
                    bool turn = !old.Skip && (from.Count(newPage => !newPage.Skip) > 1 || remaining.Count > free.Length);
                    // the page keys go in the bottom right corner: only "next" on the first page, a pair on the others
                    bool isHome = old == from.FirstOrDefault(newPage => !newPage.Skip);
                    var corner = Navigation.Corners(board).FirstOrDefault();
                    int part = 1;
                    int[] Slots() => !turn ? free[..^(remaining.Count > free.Length ? 1 : 0)] : free.Where(i => i != corner.Right && (i != corner.Left || isHome && part == 1)).ToArray();
                    turn &= corner != null && free.Length >= 3;
                    int[] slots;
                    int room;
                    for (int start = 0; ; start += room)
                    {
                        slots = Slots();   // the pages after home have room for one less
                        room = slots.Length;
                        var now = remaining.Skip(start).Take(room).ToList();
                        for (int i = 0; i < now.Count; i++)
                        {
                            page.Keys[slots[i]] = now[i];
                        }
                        bool more = start + room < remaining.Count;
                        if (turn)
                        {
                            page.Keys[corner.Right] = ActionCatalog.New("page.next");
                            if (!isHome || part > 1)
                            {
                                page.Keys[corner.Left] = ActionCatalog.New("page.prev");
                            }
                        }
                        if (!more)
                        {
                            break;
                        }
                        string name;
                        do
                        {
                            name = old.Name + " " + ++part;
                        }
                        while (from.Concat(made).Any(newPage => newPage.Name == name));
                        if (!turn)
                        {
                            var otherKey = ActionCatalog.New("page.go");
                            otherKey["page"] = name;
                            page.Keys[free[^1]] = otherKey;
                        }
                        page = Blank(name);
                        made.Add(page);
                    }
                }
            }
            // knobs: the first one is the volume on every page
            int knob = Array.IndexOf(board.ExtraNames, "knob 1 left");
            if (knob >= 0)
            {
                foreach (var page in made.Where(newPage => !macros.Contains(newPage.Name)))
                {
                    foreach (var (i, type) in new[] { (0, "vol.down"), (1, "vol.mute"), (2, "vol.up") })
                    {
                        page.Keys.TryAdd(board.GridCount + knob + i, ActionCatalog.New(type));
                    }
                }
            }
            return made;
        }
    }
}
