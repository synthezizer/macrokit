// Lights out, waking up, and the MACROKIT intro.
using System;

namespace MacroKit
{
    public partial class Engine
    {
        // Once dark, the deck stays dark until a key on it is pressed (or the MacroKit window is opened)
        volatile bool isDark;
        long ignoreKeysUntil;
        DateTime darkSince;
        bool reconnectedWhileDark;   // the deck came back (pc sleep, replugged) while it was dark

        // the MACROKIT intro: when the deck starts up, is plugged in, or has been asleep for a while
        void PlayIntroOrSweep()
        {
            if (!Config.Animate || !Deck.Connected || Board.NoEffects)
            {
                SweepIn(55);
                return;
            }
            PlayIntro();
        }

        public void PlayIntro()
        {
            if (Board.NoEffects)
            {
                return;
            }
            sweepId++;
            sweeping = false;
            Array.Clear(lastSent);
            Effects.StartIntro();
            Update();
        }

        public void LightsOut(string why)
        {
            if (isDark)
            {
                return;
            }
            isDark = true;
            darkSince = DateTime.UtcNow;
            reconnectedWhileDark = false;
            ForgetPresses();
            Effects.EndIntro();
            Effects.Paused = true;
            Program.LogNote("dark (" + why + ")");
            Deck.SetDark(true);
        }

        public void WakeDeck(string why)
        {
            if (!isDark)
            {
                return;
            }
            isDark = false;
            ignoreKeysUntil = Environment.TickCount64 + 1000;
            Program.LogNote("awake (" + why + ")");
            Deck.SetDark(false);
            Effects.Paused = false;
            PageIndex = 0;
            pageBeforeAuto = -1;
            heldKey = null;
            if (reconnectedWhileDark || DateTime.UtcNow - darkSince > TimeSpan.FromMinutes(5))
            {
                PlayIntroOrSweep();
            }
            else
            {
                SweepIn(55);
            }
            PageChanged?.Invoke();   // always wake up on the first page
        }
    }
}
