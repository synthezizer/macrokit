// Where MacroKit starts: reads the command line, loads the settings, puts the icon in the tray and connects the deck.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WF = System.Windows.Forms;

namespace MacroKit
{
    /// <summary>Start of the app.</summary>
    static partial class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception error)
                {
                    LogError(error);
                }
            };
            // --data <folder>: keep settings somewhere else; runs next to a normal MacroKit
            string id = "MacroKit";
            int data = Array.IndexOf(args, "--data");
            if (data >= 0 && data + 1 < args.Length)
            {
                Config.Folder = Path.GetFullPath(args[data + 1]);
                id += "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Config.Folder.ToLowerInvariant())))[..12];
            }
            if (args.Contains("--helper"))
            {
                Helper.Run(args);
                return;
            }
            RunApp(args, id, data);
        }

        // apart from Main, so the helper never loads the parts for windows and stays small
        static void RunApp(string[] args, string id, int data)
        {
            using var mutex = new Mutex(true, id + ".Single", out bool first);
            using var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Show");
            using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Quit");
            using var darkEv = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Dark");
            if (args.Contains("--dark"))
            {
                darkEv.Set();
                return;
            }
            if (args.Contains("--quit"))
            {
                quit.Set();
                return;
            }
            if (!first)
            {
                show.Set();
                return;
            }

            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;   // no GPU surfaces for a small window
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/MacroKit;component/Window/Theme.xaml", UriKind.Relative)));
            app.DispatcherUnhandledException += (_, e) =>
            {
                LogError(e.Exception);
                e.Handled = true;
            };

            if (data < 0)
            {
                SystemActions.RepairAutostart();
            }
            var ready = new ManualResetEventSlim();
            Apps.Load(ready.Set);
            var cfg = Config.Load();
            if (cfg == null)
            {
                ready.Wait(8000);
                cfg = new Config { Pages = Presets.All[0].Make(new ObsState()) };
                cfg.Save();
            }

            Theme.Get(cfg.Theme).Apply(app.Resources);
            var engine = new Engine(cfg);
            Editor win = null;
            void Show()
            {
                engine.WakeDeck("window");
                win ??= new Editor(engine);
                win.Show();
                win.WindowState = WindowState.Normal;
                win.Activate();
            }

            void Rebuild()
            {
                if (win == null)
                {
                    return;
                }
                var old = win;
                bool vis = old.IsVisible;
                win = new Editor(engine)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = old.Left,
                    Top = old.Top,
                    Width = old.Width,
                    Height = old.Height
                };
                if (vis)
                {
                    win.Show();
                }
                old.ReallyClose = true;
                old.Close();
            }
            engine.ThemeChanged += Rebuild;
            engine.BoardChanged += Rebuild;

            var tray = new WF.NotifyIcon
            {
                Text = "macrokit",
                Icon = Logo.ForTray(),
                Visible = true,
                ContextMenuStrip = new WF.ContextMenuStrip()
            };
            tray.MouseClick += (_, e) =>
            {
                if (e.Button == WF.MouseButtons.Left)
                {
                    Show();
                }
            };
            tray.ContextMenuStrip.Items.Add("open", null, (_, _) => Show());
            tray.ContextMenuStrip.Items.Add("lights out", null, (_, _) => engine.LightsOut("tray"));
            tray.ContextMenuStrip.Items.Add("wake deck", null, (_, _) => engine.WakeDeck("tray"));
            var stopCode = tray.ContextMenuStrip.Items.Add("stop running code", null, (_, _) => engine.StopCode());
            tray.ContextMenuStrip.Opening += (_, _) => stopCode.Visible = engine.Config.Advanced;
            tray.ContextMenuStrip.Items.Add("quit", null, (_, _) => app.Shutdown());

            SystemEvents.PowerModeChanged += (_, e) =>
            {
                if (e.Mode == PowerModes.Suspend)
                {
                    engine.LightsOut("pc sleep");
                    for (int i = 0; i < 40 && !engine.Deck.Settled; i++)
                    {
                        Thread.Sleep(20);
                    }
                }
                if (e.Mode == PowerModes.Resume)
                {
                    engine.Deck.Reconnect();
                }
            };
            // follow the monitors: 0 = off, 1 = on, 2 = dimmed
            powerCb = (_, type, data) =>
            {
                try
                {
                    if (type == 0x8013 && System.Runtime.InteropServices.Marshal.ReadInt32(data, 20) == 0)
                    {
                        engine.LightsOut("monitors off");
                    }
                }
                catch { }
                return 0;
            };
            var sub = new PowerSub { cb = powerCb };
            var gid = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
            LogNote("monitor watch " + (PowerSettingRegisterNotification(ref gid, 2, ref sub, out _) == 0 ? "on" : "failed"));
            SystemEvents.SessionSwitch += (_, e) =>
            {
                if (e.Reason == SessionSwitchReason.SessionLock)
                {
                    engine.LightsOut("locked");
                }
            };
            var uiThread = app.Dispatcher;
            ThreadPool.RegisterWaitForSingleObject(show, (_, _) => uiThread.BeginInvoke(Show), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(darkEv, (_, _) => uiThread.BeginInvoke(() => engine.LightsOut("command")), null, -1, false);
            ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => uiThread.BeginInvoke(() => app.Shutdown()), null, -1, false);

            int shot = Array.IndexOf(args, "--shot");   // dev: save pictures of every page + the editor, then exit
            if (shot >= 0)
            {
                SaveTestPictures(engine, args[shot + 1], app);
                app.Run();
                tray.Dispose();
                return;
            }

            engine.Deck.ConnectionChanged += on => LogNote("deck " + (on ? "connected, report sizes out " + engine.Deck.OutputLength + " in " + engine.Deck.InputLength : "lost: " + engine.Deck.LastError));
            engine.Deck.KeyChanged += (key, down) =>
            {
                if (args.Contains("--trace"))
                {
                    LogNote("key " + (key + 1) + (down ? " down" : " up"));
                }
            };
            SystemActions.RaisePriority();
            if (!args.Contains("--restarted"))   // then the helper that restarted it is still there
            {
                Helper.Start(args);
            }
            engine.Start();
            Updates.CleanUp();
            Updates.CheckDaily(cfg.CheckUpdates);
            if (!args.Contains("--hidden"))
            {
                Show();
            }
            app.Run();
            tray.Visible = false;
            tray.Dispose();
            engine.Deck.Dispose();
        }

        delegate int PowerCb(IntPtr ctx, uint type, IntPtr data);
        static PowerCb powerCb;   // kept alive for Windows to call

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct PowerSub
        {
            public PowerCb cb;
            public IntPtr ctx;
        }

        [System.Runtime.InteropServices.DllImport("powrprof.dll")] static extern uint PowerSettingRegisterNotification(ref Guid g, uint flags, ref PowerSub s, out IntPtr h);

        public const string Version = "1.0.0";   // keep in step with MacroKit.csproj, release.ps1 checks it
        static readonly object logLock = new();

        static void Append(string file, string text)
        {
            try
            {
                lock (logLock)
                {   // past 512 KB the log moves to .old, so there are never more than two small files
                    Directory.CreateDirectory(Config.Folder);
                    var logFile = new FileInfo(Path.Combine(Config.Folder, file));
                    if (logFile.Exists && logFile.Length > 512 * 1024)
                    {
                        File.Move(logFile.FullName, logFile.FullName + ".old", true);
                    }
                    File.AppendAllText(logFile.FullName, DateTime.Now.ToString("s") + " " + text + "\r\n");
                }
            }
            catch { }
        }

        public static void LogNote(string text) => Append("deck.log", text);
        public static void LogError(Exception error) => Append("error.log", Version + " " + error);
    }
}
