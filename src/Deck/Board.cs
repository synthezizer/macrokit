// What MacroKit needs to know about one kind of deck: how many keys, how big the pictures are and which way up they go.

namespace MacroKit
{
    /// <summary>The "language" a deck speaks over USB.</summary>
    // Mirabox: their decks and everything built on it (fifine, Ajazz, ...). The other three are Elgato's: current ones, Mini, and the first Stream Deck
    public enum Protocol
    {
        Mirabox, Elgato, ElgatoMini, ElgatoFirst
    }

    /// <summary>One kind of deck.</summary>
    public partial class Board
    {
        public string Name;
        public Protocol Protocol;
        public int Cols, Rows;   // the grid of keys
        public int KeyPixels, SmallKeyPixels;   // size of a key's picture; SmallKeyPixels for the ones that are only a screen
        public int Rotation;   // clockwise, how the panel is mounted. Mirror = then also left-right
        public bool Mirror;
        public int[] PictureNumbers, InputCodes;   // per key in reading order: its picture number (0 = no screen) and its input code (0 = can't be pressed)
        public string[] ExtraNames = { };   // after the grid: buttons without a screen and knobs, each knob as three keys
        public bool TapOnly;   // only reports presses, never releases, so holding a key can't be seen
        public bool NoEffects;   // old and slow: no moving effects, they would block the keys
        public bool HasLightRing;   // the D6's light ring
        public int GridCount => Cols * Rows;
        public int Count => GridCount + ExtraNames.Length;
        public bool HasScreen(int i) => i >= 0 && i < GridCount && PictureNumbers[i] > 0;
        public bool CanPress(int i) => i >= 0 && i < Count && InputCodes[i] > 0;
        public string Shape => Cols + "x" + Rows + (ExtraNames.Length > 0 ? "+" + ExtraNames.Length : "");   // layouts are kept per shape

        public Board Named(string name)
        {
            var board = (Board)MemberwiseClone();
            board.Name = name;
            return board;
        }
    }
}
