// Things MacroKit does with the PC itself: open files, press keys, lock, sleep, start with Windows, read CPU and memory load.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Input;
using Microsoft.Win32;

namespace MacroKit
{
    /// <summary>Things to do with the PC itself.</summary>
    public static class SystemActions
    {
        public static void OpenWithWindows(string what, string args = "") =>
            Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true });

        public static void RunCommand(string line)
        {
            line = Environment.ExpandEnvironmentVariables(line.Trim());
            var match = Regex.Match(line, "^(\"([^\"]+)\"|\\S+)\\s*(.*)$");
            if (match.Success)
            {
                OpenWithWindows(match.Groups[2].Success ? match.Groups[2].Value : match.Groups[1].Value, match.Groups[3].Value);
            }
        }

        public static Uri ParseWebAddress(string text)
        {
            text = (text ?? "").Trim();
            if (text == "")
            {
                return null;
            }
            if (!text.Contains("://"))
            {
                text = "https://" + text;
            }
            return Uri.TryCreate(text, UriKind.Absolute, out var address) && (address.Scheme == "https" || address.Scheme == "http") ? address : null;
        }

        public static string DefaultBrowserName()
        {
            try
            {
                using var registryKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice");
                var id = registryKey?.GetValue("ProgId") as string ?? "";
                foreach (var (part, name) in new[] { ("Chrome", "Google Chrome"), ("Firefox", "Firefox"), ("MSEdge", "Microsoft Edge"), ("Arc", "Arc"), ("Vivaldi", "Vivaldi"), ("Zen", "Zen") })
                {
                    if (id.Contains(part, StringComparison.OrdinalIgnoreCase))
                    {
                        return name;
                    }
                }
            }
            catch { }
            return "Google Chrome";
        }

        // ---- priority ----
        /// <summary>Lets MacroKit go before other apps, so keys react at once while a game uses the whole PC.</summary>
        public static void RaisePriority()
        {
            try
            {
                using var self = Process.GetCurrentProcess();
                self.PriorityClass = ProcessPriorityClass.High;
            }
            catch (Exception error)
            {
                Program.LogError(error);
            }
        }

        /// <summary>For the thread that calls it: only work when nothing else needs the processor, even with the high priority above.</summary>
        public static void LowerThisThread() => SetThreadPriority(GetCurrentThread(), BackgroundMode);

        const int BackgroundMode = 0x10000;
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr thread, int priority);

        // ---- start with windows ----
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool Autostart
        {
            get
            {
                using var registryKey = Registry.CurrentUser.OpenSubKey(RunKey);
                return registryKey?.GetValue("MacroKit") != null;
            }
            set
            {
                using var registryKey = Registry.CurrentUser.CreateSubKey(RunKey);
                if (value)
                {
                    registryKey.SetValue("MacroKit", "\"" + Environment.ProcessPath + "\" --hidden");
                }
                else
                {
                    registryKey.DeleteValue("MacroKit", false);
                }
            }
        }

        // the exe was moved or replaced: point the existing entry at this one
        public static void RepairAutostart()
        {
            try
            {
                using var registryKey = Registry.CurrentUser.OpenSubKey(RunKey);
                if (registryKey?.GetValue("MacroKit") is string text && !File.Exists(text.Split('"') is { Length: > 1 } parts ? parts[1] : text))
                {
                    Autostart = true;
                }
            }
            catch { }
        }

        /// <summary>The name of another deck app that is running, since two apps can't share one deck. Null = none.</summary>
        // the decks' own apps, by process name
        public static string OtherDeckApp()
        {
            string found = null;
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    var name = process.ProcessName.Replace(" ", "");
                    if (name.Contains("fifine", StringComparison.OrdinalIgnoreCase))
                    {
                        found = "the fifine app";
                    }
                    else if (name.StartsWith("StreamDock", StringComparison.OrdinalIgnoreCase))
                    {
                        found = "Stream Dock";
                    }
                    else if (name.Equals("StreamDeck", StringComparison.OrdinalIgnoreCase))
                    {
                        found = "Stream Deck";
                    }
                }
            }
            return found;
        }

        // ---- load ----
        static ulong lastIdle, lastBusy;

        public static double CpuLoad()
        {
            GetSystemTimes(out var idle, out var kernel, out var user);
            ulong busy = kernel + user, idleChange = idle - lastIdle, busyChange = busy - lastBusy;
            lastIdle = idle;
            lastBusy = busy;
            return busyChange == 0 ? 0 : Math.Clamp(1.0 - (double)idleChange / busyChange, 0, 1);
        }

        public static double MemoryLoad()
        {
            var memory = new MEM { len = 64 };
            GlobalMemoryStatusEx(ref memory);
            return memory.load / 100.0;
        }

        // ---- keyboard ----
        /// <summary>Presses keys as if typed, for example "ctrl+shift+m".</summary>
        public static void PressHotkey(string combo)
        {
            var vks = new List<ushort>();
            foreach (var part in combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                switch (part.ToLowerInvariant())
                {
                    case "ctrl":
                        vks.Add(0x11);
                        break;
                    case "shift":
                        vks.Add(0x10);
                        break;
                    case "alt":
                        vks.Add(0x12);
                        break;
                    case "win":
                        vks.Add(0x5B);
                        break;
                    default:
                        if (Enum.TryParse<Key>(part, true, out var key))
                        {
                            vks.Add((ushort)KeyInterop.VirtualKeyFromKey(key));
                        }
                        break;
                }
            }
            var inputs = vks.Select(code => MakeKeyInput(code, '\0', false)).Concat(Enumerable.Reverse(vks).Select(code => MakeKeyInput(code, '\0', true))).ToArray();
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        }

        public static void TypeText(string text)
        {
            var inputs = text.SelectMany(letter => new[] { MakeKeyInput(0, letter, false), MakeKeyInput(0, letter, true) }).ToArray();
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        }

        static INPUT MakeKeyInput(ushort virtualKey, char uni, bool release)
        {
            uint f = release ? 2u : 0;
            if (uni != 0)
            {
                f |= 4;
            }
            if (virtualKey is >= 0x21 and <= 0x2E or 0x5B or >= 0xA6 and <= 0xB7)
            {
                f |= 1;
            }
            return new INPUT { type = 1, vk = virtualKey, scan = uni != 0 ? uni : (ushort)MapVirtualKey(virtualKey, 0), flags = f };
        }

        public static void Lock() => LockWorkStation();
        public static void Sleep() => System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false);

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT
        {
            public uint type;
            int pad;
            public ushort vk, scan;
            public uint flags, time;
            public IntPtr extra;
            long pad2;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MEM
        {
            public uint len, load;
            public ulong a, b, c, d, e, f, g;
        }

        [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] i, int s);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint c, uint t);
        [DllImport("user32.dll")] static extern bool LockWorkStation();
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong i, out ulong k, out ulong u);
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    }
}
