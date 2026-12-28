// The background helper: a second, tiny MacroKit without a window. It waits next to the real one and starts it again after a crash.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace MacroKit
{
    /// <summary>Starts MacroKit again when it stops without being told to.</summary>
    static class Helper
    {
        const int MaxRestarts = 3;   // within RestartWindow; more than that means it crashes every time
        static readonly TimeSpan RestartWindow = TimeSpan.FromMinutes(10);

        /// <summary>Called by the real MacroKit: starts a helper that watches it.</summary>
        public static void Start(string[] args)
        {
            try
            {
                Launch(new[] { "--helper", Environment.ProcessId.ToString() }.Concat(DataFolder(args))).Dispose();
            }
            catch (Exception error)
            {   // MacroKit works without its helper too
                Program.LogError(error);
            }
        }

        /// <summary>The helper itself. Returns when MacroKit was quit normally.</summary>
        public static void Run(string[] args)
        {
            var restarts = new Queue<DateTime>();
            var macrokit = Process.GetProcessById(int.Parse(args[Array.IndexOf(args, "--helper") + 1]));
            _ = macrokit.SafeHandle;   // hold on to it now, or Windows won't tell how it ended
            while (true)
            {
                macrokit.WaitForExit();
                int code = macrokit.ExitCode;
                macrokit.Dispose();
                if (code == 0 || GetSystemMetrics(ShuttingDown) != 0)
                {
                    return;
                }
                while (restarts.Count > 0 && DateTime.UtcNow - restarts.Peek() > RestartWindow)
                {
                    restarts.Dequeue();
                }
                if (restarts.Count == MaxRestarts)
                {
                    Program.LogNote("helper: stopped again (code " + code + "), giving up");
                    return;
                }
                restarts.Enqueue(DateTime.UtcNow);
                Program.LogNote("helper: macrokit stopped (code " + code + "), starting it again");
                macrokit = Launch(new[] { "--hidden", "--restarted" }.Concat(DataFolder(args)));
            }
        }

        static Process Launch(IEnumerable<string> args) =>
            Process.Start(new ProcessStartInfo(Environment.ProcessPath, args) { UseShellExecute = false });

        // "--data <folder>" has to be passed on, so the right settings are used
        static IEnumerable<string> DataFolder(string[] args) =>
            args.Contains("--data") ? new[] { "--data", Config.Folder } : Array.Empty<string>();

        const int ShuttingDown = 0x2000;
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    }
}
