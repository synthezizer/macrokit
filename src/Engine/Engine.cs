// The middle of the app: holds the settings and the current page, and ties the deck, the pictures and the actions together.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Threading;

namespace MacroKit
{
    /// <summary>Ties everything together.</summary>
    public partial class Engine
    {
        public Config Config;
        public readonly DeckDevice Deck = new();
        public readonly Spotify Spotify = new();
        public readonly Effects Effects;
        public int PageIndex;
        public Page Page => Config.Pages[PageIndex];
        public event Action PageChanged, FacesChanged, BoardChanged;
        public Board Board = Boards.Default;   // the deck the pages are laid out for: the connected one, or the last
        string CurrentEffect => Board.NoEffects ? "off" : Config.Effect;   // old decks are too slow for moving pictures
        public bool EffectIsOn => CurrentEffect != "off";
        public readonly Face[] Faces = new Face[Boards.MaxKeys];

        readonly Dispatcher uiThread = Dispatcher.CurrentDispatcher;
        readonly string[] lastSent = new string[Boards.MaxKeys];
        readonly bool[] isDown = new bool[Boards.MaxKeys];
        readonly DispatcherTimer updateTimer, repeatTimer;
        readonly Dictionary<KeyDef, DateTime> timers = new();
        KeyDef heldKey;

        class Readings
        {
            public int Volume, SpotifyVolume = -1;
            public bool Muted, MicMuted, SpotifyMuted;
            public double Cpu, Ram;
            public List<OpenWindow> Windows = new();
            public OpenWindow Foreground;
        }

        volatile Readings readings = new();
        volatile HashSet<string> needed = new();
        readonly AutoResetEvent sampleNow = new(false);

        public Engine(Config config)
        {
            Config = config;
            WebPictures.Allowed = config.Online;
            Effects = new Effects(Deck);
            Deck.PickedKinds = config.Decks;
            if (config.LastDeck != null && Boards.Find(config.LastDeck, config.Decks) is { } last)
            {
                SetBoard(last);
            }
            if (Array.IndexOf(MacroKit.Effects.Names, config.Effect) < 0)
            {
                config.Effect = "flow";
            }
            if (Array.IndexOf(Draw.Packs, config.Pack) < 0)
            {
                config.Pack = config.Blocky == false ? "smooth" : "blocky";
            }
            config.Blocky = null;
            Draw.Pack = config.Pack;
            OwnIcons.Use(config.OwnIcons);
            Deck.KeyChanged += (keyIndex, pressed) => uiThread.BeginInvoke(() => OnDeckKey(keyIndex, pressed));
            Deck.ConnectionChanged += on => uiThread.BeginInvoke(() =>
            {
                if (on)
                {
                    OnDeckPlugged();
                }
                Array.Clear(lastSent);
                Array.Clear(isDown);
                heldKey = null;
                ForgetPresses();
                if (!on)
                {
                    Effects.EndIntro();
                    Update();
                }
                else if (isDark)
                {
                    reconnectedWhileDark = true;
                }
                else
                {
                    PlayIntroOrSweep();
                }
                PageChanged?.Invoke();
            });
            Effects.IntroDone += () => uiThread.BeginInvoke(() =>
            {
                Array.Clear(lastSent);
                Update();
            });
            Deck.UnknownChanged += () => uiThread.BeginInvoke(() =>
            {
                if (Deck.UnknownId is { } unknownId)
                {
                    Program.LogNote("unknown deck " + unknownId);
                }
                PageChanged?.Invoke();
            });
            WebPictures.PictureArrived += () => uiThread.BeginInvoke(Update);
            Obs.Changed += UpdateSoon;
            Obs.ConnectionChanged += () => uiThread.BeginInvoke(() => PageChanged?.Invoke());
            updateTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(400), DispatcherPriority.Normal, (_, _) =>
            {
                FollowForegroundApp();
                Update();
            }, uiThread);
            repeatTimer = new DispatcherTimer(DispatcherPriority.Input, uiThread);
            repeatTimer.Tick += (_, _) =>
            {
                repeatTimer.Interval = TimeSpan.FromMilliseconds(110);
                if (heldKey != null)
                {
                    RunAction(heldKey);
                }
                else
                {
                    repeatTimer.Stop();
                }
            };
            Deck.SetBrightness(config.Brightness);
            ApplyLightRing();
            FixPageKeys();
        }

