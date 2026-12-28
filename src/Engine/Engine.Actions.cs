// What each action does when its key is pressed. The list people choose from is in Settings/ActionCatalog.cs.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    public partial class Engine
    {
        static void InBackground(Action work, AutoResetEvent after = null) => Task.Run(() =>
        {
            try
            {
                work();
            }
            catch (Exception error)
            {
                Program.LogError(error);
            }
            after?.Set();
        });

        /// <summary>Does what a key is set to do.</summary>
        public void RunAction(KeyDef key, bool inMacro = false)
        {
            try
            {
                switch (key.Type)
                {
                    case "app":
                        InBackground(() => Apps.Open(key["id"], key["target"], key["new"] == "1"), sampleNow);
                        break;
                    case "web":
                        {
                            var address = SystemActions.ParseWebAddress(key["url"]);
                            if (address != null)
                            {
                                SystemActions.OpenWithWindows(address.AbsoluteUri);
                            }
                            break;
                        }
                    case "path":
                        if (File.Exists(key["path"]) || Directory.Exists(key["path"]))
                        {
                            SystemActions.OpenWithWindows(key["path"]);
                        }
                        break;
                    case "cmd":
                        if (key["cmd"] != "")
                        {
                            SystemActions.RunCommand(key["cmd"]);
                        }
                        break;
                    case "sp.now":
                    case "sp.play":
                        Spotify.Toggle();
                        break;
                    case "sp.prev":
                        Spotify.Previous();
                        break;
                    case "sp.next":
                        Spotify.Next();
                        break;
                    case "sp.shuffle":
                        Spotify.ToggleShuffle();
                        break;
                    case "sp.repeat":
                        Spotify.CycleRepeat();
                        break;
                    case "sp.up":
                        InBackground(() => Audio.StepAppVolume("Spotify", key.Number("step", 5)), sampleNow);
                        break;
                    case "sp.down":
                        InBackground(() => Audio.StepAppVolume("Spotify", -key.Number("step", 5)), sampleNow);
                        break;
                    case "sp.mute":
                        InBackground(() => Audio.ToggleAppMute("Spotify"), sampleNow);
                        break;
                    case "sp.list":
                        {
                            var webAddress = WebPictures.SpotifyUri(key["url"]);
                            if (webAddress != null)
                            {
                                SystemActions.OpenWithWindows(webAddress);
                            }
                            break;
                        }
                    case "vol.up":
                        InBackground(() => Audio.StepVolume(0, key.Number("step", 5)), sampleNow);
                        break;
                    case "vol.down":
                        InBackground(() => Audio.StepVolume(0, -key.Number("step", 5)), sampleNow);
                        break;
                    case "vol.mute":
                        InBackground(() => Audio.ToggleMute(0), sampleNow);
                        break;
                    case "mic":
                        InBackground(() => Audio.ToggleMute(1), sampleNow);
                        break;
                    case "snip":
                        SystemActions.OpenWithWindows("ms-screenclip:");
                        break;
                    case "clip":
                        SystemActions.PressHotkey("Win+V");
                        break;
                    case "hotkey":
                        SystemActions.PressHotkey(key["keys"]);
                        break;
                    case "text":
                        SystemActions.TypeText(key["text"]);
                        break;
                    case "desktop":
                        SystemActions.PressHotkey("Win+D");
                        break;
                    case "taskmgr":
                        SystemActions.OpenWithWindows("taskmgr.exe");
                        break;
                    case "lock":
                        SystemActions.Lock();
                        break;
                    case "sleep":
                        InBackground(SystemActions.Sleep);
                        break;
                    case "timer":
                        if (!timers.Remove(key))
                        {
                            timers[key] = DateTime.UtcNow.AddMinutes(Math.Clamp(key.Number("min", 5), 1, 999));
                        }
                        break;
                    case "page.next":
                        if (!inMacro)
                        {
                            TurnPage(1);
                        }
                        break;
                    case "page.prev":
                        if (!inMacro)
                        {
                            TurnPage(-1);
                        }
                        break;
                    case "page.go":
                        {
                            int index = Config.Pages.FindIndex(page => page.Name == key["page"]);
                            if (index >= 0 && !inMacro)
                            {
                                if (index != PageIndex)
                                {
                                    previousPage = Page;
                                }
                                GoToPage(index);
                            }
                            break;
                        }
                    case "page.back":
                        if (!inMacro)
                        {
                            GoToPage(Math.Max(0, Config.Pages.IndexOf(previousPage)));
                        }
                        break;
                    case "macro":
                        if (!inMacro)
                        {
                            RunMacro(key);
                        }
                        break;
                    case { } type when type.StartsWith("obs."):
                        RunStreamAction(key, inMacro);
                        break;
                    case "code":
                        PressCode(key);
                        break;
                    case "dark":
                        if (!inMacro)
                        {
                            heldKey = null;
                            repeatTimer.Stop();
                            Array.Clear(isDown);
                            LightsOut("key");
                        }
                        break;
                    case "fx":
                        {
                            int index = Array.IndexOf(MacroKit.Effects.Names, Config.Effect) + 1;
                            if (Config.Picture == null && index == MacroKit.Effects.Names.Length - 1)
                            {
                                index++;
                            }
                            SetEffect(MacroKit.Effects.Names[index % MacroKit.Effects.Names.Length]);
                            break;
                        }
                    case "br.up":
                        SetBrightness(Config.Brightness + 10);
                        break;
                    case "br.down":
                        SetBrightness(Config.Brightness - 10);
                        break;
                }
            }
            catch (Exception error)
            {
                Program.LogError(error);
            }
        }

        /// <summary>Runs all keys of a page, one after the other.</summary>
        async void RunMacro(KeyDef key)
        {
            var page = Config.Pages.FirstOrDefault(newPage => newPage.Name == key["page"]);
            if (page == null)
            {
                return;
            }
            foreach (var keyDef in page.Keys.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToList())
            {
                RunAction(keyDef, true);
                await Task.Delay(Math.Clamp(key.Number("ms", 150), 0, 10000));
            }
        }

        public void SetBrightness(int percent)
        {
            Config.Brightness = Math.Clamp(percent, 10, 100);
            Deck.SetBrightness(Config.Brightness);
            Config.Save();
            PageChanged?.Invoke();
        }
    }
}
