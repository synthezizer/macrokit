// The list of every deck MacroKit knows. To add a deck, start at "All" below. Nothing in here touches a real device.
// Sources: Mirabox's StreamDock SDK, and the open drivers mirajazz, opendeck-akp153, opendeck-akp03, opendeck-ampgd6 and elgato-streamdeck.
using System.Collections.Generic;
using System.Linq;

namespace MacroKit
{
    /// <summary>Every deck MacroKit knows, by USB id.</summary>
    public static class Boards
    {
        public const int MaxKeys = 64;   // more keys than any deck has, extras included
        static int[] OneTo(int count) => Enumerable.Range(1, count).ToArray();
        static int[] BottomUp(int cols, int rows) => Enumerable.Range(0, cols * rows).Select(i => (rows - 1 - i / cols) * cols + i % cols + 1).ToArray();
        static Board MiraboxKind(string name, int cols, int rows, int pixels, int turn, int[] screen, int[] press = null) => new()
        {
            Name = name,
            Cols = cols,
            Rows = rows,
            KeyPixels = pixels,
            SmallKeyPixels = pixels,
            Rotation = turn,
            PictureNumbers = screen,
            InputCodes = press ?? OneTo(cols * rows)
        };

        static Board WithExtras(Board board, string[] names, params int[] codes)
        {
            board.ExtraNames = names;
            board.InputCodes = board.InputCodes.Concat(codes).ToArray();
            return board;
        }

        static string[] Knobs(int count) => Enumerable.Range(1, count).SelectMany(i => new[] { "knob " + i + " left", "knob " + i + " press", "knob " + i + " right" }).ToArray();

        static Board MakeSlow(Board board)
        {
            board.TapOnly = board.NoEffects = true;
            return board;
        }

        static Board MakeTapOnly(Board board)
        {
            board.TapOnly = true;
            return board;
        }

        // 293S: numbered in columns from the right; the sixth column is three small screens that are not keys
        static readonly int[] Columns293S = { 13, 10, 7, 4, 1, 16, 14, 11, 8, 5, 2, 17, 15, 12, 9, 6, 3, 18 };

        static Board Make293S(string name, int pixels)
        {
            var board = MiraboxKind(name, 6, 3, pixels, 270, Columns293S, Columns293S.Select(x => x > 15 ? 0 : x).ToArray());
            board.SmallKeyPixels = 82;
            return board;
        }

        static readonly string[] N3Extras = new[] { "button 1", "button 2", "button 3" }.Concat(Knobs(3)).ToArray();
        static Board MakeN3(string name, int pixels, int turn) => WithExtras(MiraboxKind(name, 3, 2, pixels, turn, OneTo(6)), N3Extras, 0x25, 0x30, 0x31, 0x90, 0x33, 0x91, 0x60, 0x34, 0x61, 0x50, 0x35, 0x51);
        static Board MakeN4(string name) => WithExtras(MiraboxKind(name, 5, 2, 112, 180, BottomUp(5, 3).Take(10).ToArray()), Knobs(4), 0xA0, 0x37, 0xA1, 0x50, 0x35, 0x51, 0x90, 0x33, 0x91, 0x70, 0x36, 0x71);

        static readonly Board D6 = MiraboxKind("fifine D6", 5, 3, 112, 180, BottomUp(5, 3)), D6Old = MakeSlow(MiraboxKind("fifine D6 (older)", 5, 3, 85, 180, BottomUp(5, 3)));
        static readonly Board Akp153 = MakeSlow(Make293S("Ajazz AKP153", 85)), Akp153New = Make293S("Ajazz AKP153 (rev. 2)", 95);
        static readonly Board Akp03 = MakeTapOnly(MakeN3("Ajazz AKP03", 60, 0)), Akp03New = MakeN3("Ajazz AKP03 (rev. 2)", 64, 90);
        static readonly Board M18 = WithExtras(MiraboxKind("Mirabox M18", 5, 3, 64, 0, BottomUp(5, 3)), new[] { "button 1", "button 2", "button 3" }, 0x25, 0x30, 0x31);
        static readonly Board M3 = WithExtras(MiraboxKind("Mirabox M3", 5, 3, 96, 270, BottomUp(5, 3)), Knobs(3), 0xA0, 0x37, 0xA1, 0x90, 0x33, 0x91, 0x50, 0x35, 0x51);
        static readonly Board XL = MiraboxKind("Mirabox XL", 8, 4, 80, 180, BottomUp(8, 4)), Mini = MiraboxKind("Mirabox Mini", 3, 2, 64, 270, OneTo(6));

