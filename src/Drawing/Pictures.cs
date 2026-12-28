// Loading pictures and working with colours.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>Helpers for pictures and colours.</summary>
    public static class Pictures
    {
        public static BitmapSource FromBytes(byte[] bytes)
        {
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(bytes);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        public static BitmapSource FromFile(string path)
        {
            try
            {
                return FromBytes(System.IO.File.ReadAllBytes(path));
            }
            catch
            {
                return null;
            }
        }

        static readonly Dictionary<string, BitmapSource> files = new Dictionary<string, BitmapSource>();

        public static BitmapSource FromFileCached(string path)
        {
            BitmapSource picture;
            if (!files.TryGetValue(path, out picture))
            {
                files[path] = picture = FromFile(path);
            }
            return picture;
        }

        // ---- pixels ---- four bytes each: blue, green, red, and how solid it is
        public static byte[] Pixels(BitmapSource picture)
        {
            var source = new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            var pixels = new byte[source.PixelWidth * source.PixelHeight * 4];
            source.CopyPixels(pixels, source.PixelWidth * 4, 0);
            return pixels;
        }

        public static BitmapSource FromPixels(byte[] pixels, int width, int height)
        {
            var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            picture.Freeze();
            return picture;
        }

        static int Brightness(byte[] pixels, int i) => (pixels[i] * 29 + pixels[i + 1] * 150 + pixels[i + 2] * 77) >> 8;

        /// <summary>Repaints a picture in the two colours of the theme.</summary>
        public static BitmapSource ToTheme(BitmapSource picture, Color accent, Color ink)
        {
            var pixels = Pixels(picture);
            // stretch to full range so dark or flat logos still read on black
            int darkest = 255, brightest = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] > 128)
                {
                    darkest = Math.Min(darkest, Brightness(pixels, i));
                    brightest = Math.Max(brightest, Brightness(pixels, i));
                }
            }
            double stretch = brightest - darkest < 24 ? 0 : 205.0 / (brightest - darkest);
            // shade from dark accent to ink, so logos follow the theme
            byte Mix(byte low, byte high, double shade) => (byte)Math.Clamp(low * 0.38 + (high - low * 0.38) * shade, 0, 255);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double shade = stretch == 0 ? 0.95 : Math.Clamp((Brightness(pixels, i) - darkest) * stretch / 205, 0, 1);
                pixels[i] = Mix(accent.B, ink.B, shade);
                pixels[i + 1] = Mix(accent.G, ink.G, shade);
                pixels[i + 2] = Mix(accent.R, ink.R, shade);
            }
            return FromPixels(pixels, picture.PixelWidth, picture.PixelHeight);
        }

        /// <summary>True for a picture without colours.</summary>
        public static bool IsGrey(BitmapSource picture)
        {
            var pixels = Pixels(picture);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] > 32 && Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) - Math.Min(pixels[i], Math.Min(pixels[i + 1], pixels[i + 2])) > 14)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Paints a grey picture like the built-in icons: white becomes the light colour, middle grey the accent, black stays black. A picture with only black in it becomes light.</summary>
        public static BitmapSource GreyToTheme(BitmapSource picture, Color accent, Color ink)
        {
            const double middle = 0x70, white = 0xF0;
            var pixels = Pixels(picture);
            int brightest = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (pixels[i + 3] > 128)
                {
                    brightest = Math.Max(brightest, Brightness(pixels, i));
                }
            }
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double light = brightest < 0x50 ? white : Math.Min(Brightness(pixels, i), white);
                byte Mix(byte low, byte high) => (byte)Math.Clamp(light <= middle ? low * light / middle : low + (high - low) * (light - middle) / (white - middle), 0, 255);
                pixels[i] = Mix(accent.B, ink.B);
                pixels[i + 1] = Mix(accent.G, ink.G);
                pixels[i + 2] = Mix(accent.R, ink.R);
            }
            return FromPixels(pixels, picture.PixelWidth, picture.PixelHeight);
        }

        // the most characteristic colour of a picture
        public static Color MainColor(BitmapSource src)
        {
            const int size = 32;
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawImage(src, new Rect(0, 0, size, size));
            }
            var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            var pixels = new byte[size * size * 4];
            rendered.CopyPixels(pixels, size * 4, 0);
            var score = new double[24];
            var hueSum = new double[24];
            var saturationSum = new double[24];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double hue, saturation, lightness;
                ToHsl(Color.FromRgb(pixels[i + 2], pixels[i + 1], pixels[i]), out hue, out saturation, out lightness);
                double weight = saturation * (1 - Math.Abs(lightness - 0.5) * 1.6);
                if (weight <= 0.05)
                {
                    continue;
                }
                int bucket = (int)(hue / 15) % 24;
                score[bucket] += weight;
                hueSum[bucket] += hue * weight;
                saturationSum[bucket] += saturation * weight;
            }
            int best = 0;
            for (int i = 1; i < 24; i++)
            {
                if (score[i] > score[best])
                {
                    best = i;
                }
            }
            if (score[best] < 6)
            {
                return Color.FromRgb(0xC8, 0xC8, 0xCC);
            }
            return Hsl(hueSum[best] / score[best], Math.Max(0.45, Math.Min(0.85, saturationSum[best] / score[best])), 0.60);
        }

        public static void ToHsl(Color color, out double hue, out double saturation, out double lightness)
        {
            double red = color.R / 255.0, green = color.G / 255.0, blue = color.B / 255.0, highest = Math.Max(red, Math.Max(green, blue)), lowest = Math.Min(red, Math.Min(green, blue)), spread = highest - lowest;
            lightness = (highest + lowest) / 2;
            hue = 0;
            saturation = spread == 0 ? 0 : spread / (1 - Math.Abs(2 * lightness - 1));
            if (spread == 0)
            {
                return;
            }
            hue = highest == red ? 60 * (((green - blue) / spread + 6) % 6) : highest == green ? 60 * ((blue - red) / spread + 2) : 60 * ((red - green) / spread + 4);
        }

        public static Color Hsl(double hue, double saturation, double lightness)
        {
            double chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation, x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1)), offset = lightness - chroma / 2, red = 0, green = 0, blue = 0;
            if (hue < 60)
            {
                red = chroma;
                green = x;
            }
            else if (hue < 120)
            {
                red = x;
                green = chroma;
            }
            else if (hue < 180)
            {
                green = chroma;
                blue = x;
            }
            else if (hue < 240)
            {
                green = x;
                blue = chroma;
            }
            else if (hue < 300)
            {
                red = x;
                blue = chroma;
            }
            else
            {
                red = chroma;
                blue = x;
            }
            return Color.FromRgb((byte)((red + offset) * 255), (byte)((green + offset) * 255), (byte)((blue + offset) * 255));
        }
    }
}
