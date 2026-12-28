// Reads the messages a deck sends back and works out which key or knob was used.
using System;
using System.Collections.Generic;

namespace MacroKit
{
    public partial class Board
    {
        // ---- reports from the deck ----
        // Input codes are the deck's own. Elgato's have no codes for knobs, so those are 0x100 + knob * 3: left, press, right
        public const int FirstKnobCode = 0x100;

        /// <summary>Remembers which keys are down, so it can tell a press from a release.</summary>
        public class Reader
        {
            readonly Board deck;
            readonly bool[] isDown;
            readonly bool[] lastWasPress = new bool[256];

            public Reader(Board board)
            {
                deck = board;
                isDown = new bool[deck.Count];
            }

            public List<(int key, bool down)> Read(byte[] report, int length)
            {
                var changes = new List<(int, bool)>();
                void Tap(int code)
                {
                    int keyIndex = Array.IndexOf(deck.InputCodes, code);
                    if (keyIndex >= 0)
                    {
                        changes.Add((keyIndex, true));
                        changes.Add((keyIndex, false));
                    }
                }
                void Now(int code, bool pressed)
                {
                    int keyIndex = Array.IndexOf(deck.InputCodes, code);
                    if (keyIndex >= 0 && isDown[keyIndex] != pressed)
                    {
                        isDown[keyIndex] = pressed;
                        changes.Add((keyIndex, pressed));
                    }
                }
                if (deck.Protocol == Protocol.Mirabox)
                {
                    if (length < 12 || report[1] != 'A' || report[2] != 'C' || report[3] != 'K' || report[10] == 0)
                    {
                        return changes;
                    }
                    int code = report[10], keyIndex = Array.IndexOf(deck.InputCodes, code);
                    bool on = report[11] == 1;
                    if (keyIndex < 0)
                    {
                        return changes;
                    }
                    if (KnobTurnCodes.Contains(code))
                    {
                        Tap(code);
                    }
                    else if (!deck.TapOnly)
                    {
                        changes.Add((keyIndex, on));   // passed on even without a "down": in standby the deck only sends the "up"
                    }
                    else if (lastWasPress[code] && !on)
                    {
                        lastWasPress[code] = false;   // some do send the release after all, that is not a second press
                    }
                    else
                    {
                        lastWasPress[code] = on;
                        Tap(code);
                    }
                    return changes;
                }
                if (length < 2 || report[0] != 1)
                {
                    return changes;
                }
                if (deck.Protocol != Protocol.Elgato)
                {
                    for (int number = 1; number <= deck.GridCount && number < length; number++)
                    {
                        Now(number, report[number] != 0);
                    }
                    return changes;
                }
                if (report[1] == 0)
                {
                    for (int number = 1; number <= deck.Count && 3 + number < length; number++)
                    {
                        Now(number, report[3 + number] != 0);
                    }
                }
                else if (report[1] == 3 && length > 5)
                {
                    for (int i = 0; 5 + i < length && Array.IndexOf(deck.InputCodes, FirstKnobCode + i * 3) >= 0; i++)
                    {
                        if (report[4] == 0)
                        {
                            Now(FirstKnobCode + i * 3 + 1, report[5 + i] != 0);
                        }
                        else if (report[4] == 1)
                        {
                            int clicks = (sbyte)report[5 + i];
                            for (int click = 0; click < Math.Min(8, Math.Abs(clicks)); click++)
                            {
                                Tap(FirstKnobCode + i * 3 + (clicks < 0 ? 0 : 2));
                            }
                        }
                    }
                }
                return changes;
            }
        }

        static readonly HashSet<int> KnobTurnCodes = new() { 0x50, 0x51, 0x60, 0x61, 0x70, 0x71, 0x90, 0x91, 0xA0, 0xA1 };
    }
}
