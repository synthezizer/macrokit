// The user's own icons. Every set is a folder with one PNG per icon in %APPDATA%\MacroKit\icons.
// "play.png" is drawn instead of the built-in play icon. Pictures with another name are extra icons to pick for a key.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>Finds, saves and draws the user's own icons.</summary>
    public static class OwnIcons
    {
        const string ExtraMark = "own:";   // an extra icon on a key is saved as own:set/name
        const int LargestSide = 256;

        static readonly Dictionary<string, BitmapSource> pictures = new();   // null = there is no such file
        static readonly Dictionary<(BitmapSource, Color, Color), BitmapSource> toned = new();

        /// <summary>The set in use. Null = only the built-in icons.</summary>
        public static string Current { get; private set; }
        /// <summary>Goes up with every change, so keys know they have to be drawn again.</summary>
        public static int Version { get; private set; }

        public static string Folder => Path.Combine(Config.Folder, "icons");
        static string FileOf(string set, string name) => Path.Combine(Folder, set, name + ".png");

        public static string[] Sets => Directory.Exists(Folder) ? Directory.GetDirectories(Folder).Select(Path.GetFileName).OrderBy(name => name).ToArray() : Array.Empty<string>();

        public static void Use(string set)
        {
            Current = set != null && Sets.Contains(set) ? set : null;
            Reload();
        }

        public static void Reload()
        {
            pictures.Clear();
            toned.Clear();
            Version++;
        }

        /// <summary>A name that is safe as a file name: "Skip Forward" becomes "skip-forward".</summary>
        public static string CleanName(string text)
        {
            var letters = (text ?? "").Trim().ToLowerInvariant().Select(letter => char.IsLetterOrDigit(letter) ? letter : '-').ToArray();
            var name = string.Join("-", new string(letters).Split('-', StringSplitOptions.RemoveEmptyEntries));
            name = name.Length > 40 ? name[..40].TrimEnd('-') : name;
            // Windows keeps a few names for itself
            return name is "" or "con" or "prn" or "aux" or "nul" || name.Length == 4 && (name.StartsWith("com") || name.StartsWith("lpt")) && char.IsDigit(name[3]) ? "icon-" + name : name;
        }

        /// <summary>The picture for an icon, or null if the built-in one should be drawn.</summary>
        public static BitmapSource Find(string icon)
        {
            string set = Current, name = icon;
            if (icon.StartsWith(ExtraMark))
            {
                var parts = icon[ExtraMark.Length..].Split('/');
                (set, name) = parts.Length == 2 ? (parts[0], parts[1]) : (null, null);
            }
            if (set == null || name != CleanName(name) || set != CleanName(set))
            {
                return null;
            }
            var path = FileOf(set, name);
            if (!pictures.TryGetValue(path, out var picture))
            {
                pictures[path] = picture = File.Exists(path) && Pictures.FromFile(path) is { } found ? KeepPixelsSharp(found) : null;
            }
            return picture;
        }

        /// <summary>True if the current set replaces this built-in icon.</summary>
        public static bool Replaces(string icon) => Current != null && Find(icon) != null;

        /// <summary>The icons in all sets that don't replace a built-in one.</summary>
        public static string[] Extras => Sets.Where(set => set == CleanName(set)).SelectMany(set => Directory.GetFiles(Path.Combine(Folder, set), "*.png")
            .Select(Path.GetFileNameWithoutExtension).Where(name => name == CleanName(name) && !Draw.Names.Contains(name)).OrderBy(name => name.Length).ThenBy(name => name)
            .Select(name => ExtraMark + set + "/" + name)).ToArray();

        // ---- saving ----
        public static void Save(string set, string name, BitmapSource picture)
        {
            Directory.CreateDirectory(Path.Combine(Folder, set));
            double scale = (double)LargestSide / Math.Max(picture.PixelWidth, picture.PixelHeight);
            Draw.SavePng(scale < 1 ? new TransformedBitmap(picture, new ScaleTransform(scale, scale)) : picture, FileOf(set, name));
        }

        /// <summary>Back to the built-in icon.</summary>
        public static void Remove(string set, string name) => File.Delete(FileOf(set, name));

        // ---- drawing ----
        // small pixel art is made larger in whole steps first, or it would turn blurry on the key
        static BitmapSource KeepPixelsSharp(BitmapSource picture)
        {
            int width = picture.PixelWidth, height = picture.PixelHeight, times = (int)Math.Ceiling(128.0 / Math.Max(width, height));
            if (Math.Max(width, height) > 64)
            {
                return picture;
            }
            var from = Pictures.Pixels(picture);
            var to = new byte[width * times * height * times * 4];
            for (int y = 0; y < height * times; y++)
            {
                for (int x = 0; x < width * times; x++)
                {
                    Buffer.BlockCopy(from, (y / times * width + x / times) * 4, to, (y * width * times + x) * 4, 4);
                }
            }
            return Pictures.FromPixels(to, width * times, height * times);
        }

        /// <summary>Draws a picture as an icon. Grey pictures always take the colours of the theme, colourful ones only if "full colour" is off.</summary>
        public static void Paint(DrawingContext drawing, BitmapSource picture, Color accent, Color ink, double centerX, double centerY, double size, bool dim)
        {
            if (!toned.TryGetValue((picture, accent, ink), out var image))
            {
                image = Pictures.IsGrey(picture) ? Pictures.GreyToTheme(picture, accent, ink) : Draw.Mono ? Pictures.ToTheme(picture, accent, ink) : picture;
                toned[(picture, accent, ink)] = image;
            }
            double scale = size / Math.Max(image.PixelWidth, image.PixelHeight), width = image.PixelWidth * scale, height = image.PixelHeight * scale;
            if (dim)
            {
                drawing.PushOpacity(0.42);
            }
            drawing.DrawImage(image, new Rect(centerX - width / 2, centerY - height / 2, width, height));
            if (dim)
            {
                drawing.Pop();
            }
        }
    }
}
