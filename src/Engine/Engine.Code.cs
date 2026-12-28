// Keeps track of all keys with code on them. Nothing in here runs unless "advanced" is on in the settings.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    public partial class Engine
    {
        readonly Dictionary<KeyDef, CodeKey> codeKeys = new();
        volatile CodeKey[] watchedCode = { };   // the ones with parts that run by themselves
        bool starting;
        int updateWaiting;

        public double CpuPercent => Math.Round(readings.Cpu * 100);
        public double RamPercent => Math.Round(readings.Ram * 100);

        /// <summary>The code on a key, or null if it has none that may run.</summary>
        public CodeKey CodeOn(KeyDef key) => codeKeys.GetValueOrDefault(key);

        void StartWatchingCode()
        {
            starting = true;
            RefreshCode();
            starting = false;
            new Thread(() =>
            {
                while (true)
                {
                    foreach (var code in watchedCode)
                    {
                        code.CheckMoments(DateTime.UtcNow);
                    }
                    Thread.Sleep(500);
                }
            })
            {
                IsBackground = true,
                Name = "code"
            }.Start();
        }

        /// <summary>Picks up new and changed code, and stops code whose key is gone.</summary>
        void RefreshCode()
        {
            var keys = !Config.Advanced ? new HashSet<KeyDef>() :
                Config.Pages.SelectMany(page => page.Keys.Values).SelectMany(key => key.AllActions()).Where(key => key.Type == "code").ToHashSet();
            if (keys.Count == 0 && codeKeys.Count == 0)
            {
                return;
            }
            bool changed = false;
            foreach (var (key, code) in codeKeys.ToList())
            {
                if (!keys.Contains(key) || code.Source != key["code"])
                {
                    code.StopAll();
                    codeKeys.Remove(key);
                    changed = true;
                }
            }
            foreach (var key in keys)
            {
                if (codeKeys.ContainsKey(key))
                {
                    continue;
                }
                var code = codeKeys[key] = new CodeKey(this, key["code"]);
                changed = true;
                if (starting)
                {
                    code.RunAtStart();
                }
            }
            if (changed)
            {
                watchedCode = codeKeys.Values.Where(code => code.Program.ByItself.Count > 0).ToArray();
            }
        }

        // values that take time to look up are only kept fresh while some code uses them
        bool CodeUses(params string[] names) => codeKeys.Values.Any(code => code.Program.Names.Overlaps(names));

        void PressCode(KeyDef key)
        {
            RefreshCode();
            CodeOn(key)?.Press();
        }

        /// <summary>Stops everything that is running right now. "every" and "when" parts start again when they are due.</summary>
        public void StopCode()
        {
            foreach (var code in codeKeys.Values)
            {
                code.StopAll();
            }
        }

        /// <summary>Asks for a fresh look at the keys, from any thread. Many requests in a row become one.</summary>
        public void UpdateSoon()
        {
            if (Interlocked.Exchange(ref updateWaiting, 1) == 0)
            {
                uiThread.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
                {
                    updateWaiting = 0;
                    Update();
                });
            }
        }

        /// <summary>Commands that change MacroKit itself have to run on the window's thread.</summary>
        public Task DoFromCode(string command, string text) => uiThread.InvokeAsync(() =>
        {
            switch (command)
            {
                case "page":
                    int index = Config.Pages.FindIndex(page => page.Name.Equals(text, StringComparison.OrdinalIgnoreCase));
                    if (index < 0)
                    {
                        throw new MacroError("there is no page \"" + text + "\"");
                    }
                    if (index != PageIndex)
                    {
                        previousPage = Page;
                        GoToPage(index);
                    }
                    break;
                case "effect":
                    if (!MacroKit.Effects.Names.Contains(text))
                    {
                        throw new MacroError("there is no effect \"" + text + "\"");
                    }
                    SetEffect(text);
                    break;
                case "brightness":
                    SetBrightness((int)Math.Clamp(MacroExpression.ToNumber(text), 10, 100));
                    break;
                case "do":
                    var key = ActionCatalog.New((MacroProgram.ActionNamed(text) ?? throw new MacroError("there is no action \"" + text + "\"")).Id);
                    key["ask"] = "0";   // code can't press twice
                    if (key.Type.StartsWith("obs.") && !Obs.Now.Connected)
                    {
                        throw new MacroError("obs is not connected");
                    }
                    RunAction(key);
                    break;
                default:
                    throw new MacroError("there is no command \"" + command + "\"");
            }
        }).Task;

        // a longer text is easier to read in two lines: break it at the space closest to the middle
        static string InTwoLines(string text)
        {
            if (text == null || text.Length <= 9 || text.Contains('\n') || !text.Contains(' '))
            {
                return text;
            }
            int middle = Enumerable.Range(0, text.Length).Where(i => text[i] == ' ').MinBy(i => Math.Abs(i - text.Length / 2));
            return text[..middle] + "\n" + text[(middle + 1)..];
        }

        // what a key with code shows
        void ShowCode(KeyDef key, Face face)
        {
            var code = CodeOn(key);
            if (code == null)
            {
                face.Dim = true;   // "advanced" is off
                return;
            }
            if (code.Problem != null)
            {
                face.Glyph = "code";
                face.Label = "error";
                return;
            }
            face.Glyph = code.Icon ?? face.Glyph;
            face.BigText = InTwoLines(code.Shown);
            face.Level = code.Bar;
            if (face.BigText == null || face.BigText.Contains('\n'))
            {
                face.Label = code.Note;
            }
            else
            {
                face.SmallText = code.Note;
            }
            if (code.IsRunning && code.Bar < 0)
            {
                face.RunningMark = "on";
            }
        }
    }
}
