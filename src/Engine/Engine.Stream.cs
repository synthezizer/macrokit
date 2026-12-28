// The stream keys: what they do, what they show, and the ready-made stream page. The connection to OBS itself is in Computer/Obs.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MacroKit
{
    public partial class Engine
    {
        public readonly Obs Obs = new();
        static readonly TimeSpan TimeToConfirm = TimeSpan.FromSeconds(3);
        readonly Dictionary<KeyDef, DateTime> askedAt = new();   // "go live" keys that wait for a second press

        bool IsAsking(KeyDef key) => askedAt.TryGetValue(key, out var asked) && DateTime.UtcNow - asked < TimeToConfirm;

        void RunStreamAction(KeyDef key, bool inMacro)
        {
            var now = Obs.Now;
            switch (key.Type)
            {
                case "obs.live":
                    if (!now.Connected)
                    {
                        break;
                    }
                    // going live by accident, or ending a stream by accident, is bad. So the first press only asks
                    if (key["ask"] == "1" && !inMacro && !IsAsking(key))
                    {
                        askedAt[key] = DateTime.UtcNow;
                        Update();
                        break;
                    }
                    askedAt.Remove(key);
                    TellObs(Obs.Tell("ToggleStream"));
                    break;
                case "obs.record":
                    TellObs(Obs.Tell("ToggleRecord"));
                    break;
                case "obs.pause":
                    if (now.Recording)
                    {
                        TellObs(Obs.Tell("ToggleRecordPause"));
                    }
                    break;
                case "obs.clip":
                    TellObs(Obs.SaveClip());
                    break;
                case "obs.camera":
                    TellObs(Obs.Tell("ToggleVirtualCam"));
                    break;
                case "obs.scene":
                    if (key["scene"] != "")
                    {
                        TellObs(Obs.ShowScene(key["scene"]));
                    }
                    break;
                case "obs.mute":
                    if (key["source"] != "")
                    {
                        TellObs(Obs.ToggleMute(key["source"]));
                    }
                    break;
                case "obs.source":
                    if (key["source"] != "")
                    {
                        TellObs(Obs.ToggleSource(key["source"]));
                    }
                    break;
            }
        }

        static async void TellObs(Task<string> request)
        {
            if (await request is { } problem)
            {
                Program.LogNote("obs, " + problem);
            }
        }

        // 1h02 and not 1:02, that could also be a minute
        static string Clock(TimeSpan time) => time.TotalHours >= 1 ? (int)time.TotalHours + "h" + time.ToString("mm") : time.ToString(@"m\:ss");

        void ShowStreamKey(KeyDef key, Face face)
        {
            var now = Obs.Now;
            if (!now.Connected)
            {
                face.Dim = true;
                face.Label = now.ShortProblem;
                return;
            }
            switch (key.Type)
            {
                case "obs.live":
                    if (IsAsking(key))
                    {
                        face.BigText = now.Live ? "end?" : "live?";
                        face.SmallText = "press again";
                    }
                    else if (now.Live)
                    {
                        face.BigText = now.Reconnecting ? "lost" : Clock(now.LiveTime);
                        face.SmallText = now.Reconnecting ? "retrying" : "LIVE";
                        face.RunningMark = "on";
                    }
                    break;
                case "obs.record":
                    if (now.Recording)
                    {
                        face.BigText = Clock(now.RecordingTime);
                        face.SmallText = now.RecordingPaused ? "PAUSED" : "REC";
                        face.RunningMark = now.RecordingPaused ? null : "on";
                    }
                    break;
                case "obs.pause":
                    face.Glyph = now.RecordingPaused ? "play" : "pause";
                    face.Dim = !now.Recording;
                    break;
                case "obs.clip":
                    if (DateTime.UtcNow - Obs.ClipSavedAt < TimeSpan.FromSeconds(2))
                    {
                        face.BigText = "saved";
                    }
                    else
                    {
                        face.Dim = !now.ClipsReady;
                        face.Label = now.ClipsReady ? null : now.ClipsPossible ? "start clips" : "not set up";
                    }
                    break;
                case "obs.camera":
                    face.Dim = !now.VirtualCamera;
                    break;
                case "obs.health":
                    face.Dim = !now.Live;
                    if (now.Live)
                    {
                        face.BigText = now.DroppedPercent.ToString(now.DroppedPercent is > 0 and < 10 ? "0.0" : "0") + "%";
                        face.SmallText = "DROPPED";
                    }
                    break;
                case "obs.scene":
                    face.Label = key["scene"] == "" ? "pick scene" : key["scene"];
                    face.Dim = !now.Scenes.Contains(key["scene"], StringComparer.OrdinalIgnoreCase);
                    face.RunningMark = key["scene"] != "" && now.Scene.Equals(key["scene"], StringComparison.OrdinalIgnoreCase) ? "on" : null;
                    break;
                case "obs.mute":
                    {
                        bool known = now.Muted.TryGetValue(key["source"], out bool muted);
                        face.Glyph = muted ? "microphone-slash" : "microphone";
                        face.Dim = !known || muted;
                        face.Label = key["source"] == "" ? "pick sound" : known ? key["source"] : "not in obs";
                        break;
                    }
                case "obs.source":
                    face.Dim = !now.Sources.TryGetValue(key["source"], out var item) || !item.shown;
                    face.Label = key["source"] == "" ? "pick source" : key["source"];
                    break;
            }
        }

        /// <summary>Adds a page with the usual stream keys and the user's own scenes, and opens it.</summary>
        public void AddStreamPage(string name)
        {
            var free = Enumerable.Range(0, Board.GridCount).Where(Board.CanPress).ToArray();
            var keys = Presets.StreamKeys(Obs.Now, free.Length - 2);   // two for the page keys
            var page = new Page { Name = name };
            for (int i = 0; i < keys.Count; i++)
            {
                page.Keys[free[i]] = keys[i];
            }
            Config.Pages.Add(page);
            Config.Save();
            GoToPage(Config.Pages.Count - 1);
        }
    }
}
