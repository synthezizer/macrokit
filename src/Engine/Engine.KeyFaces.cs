// Decides what every key shows right now, and sends the keys that changed to the deck.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    public partial class Engine
    {
        public void ClearTonedIcons() => tonedIcons.Clear();

        // ---- faces ----
        int sweepId;
        bool sweeping;

        // a diagonal sweep of accent colour that leaves the new page behind it
        async void SweepIn(int delay)
        {
            int mySweep = ++sweepId;
            Array.Clear(lastSent);
            Effects.EndIntro();
            if (EffectIsOn)
            {
                sweeping = false;
                Update();
                Effects.SendAll();
                if (Config.Animate)
                {
                    Effects.Sweep();
                }
                return;
            }
            if (!Config.Animate || !Deck.Connected)
            {
                sweeping = false;
                Update();
                return;
            }
            sweeping = true;
            Update();
            var solid = Draw.SolidPixels(Draw.Accent);
            var board = Board;
            for (int step = 0; step < board.Cols + board.Rows; step++)
            {
                for (int index = 0; index < board.GridCount; index++)
                {
                    int diagonal = index % board.Cols + index / board.Cols;
                    if (diagonal == step)
                    {
                        Deck.DrawKey(board, index, solid);
                    }
                    else if (diagonal == step - 1)
                    {
                        Deck.DrawKey(board, index, Draw.RenderPixels(Faces[index], isDown[index]));
                    }
                }
                await Task.Delay(delay);
                if (mySweep != sweepId || board != Board)
                {
                    return;
                }
            }
            sweeping = false;
            Array.Clear(lastSent);
            Update();
        }

        const int TitleChars = 12;
        bool scrolling;

        string ScrollTitle(string text)
        {
            if (!Draw.UsesPixelIcons || text.Length <= TitleChars)
            {
                return text;
            }
            scrolling = true;
            int total = text.Length + 3, offset = (int)(Environment.TickCount64 / 350 % (total + 5));
            return (text + "   " + text).Substring(Math.Max(0, offset - 5), TitleChars);
        }

        /// <summary>Works out what every key should show and sends only what changed.</summary>
        public void Update()
        {
            RefreshCode();
            Draw.Mono = Config.Mono;
            var types = Page.Keys.Values.SelectMany(key => key.AllActions()).Select(key => key.Type).ToHashSet();
            var wanted = new HashSet<string>();
            if (types.Any(t => t.StartsWith("vol.")))
            {
                wanted.Add("vol");
            }
            if (types.Contains("mic"))
            {
                wanted.Add("mic");
            }
            if (types.Overlaps(new[] { "sp.up", "sp.down", "sp.mute" }))
            {
                wanted.Add("spvol");
            }
            if (types.Contains("cpu") || types.Contains("ram") || CodeUses("cpu", "ram"))
            {
                wanted.Add("load");
            }
            if (types.Contains("app"))
            {
                wanted.Add("app");
            }
            if (Config.Pages.Any(page => page.AppId != null))
            {
                wanted.Add("auto");
            }
            bool fresh = !wanted.IsSubsetOf(needed);
            needed = wanted;
            if (fresh)
            {
                sampleNow.Set();
            }
            bool needsSpotify = CurrentEffect == "cover" || types.Any(t => t.StartsWith("sp.")) || CodeUses("song", "artist", "playing");
            if (needsSpotify && !Spotify.Wanted)
            {
                Spotify.Wanted = true;
                Spotify.Refresh();
            }
            else
            {
                Spotify.Wanted = needsSpotify;
            }

            // all pages count, so the first press on a stream page finds a connection that is ready
            Obs.Wanted = Config.Pages.SelectMany(page => page.Keys.Values).SelectMany(key => key.AllActions()).Any(key => key.Type.StartsWith("obs."))
                || CodeUses("live", "recording", "scene") || SettingsAreOpen;

            Effects.SetColors(Draw.Accent, Draw.Ink);
            if (CurrentEffect is "cover" or "picture")
            {
                Effects.SetBackground(CurrentEffect == "cover" ? Spotify.Now.Art : Config.Picture == null ? null : Pictures.FromFileCached(Config.Picture));
            }
            Effects.Preview = System.Windows.Application.Current?.Windows.OfType<Editor>().Any(editor => editor.IsVisible && editor.WindowState != System.Windows.WindowState.Minimized) == true;
            Effects.Name = CurrentEffect;
            bool any = false;
            scrolling = false;
            for (int index = 0; index < Board.Count; index++)
            {
                Face face = null;
                if (Page.Keys.TryGetValue(index, out var key))
                {
                    try
                    {
                        face = FaceFor(key);
                    }
                    catch { }
                }
                string sig = (face == null ? "" : face.Signature()) + isDown[index];
                Faces[index] = face;
                if (sig == lastSent[index])
                {
                    continue;
                }
                lastSent[index] = sig;
                any = true;
                if (EffectIsOn || Effects.IntroPlaying)
                {
                    Effects.Icons[index] = Draw.RenderIconLayer(face, isDown[index]);
                }
                else if (Deck.Connected && !sweeping)
                {
                    Deck.DrawKey(Board, index, Draw.RenderPixels(face, isDown[index]));
                }
            }
            var pace = TimeSpan.FromMilliseconds(scrolling ? 175 : 400);
            if (updateTimer != null && updateTimer.Interval != pace)
            {
                updateTimer.Interval = pace;
            }
            if (any)
            {
                FacesChanged?.Invoke();
            }
        }

        static bool SettingsAreOpen => Editor.Tab == "settings" && System.Windows.Application.Current?.Windows.OfType<Editor>().Any(editor => editor.IsVisible) == true;

        static readonly Dictionary<BitmapSource, BitmapSource> tonedIcons = new();
        static readonly Dictionary<string, Color> artColors = new();

        /// <summary>Repaints a picture in the two colours of the theme.</summary>
        BitmapSource ToThemeColors(BitmapSource picture)
        {
            if (picture == null || !Config.Mono)
            {
                return picture;
            }
            if (tonedIcons.TryGetValue(picture, out var image))
            {
                return image;
            }
            return tonedIcons[picture] = Pictures.ToTheme(picture, Draw.Accent, Draw.Ink);
        }

        /// <summary>What one key should show right now.</summary>
        public Face FaceFor(KeyDef key)
        {
            // a timer started by a double tap or hold takes over the key while it runs
            foreach (var keyDef in new[] { key.Double, key.Hold })
            {
                if (keyDef != null && timers.ContainsKey(keyDef))
                {
                    return FaceFor(keyDef);
                }
            }
            var action = ActionCatalog.Get(key.Type);
            if (action == null)
            {
                return null;
            }
            var reading = readings;
            var track = Spotify.Now;
            var face = new Face
            {
                Glyph = action.Glyph,
                Accent = Config.Mono ? Draw.Accent : action.Accent,
                PixelStyle = Draw.UsesPixelIcons || key.Type == "app"
            };   // app keys look the same in every pack
            if (!Config.Mono && key.Type.StartsWith("sp.") && track.Art != null)
            {
                if (!artColors.TryGetValue(track.ArtId, out var color))
                {
                    artColors[track.ArtId] = color = Pictures.MainColor(track.Art);
                }
                face.Accent = color;
            }
            switch (key.Type)
            {
                case "app":
                    face.Icon = ToThemeColors(Apps.Icon(key["id"]));
                    if (reading.Windows.Any(window => Apps.Matches(window, key["id"], key["target"])))
                    {
                        face.RunningMark = "on";
                    }
                    break;
                case "web":
                    {
                        var address = SystemActions.ParseWebAddress(key["url"]);
                        if (address != null)
                        {
                            face.Icon = ToThemeColors(WebPictures.SiteIcon(address));
                            face.Round = true;
                            if (face.Icon == null)
                            {
                                var parts = address.Host.Split('.');
                                face.Label = parts.Length > 1 ? parts[^2] : address.Host;
                            }
                        }
                        break;
                    }
                case "path":
                    if (File.Exists(key["path"]))
                    {
                        face.Icon = ToThemeColors(Apps.ShellIcon(key["path"]));
                    }
                    else
                    {
                        face.Label = Path.GetFileName(key["path"].TrimEnd('\\')) is { Length: > 0 } fileName ? fileName : null;
                    }
                    break;
                case "sp.now":
                    if (track.Art != null && track.Title != "")
                    {
                        face.Cover = track.Art;
                        face.Paused = !track.Playing;
                        face.Level = track.Progress;
                        if (key["text"] == "1")
                        {
                            face.Title = track.Playing ? ScrollTitle(track.Title) : track.Title;
                            face.Artist = track.Artist;
                        }
                    }
                    else if (track.Title == "")
                    {
                        face.BigText = "no\nsong";
                    }
                    break;
                case "sp.play":
                    face.Glyph = track.Playing ? "pause" : "play";
                    break;
                case "sp.shuffle":
                    face.Dim = !track.Shuffle;
                    break;
                case "sp.repeat":
                    face.Dim = track.Repeat == 0;
                    if (track.Repeat == 1)
                    {
                        face.Glyph = "repeat-once";
                    }
                    break;
                case "sp.up":
                case "sp.down":
                    face.Level = reading.SpotifyVolume < 0 ? 0 : reading.SpotifyVolume / 100.0;
                    break;
                case "sp.mute":
                    face.Glyph = reading.SpotifyMuted ? "speaker-x" : "speaker-high";
                    face.Dim = reading.SpotifyMuted;
                    break;
                case "sp.list":
                    face.Cover = WebPictures.SpotifyCover(key["url"]);
                    break;
                case "vol.up":
                case "vol.down":
                    face.Level = reading.Muted ? 0 : reading.Volume / 100.0;
                    break;
                case "vol.mute":
                    face.Glyph = reading.Muted ? "speaker-x" : "speaker-high";
                    face.Dim = reading.Muted;
                    break;
                case "mic":
                    face.Glyph = reading.MicMuted ? "microphone-slash" : "microphone";
                    face.Dim = reading.MicMuted;
                    break;
                case "clock":
                    face.BigText = DateTime.Now.ToString(System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Replace("tt", "").Trim());
                    face.SmallText = DateTime.Now.ToString("ddd d MMM");
                    break;
                case "cpu":
                    face.BigText = Math.Round(reading.Cpu * 100) + "%";
                    face.SmallText = "CPU";
                    face.Level = reading.Cpu;
                    break;
                case "ram":
                    face.BigText = Math.Round(reading.Ram * 100) + "%";
                    face.SmallText = "RAM";
                    face.Level = reading.Ram;
                    break;
                case "timer":
                    if (timers.TryGetValue(key, out var end))
                    {
                        var left = end - DateTime.UtcNow;
                        if (left <= TimeSpan.Zero)
                        {
                            timers.Remove(key);
                            System.Media.SystemSounds.Exclamation.Play();
                        }
                        else
                        {
                            face.BigText = left.TotalMinutes >= 60 ? left.ToString(@"h\:mm") : left.ToString(@"m\:ss");
                            face.SmallText = "TIMER";
                            face.Level = left.TotalMinutes / Math.Max(1, key.Number("min", 5));
                        }
                    }
                    else
                    {
                        face.Label = key.Number("min", 5) + " min";
                    }
                    break;
                case { } type when type.StartsWith("obs."):
                    ShowStreamKey(key, face);
                    break;
                case "code":
                    ShowCode(key, face);
                    break;
                case "page.go":
                case "macro":
                    face.Label = key["page"] == "" ? null : key["page"];
                    break;
                case "br.up":
                case "br.down":
                    face.Level = Config.Brightness / 100.0;
                    break;
                case "none":
                    if ((key.Hold ?? key.Double) is { } only)
                    {
                        face = FaceFor(only) ?? face;
                    }
                    break;   // looks like what it does
            }
            // what code or a stream shows goes before an icon or picture picked by hand
            bool isStreamKey = key.Type.StartsWith("obs.");
            bool codeShows = key.Type == "code" && (face.BigText != null || face.Label == "error" || CodeOn(key)?.Icon != null) || isStreamKey && face.BigText != null;
            if (!string.IsNullOrEmpty(key.Glyph) && !codeShows)
            {
                face.Glyph = key.Glyph;
                face.Icon = null;
                face.Cover = null;
                face.BigText = null;
                face.Title = null;
            }
            if (!string.IsNullOrEmpty(key.Image) && !codeShows)
            {
                var picture = Pictures.FromFileCached(key.Image);
                if (picture != null)
                {
                    face.Cover = picture;
                    face.Paused = false;
                    face.Title = null;
                    face.Level = -1;
                }
            }
            if (!string.IsNullOrEmpty(key.Label) && face.Label != "error")
            {
                face.SmallText = key.Type == "code" || isStreamKey ? null : face.SmallText;   // same place on the key
                face.Label = key.Label;
            }
            if (face.Icon != null || face.Cover != null)
            {
                face.Glyph = null;
            }
            return face;
        }
    }
}
