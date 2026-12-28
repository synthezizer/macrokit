// Pictures from the internet: website icons (asked from that site only) and Spotify covers (asked from Spotify only).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>Pictures from the internet. Does nothing unless "online" is switched on in the settings.</summary>
    // Icons for websites (asked from that site only) and covers for Spotify links (asked from Spotify only)
    public static class WebPictures
    {
        static readonly HttpClient http = MakeClient();
        static readonly Dictionary<string, BitmapSource> loaded = new();
        static readonly HashSet<string> loading = new();
        public static event Action PictureArrived;
        public static bool Allowed;   // the only switch: nothing is requested unless this is on
        static string CacheFolder => Path.Combine(Config.Folder, "cache");

        static HttpClient MakeClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 4_000_000 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            return client;
        }

        public static BitmapSource SiteIcon(Uri address) => GetOrFetch("site-" + address.Host, () => FetchSiteIcon(address));

        public static BitmapSource SpotifyCover(string link)
        {
            var uri = SpotifyUri(link);
            if (uri == null)
            {
                return null;
            }
            return GetOrFetch("sp-" + uri.Replace(':', '-'), async () =>
            {
                var parts = uri.Split(':');
                var json = await http.GetStringAsync("https://open.spotify.com/oembed?url=" + Uri.EscapeDataString("https://open.spotify.com/" + parts[1] + "/" + parts[2]));
                using var document = JsonDocument.Parse(json);
                return await http.GetByteArrayAsync(document.RootElement.GetProperty("thumbnail_url").GetString());
            });
        }

        public static string SpotifyUri(string link)
        {
            var match = Regex.Match(link ?? "", "(playlist|album|artist|track|show|episode)[/:]([A-Za-z0-9]{15,})");
            return match.Success ? "spotify:" + match.Groups[1].Value + ":" + match.Groups[2].Value : null;
        }

        static BitmapSource GetOrFetch(string key, Func<Task<byte[]>> fetch)
        {
            lock (loaded)
            {
                if (loaded.TryGetValue(key, out var picture))
                {
                    return picture;
                }
                if (!Allowed || !loading.Add(key))
                {
                    return null;
                }
            }
            Task.Run(async () =>
            {
                BitmapSource img = null;
                try
                {
                    Directory.CreateDirectory(CacheFolder);
                    var path = Path.Combine(CacheFolder, Regex.Replace(key, "[^A-Za-z0-9.-]", "_"));
                    img = File.Exists(path) ? Pictures.FromFile(path) : null;
                    if (img == null)
                    {
                        var data = await fetch();
                        img = data == null ? null : Pictures.FromBytes(data);
                        if (img != null)
                        {
                            File.WriteAllBytes(path, data);
                        }
                    }
                }
                catch { }
                lock (loaded)
                {
                    loaded[key] = img;
                }
                if (img != null)
                {
                    PictureArrived?.Invoke();
                }
            });
            return null;
        }

        static async Task<byte[]> FetchSiteIcon(Uri address)
        {
            var root = new Uri(address.GetLeftPart(UriPartial.Authority));
            var tries = new List<Uri>();
            try
            {
                var html = await http.GetStringAsync(root);
                foreach (Match match in Regex.Matches(html, "<link[^>]+>", RegexOptions.IgnoreCase))
                {
                    if (!Regex.IsMatch(match.Value, "rel=[\"']?[^\"'>]*icon", RegexOptions.IgnoreCase) || match.Value.Contains(".svg"))
                    {
                        continue;
                    }
                    var link = Regex.Match(match.Value, "href=[\"']?([^\"' >]+)", RegexOptions.IgnoreCase);
                    if (link.Success && Uri.TryCreate(root, System.Net.WebUtility.HtmlDecode(link.Groups[1].Value), out var uri) && uri.Scheme.StartsWith("http"))
                    {
                        if (match.Value.Contains("apple-touch", StringComparison.OrdinalIgnoreCase))
                        {
                            tries.Insert(0, uri);
                        }
                        else
                        {
                            tries.Add(uri);
                        }
                    }
                }
            }
            catch { }
            tries.Add(new Uri(root, "/apple-touch-icon.png"));
            tries.Add(new Uri(root, "/favicon.ico"));
            byte[] best = null;
            int size = 0;
            foreach (var uri in tries.Take(8))
            {
                try
                {
                    var bytes = await http.GetByteArrayAsync(uri);
                    var picture = Pictures.FromBytes(bytes);
                    if (picture != null && picture.PixelWidth > size)
                    {
                        best = bytes;
                        size = picture.PixelWidth;
                        if (size >= 120)
                        {
                            break;
                        }
                    }
                }
                catch { }
            }
            return best;
        }
    }
}
