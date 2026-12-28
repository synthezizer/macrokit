// Spotify, through the media controls built into Windows. No login, no API key.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace MacroKit
{
    /// <summary>What Spotify is playing.</summary>
    public class Track
    {
        public bool Running, Playing, Shuffle;
        public int Repeat;   // 0 off, 1 one song, 2 all
        public string Title = "", Artist = "";
        public BitmapSource Art;
        public string ArtId = "";
        public double Position, Length;   // seconds
        public DateTime MeasuredAt;

        public double Progress
        {
            get
            {
                if (Length <= 0)
                {
                    return 0;
                }
                double seconds = Position + (Playing ? (DateTime.UtcNow - MeasuredAt).TotalSeconds : 0);
                return Math.Max(0, Math.Min(1, seconds / Length));
            }
        }
    }

    /// <summary>Reads what is playing and controls it.</summary>
    public class Spotify
    {
        public volatile Track Now = new Track();
        public volatile bool Wanted;
        public string LastError = "";
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        GlobalSystemMediaTransportControlsSessionManager sessionManager;
        string artKey = "";
        int artTries;
        BitmapSource art;
        string artId = "";

        public void Start()
        {
            new Thread(Loop) { IsBackground = true, Name = "spotify" }.Start();
        }

        public void Refresh()
        {
            wake.Set();
        }

        void Loop()
        {
            while (true)
            {
                if (Wanted)
                {
                    try
                    {
                        Poll();
                    }
                    catch (Exception error)
                    {
                        LastError = error.Message;
                        sessionManager = null;
                    }
                }
                wake.WaitOne(900);
            }
        }

        GlobalSystemMediaTransportControlsSession Session()
        {
            if (sessionManager == null)
            {
                sessionManager = GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().Result;
            }
            return sessionManager.GetSessions().FirstOrDefault(session => session.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public void Poll()
        {
            var session = Session();
            var track = new Track { MeasuredAt = DateTime.UtcNow };
            if (session == null)
            {
                track.Running = Process.GetProcessesByName("Spotify").Length > 0;
                Now = track;
                return;
            }
            track.Running = true;
            var info = session.GetPlaybackInfo();
            track.Playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            track.Shuffle = info.IsShuffleActive == true;
            if (info.AutoRepeatMode.HasValue)
            {
                track.Repeat = (int)info.AutoRepeatMode.Value;
            }
            var timeline = session.GetTimelineProperties();
            track.Length = timeline.EndTime.TotalSeconds;
            track.Position = timeline.Position.TotalSeconds;
            if (timeline.LastUpdatedTime.Year > 2000)
            {
                track.MeasuredAt = timeline.LastUpdatedTime.UtcDateTime;
            }
            var media = session.TryGetMediaPropertiesAsync().AsTask().Result;
            track.Title = media.Title ?? "";
            track.Artist = media.Artist ?? "";
            string key = track.Title + "|" + track.Artist;
            if (key != artKey)
            {
                artKey = key;
                artTries = 0;
            }
            // the cover often arrives a moment after the title, so look a few times
            if (artTries < 4)
            {
                artTries++;
                var picture = ReadArt(media.Thumbnail);
                if (picture != null)
                {
                    art = picture;
                }
            }
            track.Art = art;
            track.ArtId = artId;
            Now = track;
        }

        BitmapSource ReadArt(IRandomAccessStreamReference reference)
        {
            if (reference == null)
            {
                return null;
            }
            using (var opened = reference.OpenReadAsync().AsTask().Result)
            using (var src = opened.AsStreamForRead())
            {
                var memory = new MemoryStream();
                src.CopyTo(memory);
                if (memory.Length == 0)
                {
                    return null;
                }
                artId = memory.Length + "-" + artKey;
                return Pictures.FromBytes(memory.ToArray());
            }
        }

        void WithSession(Action<GlobalSystemMediaTransportControlsSession> command)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var session = Session();
                    if (session == null)
                    {
                        SystemActions.OpenWithWindows("spotify:");
                        return;
                    }
                    command(session);
                    Thread.Sleep(120);
                    wake.Set();
                }
                catch (Exception error)
                {
                    LastError = error.Message;
                }
            });
        }

        public void Toggle()
        {
            WithSession(session => session.TryTogglePlayPauseAsync().AsTask().Wait());
        }

        public void Next()
        {
            WithSession(session => session.TrySkipNextAsync().AsTask().Wait());
        }

        public void Previous()
        {
            WithSession(session => session.TrySkipPreviousAsync().AsTask().Wait());
        }

        public void ToggleShuffle()
        {
            bool on = !Now.Shuffle;
            WithSession(session => session.TryChangeShuffleActiveAsync(on).AsTask().Wait());
        }

        public void CycleRepeat()
        {
            int next = Now.Repeat == 0 ? 2 : Now.Repeat == 2 ? 1 : 0;
            WithSession(session => session.TryChangeAutoRepeatModeAsync((MediaPlaybackAutoRepeatMode)next).AsTask().Wait());
        }
    }
}