        static Board MakeElgato(string name, int cols, int rows, int pixels, int turn = 180, Protocol protocol = Protocol.Elgato) => new()
        {
            Name = name,
            Protocol = protocol,
            Cols = cols,
            Rows = rows,
            KeyPixels = pixels,
            SmallKeyPixels = pixels,
            Rotation = turn,
            PictureNumbers = OneTo(cols * rows),
            InputCodes = OneTo(cols * rows)
        };
        static Board WithElgatoKnobs(Board board, int knobs) => WithExtras(board, Knobs(knobs), Enumerable.Range(Board.FirstKnobCode, knobs * 3).ToArray());

        // numbered right to left
        static Board MakeFirstStreamDeck()
        {
            var board = MakeElgato("Stream Deck (first)", 5, 3, 72, 180, Protocol.ElgatoFirst);
            board.PictureNumbers = board.InputCodes = Enumerable.Range(0, 15).Select(i => i / 5 * 5 + 5 - i % 5).ToArray();
            return board;
        }

        static Board MakeStreamDeckMini(string name)
        {
            var board = MakeElgato(name, 3, 2, 80, 90, Protocol.ElgatoMini);
            board.Mirror = true;
            return board;
        }

        /// <summary>USB id (maker:model) and the deck it belongs to.</summary>
        public static readonly Dictionary<string, Board> All = new()
        {
            // fifine
            ["3142:0060"] = WithLightRing(D6),
            ["3142:0007"] = D6Old,
            // Mirabox
            ["5500:1001"] = MakeSlow(MiraboxKind("Mirabox 293", 5, 3, 100, 180, BottomUp(5, 3))),
            ["6603:1005"] = D6.Named("Mirabox 293V3"),
            ["6603:1006"] = D6.Named("Mirabox 293V3"),
            ["6603:1010"] = D6.Named("Mirabox 293V25"),
            ["5548:6670"] = Akp153.Named("Mirabox 293S"),
            ["6603:1014"] = Akp153New.Named("Mirabox 293S V3"),
            ["6602:1000"] = Akp03.Named("Mirabox N3"),
            ["6602:1002"] = Akp03.Named("Mirabox N3"),
            ["6602:1003"] = Akp03.Named("Mirabox N3"),
            ["6602:2929"] = Akp03.Named("Mirabox N3"),
            ["6603:1002"] = Akp03New.Named("Mirabox N3"),
            ["6603:1003"] = Akp03New.Named("Mirabox N3"),
            ["6602:1001"] = MakeN4("Mirabox N4"),
            ["6603:1007"] = MakeN4("Mirabox N4"),
            ["5548:1008"] = MakeN4("Mirabox N4 Pro"),
            ["5548:1023"] = MakeN4("Mirabox N4 Pro"),
            ["5548:1021"] = MakeN4("Mirabox N4 Pro"),
            ["6603:1009"] = M18,
            ["6603:1012"] = M18,
            ["5548:1000"] = M18,
            ["5548:1020"] = M3,
            ["5548:1032"] = M3,
            ["5548:1028"] = XL,
            ["5548:1031"] = XL,
            ["5548:1036"] = Mini,
            ["5548:1037"] = Mini,
            // the same decks under other names
            ["5548:6674"] = Akp153,
            ["0300:1010"] = Akp153.Named("Ajazz AKP153E"),
            ["0300:1020"] = Akp153.Named("Ajazz AKP153R"),
            ["0300:3010"] = Akp153New.Named("Ajazz AKP153E (rev. 2)"),
            ["0300:3011"] = Akp153New.Named("Ajazz AKP153R (rev. 2)"),
            ["0300:1001"] = Akp03,
            ["0300:1002"] = Akp03.Named("Ajazz AKP03E"),
            ["0300:1003"] = Akp03.Named("Ajazz AKP03R"),
            ["0300:3002"] = Akp03New.Named("Ajazz AKP03E (rev. 2)"),
            ["0300:3003"] = Akp03New.Named("Ajazz AKP03R (rev. 2)"),
            ["0b00:1000"] = Akp153.Named("Mars Gaming MSD-ONE"),
            ["0b00:1005"] = Akp153New.Named("Mars Gaming MSD-ONE"),
            ["0b00:1001"] = Akp03.Named("Mars Gaming MSD-TWO"),
            ["0c00:1000"] = Akp153.Named("Mad Dog GK150K"),
            ["1200:2014"] = Akp153New.Named("Mad Dog GK150K v3"),
            ["1200:2026"] = Akp153New.Named("Mad Dog GK150KN Neo"),
            ["0a00:1001"] = Akp153.Named("Risemode Vision 01"),
            ["0500:1001"] = Akp153.Named("TMICE Stream Controller"),
            ["0600:1000"] = Akp153.Named("Womier D15"),
            ["0400:1000"] = Akp153.Named("MonstarDeck TS115"),
            ["1500:3003"] = Akp153New.Named("Soomfon Stream Controller"),
            ["1500:3001"] = Akp03New.Named("Soomfon Stream Controller SE"),
            ["1500:3004"] = Akp153New.Named("Exibel XF-A3503A"),
            ["1500:3005"] = Akp153New.Named("Streonor S15"),
            ["0100:1008"] = Akp153New.Named("Anko Shortcut Dock"),
            ["5548:1001"] = Akp03New.Named("TreasLin N3"),
            ["0200:2000"] = Akp03New.Named("Redragon Skyrider SS-551"),
            // Elgato
            ["0fd9:0060"] = MakeFirstStreamDeck(),
            ["0fd9:006d"] = MakeElgato("Stream Deck", 5, 3, 72),
            ["0fd9:0080"] = MakeElgato("Stream Deck MK.2", 5, 3, 72),
            ["0fd9:00a5"] = MakeElgato("Stream Deck MK.2 scissor", 5, 3, 72),
            ["0fd9:00b9"] = MakeElgato("Stream Deck module 15", 5, 3, 72),
            ["0fd9:00e4"] = MakeElgato("Stream Deck module 15 scissor", 5, 3, 72),
            ["0fd9:0063"] = MakeStreamDeckMini("Stream Deck Mini"),
            ["0fd9:0090"] = MakeStreamDeckMini("Stream Deck Mini MK.2"),
            ["0fd9:00b3"] = MakeStreamDeckMini("Stream Deck Mini Discord"),
            ["0fd9:00b8"] = MakeStreamDeckMini("Stream Deck module 6"),
            ["0fd9:006c"] = MakeElgato("Stream Deck XL", 8, 4, 96),
            ["0fd9:008f"] = MakeElgato("Stream Deck XL", 8, 4, 96),
            ["0fd9:00ba"] = MakeElgato("Stream Deck module 32", 8, 4, 96),
            ["0fd9:009a"] = WithExtras(MakeElgato("Stream Deck Neo", 4, 2, 96), new[] { "touch left", "touch right" }, 9, 10),
            ["0fd9:0084"] = WithElgatoKnobs(MakeElgato("Stream Deck +", 4, 2, 120, 0), 4),
            ["0fd9:00c6"] = WithElgatoKnobs(MakeElgato("Stream Deck + XL", 9, 4, 112, 270), 6),
            ["0fd9:0086"] = MakePedal(),
        };

