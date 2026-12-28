// New versions of MacroKit, from its page on GitHub. Asks only when you press "check now", or once a day if you switched that on.
// Nothing is installed until you press the button for it.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MacroKit
{
    /// <summary>Finds, downloads and starts the installer of a newer version.</summary>
    public static class Updates
    {
        const long BiggestDownload = 400_000_000;
        // the page with all releases. It is set in MacroKit.csproj
        static readonly string releases = typeof(Updates).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(part => part.Key == "Releases").Value;
        static Timer daily;

        /// <summary>The newer version that was found, or null.</summary>
        public static string NewVersion { get; private set; }
        /// <summary>What to tell the user.</summary>
        public static string Message { get; private set; } = "";
        public static bool Busy { get; private set; }
        /// <summary>Something above changed. Comes from a background thread.</summary>
        public static event Action Changed;

        static string checksum;   // of the installer of NewVersion

        /// <summary>False for the portable exe: that one is replaced by hand.</summary>
        public static bool IsInstalled => File.Exists(Path.Combine(Path.GetDirectoryName(Environment.ProcessPath), "unins000.exe"));
        public static string DownloadPage => releases + "/latest";

        /// <summary>Looks one minute after the start and then every day, or stops doing that.</summary>
        public static void CheckDaily(bool on)
        {
            daily?.Dispose();
            daily = on ? new Timer(_ => _ = Check(), null, TimeSpan.FromMinutes(1), TimeSpan.FromDays(1)) : null;
        }

        static string Folder => Path.Combine(Config.Folder, "update");

        /// <summary>Removes the installer of the last update.</summary>
        public static void CleanUp()
        {
            try
            {
                if (Directory.Exists(Folder))
                {
                    Directory.Delete(Folder, true);
                }
            }
            catch { }   // still in use: next time then
        }

        /// <summary>Asks GitHub for the newest version.</summary>
        public static async Task Check()
        {
            if (Busy)
            {
                return;
            }
            Tell("checking...", true);
            try
            {
                // the list of checksums has the version in its file names, so this one small file is enough
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 100_000 };
                var list = await http.GetStringAsync(releases + "/latest/download/SHA256SUMS.txt");
                var setup = Regex.Match(list, @"^([0-9a-f]{64})  MacroKit-(\d+\.\d+\.\d+)-Setup\.exe\r?$", RegexOptions.Multiline);
                if (!setup.Success)
                {
                    throw new InvalidDataException("no installer in the list of checksums");
                }
                bool newer = Version.Parse(setup.Groups[2].Value) > Version.Parse(Program.Version);
                checksum = setup.Groups[1].Value;
                NewVersion = newer ? setup.Groups[2].Value : null;
                Tell(newer ? "version " + NewVersion + " is out" : "you have the newest version", false);
            }
            catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound)
            {
                Tell("no release found on github", false);
            }
            catch (Exception error)
            {
                Program.LogError(error);
                Tell("couldn't check. are you online?", false);
            }
        }

        /// <summary>Downloads the installer, checks it and starts it. The installer closes MacroKit and starts the new one.</summary>
        public static async Task Install()
        {
            if (Busy || NewVersion == null)
            {
                return;
            }
            Tell("downloading...", true);
            try
            {
                CleanUp();
                Directory.CreateDirectory(Folder);
                var name = "MacroKit-" + NewVersion + "-Setup.exe";
                var path = Path.Combine(Folder, name);
                await Download(releases + "/download/v" + NewVersion + "/" + name, path);
                using (var file = File.OpenRead(path))
                {
                    if (!Convert.ToHexString(await SHA256.HashDataAsync(file)).Equals(checksum, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException("the checksum of " + name + " is wrong");
                    }
                }
                Tell("installing...", true);
                using var installer = Process.Start(new ProcessStartInfo(path, new[] { "/SILENT", "/NORESTART", "/UPDATE=1" }) { UseShellExecute = false });
                await installer.WaitForExitAsync();
                // still here: the installer was stopped before it could close MacroKit
                Tell("the update was not installed", false);
            }
            catch (Exception error)
            {
                Program.LogError(error);
                CleanUp();
                Tell(error is InvalidDataException ? "the download was damaged, nothing was installed" : "the update failed, nothing was installed", false);
            }
        }

        static async Task Download(string address, string path)
        {
            using var tooLong = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            using var http = new HttpClient();
            using var answer = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, tooLong.Token);
            answer.EnsureSuccessStatusCode();
            long size = answer.Content.Headers.ContentLength ?? 0, done = 0;
            int shown = 0;
            using var from = await answer.Content.ReadAsStreamAsync(tooLong.Token);
            using var to = File.Create(path);
            var buffer = new byte[128 * 1024];
            int count;
            while ((count = await from.ReadAsync(buffer, tooLong.Token)) > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, count), tooLong.Token);
                done += count;
                if (done > BiggestDownload)
                {
                    throw new InvalidDataException("the download is too big");
                }
                int percent = size > 0 ? (int)(done * 100 / size) : 0;
                if (percent >= shown + 5)
                {
                    shown = percent;
                    Tell("downloading... " + percent + "%", true);
                }
            }
        }

        static void Tell(string message, bool busy)
        {
            Message = message;
            Busy = busy;
            Changed?.Invoke();
        }
    }
}
