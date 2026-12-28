// The code on one key: its values, what it shows, what is running, and what its commands really do to the PC.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    /// <summary>One key with code on it.</summary>
    public class CodeKey : IMacroWorld
    {
        public readonly string Source;
        public readonly MacroProgram Program;
        // what the key shows, filled in by show, note, bar and icon
        public volatile string Shown, Note, Icon;
        public double Bar = -1;

        readonly Engine engine;
        readonly ConcurrentDictionary<string, object> values = new();
        readonly Dictionary<MacroBlock, CancellationTokenSource> running = new();   // also the lock for itself
        readonly Dictionary<MacroBlock, DateTime> nextTime = new();
        readonly Dictionary<MacroBlock, bool> wasTrue = new();
        volatile string failure;
        string lastLogged;

        public CodeKey(Engine engine, string source)
        {
            this.engine = engine;
            Source = source;
            Program = new MacroProgram(source);
        }

        /// <summary>What went wrong, in plain words. Null = nothing.</summary>
        public string Problem => Program.Error?.Text ?? failure;

        public bool IsRunning
        {
            get
            {
                lock (running)
                {
                    return running.ContainsKey(Program.OnPress);
                }
            }
        }

        // ---- starting and stopping ----
        /// <summary>The key was pressed. Pressing it again while its code runs stops the code.</summary>
        public void Press()
        {
            lock (running)
            {
                if (running.TryGetValue(Program.OnPress, out var current))
                {
                    current.Cancel();
                    return;
                }
            }
            Start(Program.OnPress);
        }

        /// <summary>Runs the press part from the top, also if it is still running.</summary>
        public void Restart()
        {
            lock (running)
            {
                if (running.Remove(Program.OnPress, out var current))
                {
                    current.Cancel();
                }
            }
            Start(Program.OnPress);
        }

        public void StopAll()
        {
            lock (running)
            {
                foreach (var current in running.Values)
                {
                    current.Cancel();
                }
            }
        }

        public void RunAtStart()
        {
            foreach (var block in Program.ByItself.Where(block => block.Moment == MacroMoment.Start))
            {
                Start(block);
            }
        }

        /// <summary>Looks whether an "every" or "when" part is due. Called twice a second.</summary>
        public void CheckMoments(DateTime now)
        {
            if (Program.Error != null)
            {
                return;
            }
            foreach (var block in Program.ByItself)
            {
                if (block.Moment == MacroMoment.Every && (!nextTime.TryGetValue(block, out var due) || now >= due))
                {
                    nextTime[block] = now + block.Every;
                    Start(block);
                }
                else if (block.Moment == MacroMoment.When)
                {
                    bool isTrue;
                    try
                    {
                        isTrue = MacroExpression.IsYes(block.When.Work(new MacroRunner(this, values, default).ValueOf));
                    }
                    catch (Exception error)
                    {
                        Fail(new MacroError(error.Message, block.Line));
                        continue;
                    }
                    // the first look only remembers: "when" means the moment it becomes true
                    if (isTrue && wasTrue.TryGetValue(block, out bool before) && !before)
                    {
                        Start(block);
                    }
                    wasTrue[block] = isTrue;
                }
            }
        }

        void Start(MacroBlock block)
        {
            if (Program.Error != null || block.Steps.Count == 0)
            {
                return;
            }
            var stop = new CancellationTokenSource();
            lock (running)
            {
                if (!running.TryAdd(block, stop))
                {
                    return;   // still busy from the last time
                }
            }
            Task.Run(async () =>
            {
                try
                {
                    await new MacroRunner(this, values, stop.Token).Run(block.Steps);
                    failure = null;
                }
                catch (OperationCanceledException) { }
                catch (Exception error)
                {
                    Fail(error);
                }
                lock (running)
                {
                    if (running.GetValueOrDefault(block) == stop)
                    {
                        running.Remove(block);
                    }
                }
                engine.UpdateSoon();
            });
            engine.UpdateSoon();
        }

        void Fail(Exception error)
        {
            failure = error is MacroError known ? known.Text : error.Message;
            if (failure != lastLogged)
            {
                lastLogged = failure;   // once, not every few seconds
                MacroKit.Program.LogNote("code on a key, " + failure);
            }
            engine.UpdateSoon();
        }

        // ---- what code can see ----
        public object Look(string name)
        {
            var now = DateTime.Now;
            var track = engine.Spotify.Now;
            return name switch
            {
                "time" => now.ToString("HH:mm", CultureInfo.InvariantCulture),
                "date" => now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "day" => now.DayOfWeek.ToString().ToLowerInvariant(),
                "hour" => (double)now.Hour,
                "minute" => (double)now.Minute,
                "second" => (double)now.Second,
                "app" => Path.GetFileNameWithoutExtension(Apps.Foreground()?.Path ?? "").ToLowerInvariant(),
                "volume" => (double)Audio.GetVolume(0),
                "muted" => Audio.GetMute(0),
                "mic_muted" => Audio.GetMute(1),
                "cpu" => engine.CpuPercent,
                "ram" => engine.RamPercent,
                "song" => track.Title ?? "",
                "artist" => track.Artist ?? "",
                "playing" => track.Playing,
                "live" => engine.Obs.Now.Live,
                "recording" => engine.Obs.Now.Recording,
                "scene" => engine.Obs.Now.Scene,
                _ => ""
            };
        }

        // ---- what code can do ----
        public async Task Do(string command, string text, CancellationToken stop)
        {
            text = text.Trim();
            switch (command)
            {
                case "show":
                    Shown = text == "" ? null : text.Replace("\\n", "\n");
                    engine.UpdateSoon();
                    break;
                case "note":
                    Note = text == "" ? null : text;
                    engine.UpdateSoon();
                    break;
                case "bar":
                    Bar = text == "" ? -1 : Math.Clamp(MacroExpression.ToNumber(text) / 100, 0, 1);
                    engine.UpdateSoon();
                    break;
                case "icon":
                    if (text != "" && !Draw.Names.Contains(text))
                    {
                        throw new MacroError("there is no icon \"" + text + "\"");
                    }
                    Icon = text == "" ? null : text;
                    engine.UpdateSoon();
                    break;
                case "open":
                    Open(text);
                    break;
                case "press":
                    SystemActions.PressHotkey(MacroProgram.Hotkey(text) ?? throw new MacroError("\"" + text + "\" is not a key MacroKit knows"));
                    break;
                case "type":
                    SystemActions.TypeText(text.Replace("\\n", "\r"));
                    break;
                case "volume":
                    SetVolume(text);
                    break;
                case "scene":
                    if (await engine.Obs.ShowScene(text) is { } problem)
                    {
                        throw new MacroError(problem);
                    }
                    break;
                case "mic":
                    {
                        bool muted = Audio.GetMute(1);
                        bool wanted = text.ToLowerInvariant() switch
                        {
                            "mute" => true,
                            "unmute" => false,
                            "toggle" => !muted,
                            _ => throw new MacroError("write mic mute, mic unmute or mic toggle")
                        };
                        if (muted != wanted)
                        {
                            Audio.ToggleMute(1);
                        }
                        break;
                    }
                default:
                    await engine.DoFromCode(command, text);
                    break;
            }
        }

        static void SetVolume(string text)
        {
            if (text.ToLowerInvariant() is "mute" or "unmute")
            {
                if (Audio.GetMute(0) != text.Equals("mute", StringComparison.OrdinalIgnoreCase))
                {
                    Audio.ToggleMute(0);
                }
                return;
            }
            int number = (int)Math.Clamp(MacroExpression.ToNumber(text), -100, 100);
            bool step = text.StartsWith('+') || text.StartsWith('-');
            Audio.StepVolume(0, step ? number : number - Audio.GetVolume(0));
        }

        // an app by name, or a file, folder or website. An app that is already open comes to the front
        static void Open(string text)
        {
            var target = Environment.ExpandEnvironmentVariables(text.Trim('"'));
            if (File.Exists(target) || Directory.Exists(target))
            {
                SystemActions.OpenWithWindows(target);
                return;
            }
            var app = Apps.All.FirstOrDefault(entry => entry.Name.Equals(target, StringComparison.OrdinalIgnoreCase))
                ?? Apps.All.FirstOrDefault(entry => entry.Name.StartsWith(target, StringComparison.OrdinalIgnoreCase))
                ?? Apps.All.FirstOrDefault(entry => entry.Name.Contains(target, StringComparison.OrdinalIgnoreCase));
            if (app != null)
            {
                // Apps.Open would minimize an app that is already in front, which is right for a key but not for code
                if (!Apps.Matches(Apps.Foreground(), app.Id, app.Target))
                {
                    Apps.Open(app.Id, app.Target, false);
                }
                return;
            }
            var address = target.Contains('.') && !target.Contains(' ') ? SystemActions.ParseWebAddress(target) : null;
            SystemActions.OpenWithWindows((address ?? throw new MacroError("can't find an app, file or website \"" + text + "\"")).AbsoluteUri);
        }

        // Values are handed over as PowerShell variables and never pasted into the command,
        // so a song title or file name with odd signs in it can't turn into a command of its own.
        public async Task<string> PowerShell(string script, IReadOnlyDictionary<string, object> values, bool wantAnswer, CancellationToken stop)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = wantAnswer,
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            };
            var before = new StringBuilder(wantAnswer ? "[Console]::OutputEncoding = [Text.Encoding]::UTF8; " : "");
            foreach (var (name, value) in values)
            {
                if (script.Contains("$" + name, StringComparison.OrdinalIgnoreCase))
                {
                    start.Environment["MACROKIT_" + name] = MacroExpression.ToText(value);
                    before.Append("$" + name + " = $env:MACROKIT_" + name + "; ");
                }
            }
            if (wantAnswer)
            {
                start.StandardOutputEncoding = Encoding.UTF8;
            }
            foreach (var part in new[] { "-NoProfile", "-NonInteractive", "-Command", before + script })
            {
                start.ArgumentList.Add(part);
            }
            using var process = Process.Start(start);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            if (wantAnswer)
            {
                limit.CancelAfter(TimeSpan.FromSeconds(30));
            }
            try
            {
                var answer = wantAnswer ? await process.StandardOutput.ReadToEndAsync(limit.Token) : null;
                await process.WaitForExitAsync(limit.Token);
                return process.ExitCode == 0 ? answer : throw new MacroError("the command failed. Try it in a PowerShell window to see why");
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill();
                }
                catch { }
                stop.ThrowIfCancellationRequested();
                throw new MacroError("the command took longer than 30 seconds");
            }
        }
    }
}
