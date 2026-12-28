// Tells tap, double tap and hold apart.
using System;
using System.Windows.Threading;

namespace MacroKit
{
    public partial class Engine
    {
        void OnDeckKey(int keyIndex, bool pressed)
        {
            // the press that wakes the deck does nothing else
            // In standby the deck keeps the first "down" for itself and only reports the "up", so either one wakes it.
            if (isDark)
            {
                WakeDeck("key");
                return;
            }
            // a double tap while it lights up must not trigger anything
            if (pressed && Environment.TickCount64 < ignoreKeysUntil)
            {
                return;
            }
            if (pressed)
            {
                Effects.EndIntro();   // no need to sit through the intro
            }
            if (Config.FlipRows && keyIndex < Board.GridCount)
            {
                keyIndex = (Board.Rows - 1 - keyIndex / Board.Cols) * Board.Cols + keyIndex % Board.Cols;
            }
            if (keyIndex >= Board.Count)
            {
                return;
            }
            isDown[keyIndex] = pressed;
            if (pressed)
            {
                if (Config.Animate)
                {
                    Effects.Press(keyIndex);
                }
                KeyDown(keyIndex);
            }
            else
            {
                heldKey = null;
                repeatTimer.Stop();
                KeyUp(keyIndex);
            }
            Update();
        }

        // ---- tap, double tap, hold ----
        // A key with only a tap action runs the moment it goes down. With a double tap or hold action it has to wait and see.
        public const int HoldMs = 450, DoubleMs = 250;

        // Tapped = released once, a second tap may follow
        class Press
        {
            public KeyDef Key, OnRelease;
            public bool HasRun, WaitingForSecondTap;
            public DispatcherTimer Timer;
        }

        readonly Press[] presses = new Press[Boards.MaxKeys];

        void ForgetPresses()
        {
            for (int index = 0; index < Boards.MaxKeys; index++)
            {
                presses[index]?.Timer?.Stop();
                presses[index] = null;
            }
        }

        void StartPressTimer(int keyIndex, Press press, int milliseconds)
        {
            press.Timer?.Stop();
            press.Timer = new DispatcherTimer(DispatcherPriority.Input, uiThread) { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            press.Timer.Tick += (_, _) =>
            {
                press.Timer.Stop();
                if (presses[keyIndex] == press)
                {
                    OnPressTimer(keyIndex, press);
                    Update();
                }
            };
            press.Timer.Start();
        }

        void OnPressTimer(int keyIndex, Press press)
        {
            if (press.WaitingForSecondTap)
            {
                RunWaitingTap(keyIndex);
                return;
            }   // no second tap came
            if (press.Key.Hold != null && Config.Animate)
            {
                Effects.Press(keyIndex);   // shows that the hold has worked
            }
            RunWhileDown(press, press.Key.Hold ?? press.Key);
        }

        void RunWaitingTap(int keyIndex)
        {
            var press = presses[keyIndex];
            press.Timer.Stop();
            presses[keyIndex] = null;
            RunAction(press.Key);
        }

        // the key is still down here
        void RunWhileDown(Press press, KeyDef key)
        {
            press.HasRun = true;
            // these switch the deck off, so they act on release: otherwise their own release would wake it again
            if (key.Type is "dark" or "lock" or "sleep")
            {
                press.OnRelease = key;
                return;
            }
            RunAction(key);
            if (key.Type is "vol.up" or "vol.down" or "sp.up" or "sp.down" or "br.up" or "br.down")
            {
                heldKey = key;
                repeatTimer.Interval = TimeSpan.FromMilliseconds(380);
                repeatTimer.Start();
            }
        }

        /// <summary>A key was pressed.</summary>
        void KeyDown(int keyIndex)
        {
            // a tap still waiting on another key goes first, so quick presses keep their order
            for (int index = 0; index < Boards.MaxKeys; index++)
            {
                if (index != keyIndex && presses[index]?.WaitingForSecondTap == true)
                {
                    RunWaitingTap(index);
                }
            }
            if (isDark)
            {
                return;
            }
            var was = presses[keyIndex];
            Page.Keys.TryGetValue(keyIndex, out var def);
            if (was?.WaitingForSecondTap == true && (was.Key != def || def.Double == null))
            {
                RunWaitingTap(keyIndex);
                if (isDark)
                {
                    return;
                }
                was = null;
                Page.Keys.TryGetValue(keyIndex, out def);
            }
            was?.Timer?.Stop();
            presses[keyIndex] = null;
            if (def == null)
            {
                return;
            }
            var press = presses[keyIndex] = new Press { Key = def };
            if (was?.WaitingForSecondTap == true)
            {
                RunWhileDown(press, def.Double);
            }
            else if (def.Double == null && def.Hold == null)
            {
                RunWhileDown(press, def);
            }
            else
            {
                StartPressTimer(keyIndex, press, HoldMs);
            }
        }

        /// <summary>A key was let go.</summary>
        void KeyUp(int keyIndex)
        {
            var press = presses[keyIndex];
            if (press == null || press.WaitingForSecondTap)
            {
                return;
            }
            press.Timer?.Stop();
            if (!press.HasRun && press.Key.Double != null)
            {
                press.WaitingForSecondTap = true;
                StartPressTimer(keyIndex, press, DoubleMs);
                return;
            }
            presses[keyIndex] = null;
            if (!press.HasRun)
            {
                RunAction(press.Key);
            }
            else if (press.OnRelease != null)
            {
                RunAction(press.OnRelease);
            }
        }
    }
}