        static Board WithLightRing(Board board)
        {
            board = board.Named(board.Name);
            board.HasLightRing = true;
            return board;
        }

        static Board MakePedal()
        {
            var board = MakeElgato("Stream Deck Pedal", 3, 1, 72);
            board.PictureNumbers = new int[3];
            return board;
        }

        // what an unknown deck of the Mirabox kind can be set to by hand
        public static readonly (string name, Board board)[] Kinds =
        {
            ("15 keys", D6), ("15 keys, older", D6Old), ("15 keys + 3 screens", Akp153New), ("15 keys + 3 screens, older", Akp153), ("6 keys, 3 knobs", Akp03New), ("6 keys, 3 knobs, older", Akp03),
            ("6 keys", Mini), ("10 keys, 4 knobs", MakeN4("")), ("15 keys, 3 buttons", M18), ("15 keys, 3 knobs", M3), ("32 keys", XL),
        };
        public static Board Default => All["3142:0060"];

        /// <summary>The deck for a USB id, or null if MacroKit does not know it.</summary>
        // picked: the user's own choice for this id, one of Kinds. It wins, some ids are used for two different decks
        public static Board Find(string id, IReadOnlyDictionary<string, string> picked)
        {
            All.TryGetValue(id, out var known);
            if (known != null && known.Protocol != Protocol.Mirabox)
            {
                return known;
            }
            if (picked != null && picked.TryGetValue(id, out var kind))
            {
                var newBoard = Kinds.FirstOrDefault(x => x.name == kind).board;
                if (newBoard != null)
                {
                    return newBoard.Named(known?.Name ?? "deck " + id);
                }
            }
            return known;
        }
    }
}