        // ---- which deck ----
        void OnDeckPlugged()
        {
            var board = Deck.Board;
            Program.LogNote("deck is " + board.Name + " (" + Deck.UsbId + "), " + board.Shape);
            bool save = Config.LastDeck != Deck.UsbId;
            Config.LastDeck = Deck.UsbId;
            if (board != Board)
            {
                SetBoard(board);
            }
            if (save)
            {
                Config.Save();
            }
        }

        public void SetBoard(Board board)
        {
            ForgetPresses();
            heldKey = null;
            repeatTimer?.Stop();
            bool save = Config.UsePagesFor(board);
            Board = board;
            Effects.Board = board;
            PageIndex = Math.Clamp(PageIndex, 0, Config.Pages.Count - 1);
            if (save)
            {
                PageIndex = 0;
                Config.Save();
            }
            FixPageKeys();
            pageBeforeAuto = lastAutoPage = -1;
            previousPage = null;
            Array.Clear(Faces);
            Array.Clear(lastSent);
            Array.Clear(Effects.Icons);
            BoardChanged?.Invoke();
        }

        // the user says what kind of deck this id is; null = back to the list
        public void PickDeckKind(string id, string kind)
        {
            var kinds = new Dictionary<string, string>(Config.Decks);
            if (kind == null)
            {
                kinds.Remove(id);
            }
            else
            {
                kinds[id] = kind;
            }
            Config.Decks = kinds;
            Deck.PickedKinds = kinds;
            Config.Save();
            Deck.Reconnect();
            PageChanged?.Invoke();
        }

        public void Start()
        {
            new Thread(SampleLoop) { IsBackground = true, Name = "sampler" }.Start();
            Spotify.Start();
            Obs.Start();
            Deck.Start();
            updateTimer.Start();
            StartWatchingCode();
            Update();
        }

        public void StartNoDeck()
        {
            new Thread(SampleLoop) { IsBackground = true }.Start();
            Spotify.Start();
            Obs.Start();
            updateTimer.Start();
            Update();
        }

        /// <summary>Looks up volume, CPU load, open windows and so on in the background, but only what a key on this page shows.</summary>
        void SampleLoop()
        {
            while (true)
            {
                var wanted = needed;
                var reading = new Readings();
                try
                {
                    if (wanted.Contains("vol"))
                    {
                        reading.Volume = Audio.GetVolume(0);
                        reading.Muted = Audio.GetMute(0);
                    }
                }
                catch { }
                try
                {
                    if (wanted.Contains("mic"))
                    {
                        reading.MicMuted = Audio.GetMute(1);
                    }
                }
                catch { }
                try
                {
                    if (wanted.Contains("spvol"))
                    {
                        reading.SpotifyVolume = Audio.GetAppVolume("Spotify", out reading.SpotifyMuted);
                    }
                }
                catch { }
                if (wanted.Contains("load"))
                {
                    reading.Cpu = SystemActions.CpuLoad();
                    reading.Ram = SystemActions.MemoryLoad();
                }
                try
                {
                    if (wanted.Contains("app"))
                    {
                        reading.Windows = Apps.Windows();
                    }
                    if (wanted.Contains("auto"))
                    {
                        reading.Foreground = Apps.Foreground();
                    }
                }
                catch { }
                readings = reading;
                sampleNow.WaitOne(900);
            }
        }

        public void SetTheme(string name)
        {
            Config.Theme = name;
            MacroKit.Theme.Get(name).Apply(System.Windows.Application.Current.Resources);
            tonedIcons.Clear();
            ApplyLightRing();
            Save();
            SweepIn(40);
            ThemeChanged?.Invoke();
        }

        public event Action ThemeChanged;

        public void SetEffect(string name)
        {
            Config.Effect = name;
            Array.Clear(lastSent);
            Save();
            SweepIn(24);
            PageChanged?.Invoke();
        }

        public void SetIconPack(string name)
        {
            Config.Pack = Draw.Pack = name;
            Save();
            SweepIn(24);
            PageChanged?.Invoke();
        }

        /// <summary>Uses a set of the user's own icons, or only the built-in ones with null. Also after icons in it changed.</summary>
        public void SetOwnIcons(string set)
        {
            OwnIcons.Use(set);
            Config.OwnIcons = OwnIcons.Current;
            Save();
            SweepIn(24);
            PageChanged?.Invoke();
        }

        public void ApplyLightRing() => Deck.SetLightRing(Config.LedBar, Draw.Accent.R, Draw.Accent.G, Draw.Accent.B);

        public void Save()
        {
            FixPageKeys();
            Config.Save();
            Update();
        }
    }
}
