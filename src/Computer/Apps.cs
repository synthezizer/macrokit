// Installed apps: the list, their icons, opening them, and switching to one that is already open.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>One installed app.</summary>
    public class AppEntry
    {
        public string Name { get; set; }
        public string Id;   // AppsFolder id
        public string Target;   // exe path for normal desktop apps

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>One open window.</summary>
    public class OpenWindow
    {
        public long SeenAt;
        public IntPtr Handle;
        public uint ProcessId;
        public string Path = "", AppId = "";
    }

    /// <summary>Installed apps and open windows.</summary>
    public static partial class Apps
    {
        public static List<AppEntry> All = new List<AppEntry>();
        static readonly Dictionary<string, BitmapSource> icons = new Dictionary<string, BitmapSource>();

        public static void Load(Action done)
        {
            var thread = new Thread(() =>
            {
                var found = new List<AppEntry>();
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                    foreach (dynamic item in shell.NameSpace("shell:AppsFolder").Items())
                    {
                        string target = null;
                        try
                        {
                            target = item.ExtendedProperty("System.Link.TargetParsingPath") as string;
                        }
                        catch { }
                        string name = item.Name, id = item.Path;
                        if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (target != null && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                            && !target.EndsWith(".msc", StringComparison.OrdinalIgnoreCase) && target.Contains(".")
                            && target.Contains("\\"))
                        {
                            continue; // manuals, readmes
                        }
                        if (name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        found.Add(new AppEntry { Name = name, Id = id, Target = target ?? "" });
                    }
                }
                catch { }
                All = found.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (done != null)
                {
                    done();
                }
            })
            {
                IsBackground = true
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public static BitmapSource Icon(string id)
        {
            return ShellIcon("shell:AppsFolder\\" + id);
        }

        public static BitmapSource ShellIcon(string parse)
        {
            lock (icons)
            {
                BitmapSource picture;
                if (icons.TryGetValue(parse, out picture))
                {
                    return picture;
                }
                try
                {
                    picture = ExtractIcon(parse);
                }
                catch
                {
                    picture = null;
                }
                icons[parse] = picture;
                return picture;
            }
        }

        static BitmapSource ExtractIcon(string parse)
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            object result;
            SHCreateItemFromParsingName(parse, IntPtr.Zero, ref iid, out result);
            IntPtr handle;
            if (((IShellItemImageFactory)result).GetImage(new SIZE { cx = 256, cy = 256 }, 0x4 | 0x1, out handle) != 0)
            {
                return null;
            }
            try
            {
                var bitmap = new BITMAP();
                GetObject(handle, Marshal.SizeOf(typeof(BITMAP)), ref bitmap);
                int width = bitmap.w, height = bitmap.h;
                var pixels = new byte[width * height * 4];
                var info = new BMI { size = 40, w = width, h = -height, planes = 1, bpp = 32 };
                IntPtr windowHandle = GetDC(IntPtr.Zero);
                GetDIBits(windowHandle, handle, 0, (uint)height, pixels, ref info, 0);
                ReleaseDC(IntPtr.Zero, windowHandle);
                bool anyAlpha = false;
                for (int i = 3; i < pixels.Length; i += 4)
                {
                    if (pixels[i] != 0)
                    {
                        anyAlpha = true;
                        break;
                    }
                }
                if (!anyAlpha)
                {
                    for (int i = 3; i < pixels.Length; i += 4)
                    {
                        pixels[i] = 255;
                    }
                }
                // trim the empty margin so every app ends up the same visual size
                int left = width, top = height, right = -1, bottom = -1;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[(y * width + x) * 4 + 3] > 24)
                        {
                            if (x < left)
                            {
                                left = x;
                            }
                            if (x > right)
                            {
                                right = x;
                            }
                            if (y < top)
                            {
                                top = y;
                            }
                            if (y > bottom)
                            {
                                bottom = y;
                            }
                        }
                    }
                }
                if (right < 0)
                {
                    return null;
                }
                // apps with only a tiny icon get a thin frame drawn round it by Windows: cut to the icon itself
                int innerLeft = width, innerTop = height, innerRight = -1, innerBottom = -1;
                for (int y = top + 6; y <= bottom - 6; y++)
                {
                    for (int x = left + 6; x <= right - 6; x++)
                    {
                        if (pixels[(y * width + x) * 4 + 3] > 24)
                        {
                            if (x < innerLeft)
                            {
                                innerLeft = x;
                            }
                            if (x > innerRight)
                            {
                                innerRight = x;
                            }
                            if (y < innerTop)
                            {
                                innerTop = y;
                            }
                            if (y > innerBottom)
                            {
                                innerBottom = y;
                            }
                        }
                    }
                }
                if (innerRight > 0 && innerRight - innerLeft < (right - left) * 0.45 && innerBottom - innerTop < (bottom - top) * 0.45)
                {
                    left = innerLeft;
                    right = innerRight;
                    top = innerTop;
                    bottom = innerBottom;
                }
                BitmapSource src = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
                src = new CroppedBitmap(src, new System.Windows.Int32Rect(left, top, right - left + 1, bottom - top + 1));
                double big = Math.Max(src.PixelWidth, src.PixelHeight);   // the deck shows 74 px, the editor about twice that
                if (big > 160)
                {
                    src = new TransformedBitmap(src, new ScaleTransform(160 / big, 160 / big));
                }
                src = new WriteableBitmap(src);
                src.Freeze();
                return src;
            }
            finally
            {
                DeleteObject(handle);
            }
        }

        // ---- windows ----
        static readonly Dictionary<IntPtr, OpenWindow> knownWindows = new Dictionary<IntPtr, OpenWindow>();

        public static List<OpenWindow> Windows()
        {
            var found = new List<OpenWindow>();
            var paths = new Dictionary<uint, string>();
            EnumWindows((handle, _) =>
            {
                if (!IsWindowVisible(handle) || GetWindow(handle, 4) != IntPtr.Zero || GetWindowTextLength(handle) == 0)
                {
                    return true;
                }
                int cloak;
                if (DwmGetWindowAttribute(handle, 14, out cloak, 4) == 0 && cloak == 1)
                {
                    return true;
                }
                if ((GetWindowLong(handle, -20) & 0x80) != 0)
                {
                    return true;
                }
                OpenWindow known;
                lock (knownWindows)
                {
                    knownWindows.TryGetValue(handle, out known);
                }
                uint pid;
                GetWindowThreadProcessId(handle, out pid);
                if (known == null || known.ProcessId != pid || Environment.TickCount64 - known.SeenAt > 20000)
                {
                    known = Describe(handle, paths);
                    known.SeenAt = Environment.TickCount64;
                    lock (knownWindows)
                    {
                        knownWindows[handle] = known;
                    }
                }
                found.Add(known);
                return true;
            }, IntPtr.Zero);
            lock (knownWindows)
            {
                if (knownWindows.Count > found.Count + 40)
                {
                    knownWindows.Clear();
                    foreach (var window in found)
                    {
                        knownWindows[window.Handle] = window;
                    }
                }
            }
            return found;
        }

        public static OpenWindow Foreground()
        {
            var handle = GetForegroundWindow();
            return handle == IntPtr.Zero ? null : Describe(handle, new Dictionary<uint, string>());
        }

        static OpenWindow Describe(IntPtr handle, Dictionary<uint, string> paths)
        {
            var window = new OpenWindow { Handle = handle };
            GetWindowThreadProcessId(handle, out window.ProcessId);
            string pathAndId;
            if (!paths.TryGetValue(window.ProcessId, out pathAndId))
            {
                pathAndId = "";
                IntPtr windowHandle = OpenProcess(0x1000, false, window.ProcessId);
                if (windowHandle != IntPtr.Zero)
                {
                    var builder = new StringBuilder(1024);
                    int pathLength = 1024;
                    if (QueryFullProcessImageName(windowHandle, 0, builder, ref pathLength))
                    {
                        pathAndId = builder.ToString();
                    }
                    var idBuilder = new StringBuilder(512);
                    int idLength = 512;
                    if (GetApplicationUserModelId(windowHandle, ref idLength, idBuilder) == 0)
                    {
                        pathAndId += "|" + idBuilder;
                    }
                    CloseHandle(windowHandle);
                }
                paths[window.ProcessId] = pathAndId;
            }
            var parts = pathAndId.Split('|');
            window.Path = parts[0];
            if (parts.Length > 1)
            {
                window.AppId = parts[1];
            }
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                IPropertyStore properties;
                if (SHGetPropertyStoreForWindow(handle, ref iid, out properties) == 0)
                {
                    var key = new PKEY { g = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = 5 };
                    var value = new PROPVARIANT();
                    properties.GetValue(ref key, out value);
                    if (value.vt == 31)
                    {
                        window.AppId = Marshal.PtrToStringUni(value.p);
                    }
                    PropVariantClear(ref value);
                    Marshal.ReleaseComObject(properties);
                }
            }
            catch { }
            return window;
        }

        /// <summary>Does this window belong to that app?</summary>
        public static bool Matches(OpenWindow window, string id, string target)
        {
            if (window == null || string.IsNullOrEmpty(id))
            {
                return false;
            }
            if (window.AppId.Length > 0 && string.Equals(window.AppId, id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (string.IsNullOrEmpty(target))
            {
                return false;
            }
            if (string.Equals(window.Path, target, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            // Discord/Slack style: the shortcut points at a launcher, the real exe runs from an app-<version> folder below it
            return IsBelow(window.Path, target);
        }

        static bool IsBelow(string path, string target)
        {
            string dir = Path.GetDirectoryName(target);
            if (string.IsNullOrEmpty(dir))
            {
                return false;
            }
            return path.StartsWith(dir + "\\app-", StringComparison.OrdinalIgnoreCase)
                && (Path.GetFileName(target).Equals("Update.exe", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path).Equals(Path.GetFileName(target), StringComparison.OrdinalIgnoreCase));
        }

        // hidden in the tray: call the running exe itself, which skips the launcher and its update check
        static string RunningExe(string target)
        {
            if (string.IsNullOrEmpty(target))
            {
                return null;
            }
            string dir = Path.GetDirectoryName(target);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return null;
            }
            foreach (var folder in Directory.GetDirectories(dir, "app-*"))
            {
                foreach (var exe in Directory.GetFiles(folder, "*.exe"))
                {
                    foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
                    {
                        try
                        {
                            if (IsBelow(process.MainModule.FileName, target))
                            {
                                return process.MainModule.FileName;
                            }
                        }
                        catch { }
                    }
                }
            }
            return null;
        }

        /// <summary>Opens an app. If it is already open, switches to it, and if it is already in front, minimizes it.</summary>
        public static void Open(string id, string target, bool alwaysNew)
        {
            if (!alwaysNew)
            {
                var mine = Windows().Where(window => Matches(window, id, target)).ToList();
                if (mine.Count > 0)
                {
                    var handle = GetForegroundWindow();
                    if (mine.Any(window => window.Handle == handle))
                    {
                        ShowWindow(handle, 6);
                    }
                    else
                    {
                        Focus(mine[0].Handle);
                    }
                    return;
                }
            }
            var run = alwaysNew ? null : RunningExe(target);
            if (run != null)
            {
                Process.Start(new ProcessStartInfo(run) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(run) });
                return;
            }
            Process.Start("explorer.exe", "\"shell:AppsFolder\\" + id.Replace("\"", "") + "\"");
        }

        public static void Focus(IntPtr handle)
        {
            if (IsIconic(handle))
            {
                ShowWindow(handle, 9);
            }
            uint pid;
            uint myThread = GetCurrentThreadId(), other = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            bool attached = other != 0 && other != myThread && AttachThreadInput(myThread, other, true);
            BringWindowToTop(handle);
            SetForegroundWindow(handle);
            if (attached)
            {
                AttachThreadInput(myThread, other, false);
            }
        }
    }
}
