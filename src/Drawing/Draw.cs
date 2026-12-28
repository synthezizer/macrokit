// Draws the keys. Everything is drawn on a 112 x 112 canvas, then scaled for the deck or the window.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>Turns a Face into a picture.</summary>
    public static partial class Draw
    {
        static readonly FontFamily Font = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static Color Ink = Color.FromRgb(0xF6, 0xF6, 0xF4), Accent = Color.FromRgb(0x70, 0x70, 0x74);
        static Brush White = MakeBrush(Ink);

        public static void SetTheme(Color ink, Color accent)
        {
            Ink = ink;
            Accent = accent;
            White = MakeBrush(ink);
        }

        static readonly Brush Track = MakeBrush(Color.FromRgb(0x33, 0x33, 0x36));

        static Brush MakeBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
        static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas");

        static readonly Dictionary<char, string[]> digits = MakeDigits();

        static Dictionary<char, string[]> MakeDigits()
        {
            var src = "0 .###. #...# #...# #...# #...# #...# .###.|1 ..#.. .##.. ..#.. ..#.. ..#.. ..#.. .###.|2 .###. #...# ....# ..##. .#... #.... #####|3 .###. #...# ....# ..##. ....# #...# .###.|4 ...#. ..##. .#.#. #..#. ##### ...#. ...#.|5 ##### #.... ####. ....# ....# #...# .###.|6 .###. #.... #.... ####. #...# #...# .###.|7 ##### ....# ...#. ..#.. ..#.. ..#.. ..#..|8 .###. #...# #...# .###. #...# #...# .###.|9 .###. #...# #...# .#### ....# ....# .###.|: . # # . # # .|% ##..# ##..# ...#. ..#.. .#... #..## #..##|. . . . . . # #|n ..... ..... #.##. ##..# #...# #...# #...#|o ..... ..... .###. #...# #...# #...# .###.|s ..... ..... .#### #.... .###. ....# ####.|g ..... ..... .#### #...# #...# #...# .#### ....# .###.";
            var digits = new Dictionary<char, string[]>();
            foreach (var entry in src.Split('|'))
            {
                var parts = entry.Split(' ');
                var rows = new string[parts.Length - 1];
                Array.Copy(parts, 1, rows, 0, rows.Length);
                digits[entry[0]] = rows;
            }
            return digits;
        }

        static bool DrawPixelText(DrawingContext drawing, string text, double centerY, double max = 5)
        {
            int cols = -1;
            foreach (char letter in text)
            {
                if (!digits.ContainsKey(letter))
                {
                    return false;
                }
                cols += digits[letter][0].Length + 1;
            }
            double cellSize = Math.Min(max, Math.Floor(104.0 / cols)), x = Math.Round(56 - cols * cellSize / 2), y = Math.Round(centerY - 3.5 * cellSize);
            foreach (char letter in text)
            {
                DrawCells(drawing, digits[letter], x, y, cellSize, '#', White);
                x += (digits[letter][0].Length + 1) * cellSize;
            }
            return true;
        }

        static bool useMonoFont;

        static FormattedText MakeText(string text, double size, FontWeight weight, Brush brush, double maxW)
        {
            var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(useMonoFont ? MonoFont : Font, FontStyles.Normal, weight, FontStretches.Normal), useMonoFont ? size * 0.9 : size, brush);
            formatted.MaxTextWidth = maxW;
            formatted.MaxLineCount = 1;
            formatted.Trimming = TextTrimming.CharacterEllipsis;
            return formatted;
        }

        static void DrawCentered(DrawingContext drawing, string text, double size, FontWeight weight, Brush brush, double centerY)
        {
            var formatted = MakeText(text, size, weight, brush, 104);
            formatted.TextAlignment = TextAlignment.Center;
            drawing.DrawText(formatted, new Point(4, centerY - formatted.Height / 2));
        }

        /// <summary>Draws one key: background, icon, text, level line.</summary>
        // over = drawn on top of an effect: no black background, RenderIconLayer adds a dark outline so the icon stays readable
        static void PaintFace(DrawingContext drawing, Face face, bool pressed, bool over = false)
        {
            if (!over)
            {
                drawing.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 112, 112));
            }
            if (face == null)
            {
                return;
            }
            useMonoFont = face.PixelStyle;
            // pressed: glyph keys invert like a terminal selection, pictures shrink inside a frame
            Brush ink = White;
            bool invert = pressed && face.Cover == null && face.Icon == null && (face.Glyph == null || face.BigText != null || OwnIcons.Find(face.Glyph) == null);
            if (invert)
            {
                drawing.DrawRectangle(ink, null, new Rect(0, 0, 112, 112));
                White = Brushes.Black;
                pressed = false;
            }
            if (pressed)
            {
                drawing.DrawRectangle(null, new Pen(ink, 5), new Rect(6, 6, 100, 100));
                drawing.PushTransform(new ScaleTransform(0.75, 0.75, 56, 56));
            }

            if (face.Cover != null)
            {
                double width = face.Cover.PixelWidth, height = face.Cover.PixelHeight, scale = 112 / Math.Min(width, height);
                drawing.PushClip(new RectangleGeometry(new Rect(0, 0, 112, 112)));
                if (face.Paused)
                {
                    drawing.PushOpacity(0.4);
                }
                drawing.DrawImage(face.Cover, new Rect(56 - width * scale / 2, 56 - height * scale / 2, width * scale, height * scale));
                if (face.Paused)
                {
                    drawing.Pop();
                }
                drawing.Pop();
                if (face.Paused)
                {
                    DrawIcon(drawing, "play", face.Accent, 56, face.Title == null ? 56 : 40, 52, false);
                }
                if (face.Title != null)
                {
                    drawing.DrawRectangle(MakeBrush(Color.FromArgb(0xD8, 0, 0, 0)), null, new Rect(0, 68, 112, 44));
                    drawing.DrawText(MakeText(face.Title, 15.5, FontWeights.SemiBold, White, 98), new Point(8, 70));
                    drawing.DrawText(MakeText(face.Artist ?? "", 13, FontWeights.Normal, MakeBrush(Color.FromRgb(0xB4, 0xB4, 0xB8)), 98), new Point(8, 88));
                }
            }
            else if (face.Icon != null)
            {
                double box = face.Label == null ? 74 : 60, centerY = face.Label == null ? 54 : 46, width = face.Icon.PixelWidth, height = face.Icon.PixelHeight, scale = box / Math.Max(width, height);
                var area = new Rect(56 - width * scale / 2, centerY - height * scale / 2, width * scale, height * scale);
                if (face.Round)
                {
                    drawing.PushClip(new RectangleGeometry(area, 14, 14));
                }
                drawing.DrawImage(face.Icon, area);
                if (face.Round)
                {
                    drawing.Pop();
                }
            }
            else if (face.BigText != null && face.BigText.Contains("\n"))
            {
                var parts = face.BigText.Split('\n');
                for (int i = 0; i < 2; i++)
                {
                    if (!face.PixelStyle || !DrawPixelText(drawing, parts[i], 34 + i * 38, 4))
                    {
                        DrawCentered(drawing, parts[i], Math.Clamp(170.0 / Math.Max(1, parts[i].Length), 11, 30), FontWeights.SemiBold, White, 38 + i * 34);
                    }
                }
            }
            else if (face.BigText != null)
            {
                if (!face.PixelStyle || !DrawPixelText(drawing, face.BigText, 48))
                {
                    DrawCentered(drawing, face.BigText, face.BigText.Length > 4 ? Math.Clamp(170.0 / face.BigText.Length, 11, 33) : 40, FontWeights.SemiBold, White, 50);
                }
                if (face.SmallText != null)
                {
                    DrawCentered(drawing, face.SmallText, 15, FontWeights.SemiBold, MakeBrush(face.Accent), 82);
                }
            }
            else
            {
                DrawIcon(drawing, face.Glyph, face.Accent, 56, face.Label == null ? (face.Level >= 0 ? 52 : 56) : 46, face.Label == null ? 76 : 62, face.Dim);
            }

            if (face.Label != null && face.Cover == null)
            {
                DrawCentered(drawing, face.Label, 15, FontWeights.SemiBold, White, 91);
            }
            if (face.Level >= 0)
            {
                double y = face.Cover != null ? 107 : 100, x = face.Cover != null ? 0 : 22, width = face.Cover != null ? 112 : 68;
                if (face.PixelStyle)
                {   // ten blocks, like a terminal progress bar
                    double cellSize = face.Cover != null ? 11 : 7, startX = face.Cover != null ? 1 : 21;
                    int filled = (int)Math.Round(face.Level * 10);
                    if (filled == 0 && face.Level > 0.01)
                    {
                        filled = 1;
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        drawing.DrawRectangle(i < filled ? White : Track, null, new Rect(startX + i * cellSize, face.Cover != null ? 106 : 98, cellSize - 2, 6));
                    }
                }
                else
                {
                    drawing.DrawRoundedRectangle(Track, null, new Rect(x, y, width, 5), 2.5, 2.5);
                    if (face.Level > 0.01)
                    {
                        drawing.DrawRoundedRectangle(MakeBrush(face.Accent), null, new Rect(x, y, Math.Max(5, width * face.Level), 5), 2.5, 2.5);
                    }
                }
            }
            if (face.RunningMark != null && face.PixelStyle)
            {
                drawing.DrawRectangle(White, null, new Rect(46, 102, 20, 5));
            }
            else if (face.RunningMark != null)
            {
                drawing.DrawRoundedRectangle(White, null, new Rect(47, 102, 18, 4), 2, 2);
            }
            if (pressed)
            {
                drawing.Pop();
            }
            White = ink;
        }

        public static BitmapSource RenderKey(Face face, int size, bool flip, bool pressed)
        {
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var drawing = visual.RenderOpen())
            {
                drawing.PushTransform(new ScaleTransform(size / 112.0, size / 112.0));
                if (flip)
                {
                    drawing.PushTransform(new RotateTransform(180, 56, 56));
                }
                PaintFace(drawing, face, pressed);
            }
            var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            rendered.Freeze();
            return rendered;
        }

        // a soft black halo that follows the icon's shape, plus a slight dim, so any effect can run behind it
        static void AddOutline(byte[] pixels, int size)
        {
            var alpha = new float[size * size];
            for (int i = 0; i < alpha.Length; i++)
            {
                alpha[i] = pixels[i * 4 + 3] / 255f;
            }
            for (int pass = 0; pass < 4; pass++)
            {
                var blurred = new float[size * size];
                int step = pass % 2 == 0 ? 1 : size;
                const int radius = 5;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int position = step == 1 ? x : y;
                        float sum = 0;
                        for (int offset = -radius; offset <= radius; offset++)
                        {
                            if (position + offset >= 0 && position + offset < size)
                            {
                                sum += alpha[y * size + x + offset * step];
                            }
                        }
                        blurred[y * size + x] = sum / (2 * radius + 1);
                    }
                }
                alpha = blurred;
            }
            for (int i = 0; i < alpha.Length; i++)
            {
                int index = i * 4 + 3;
                float strength = Math.Max(0.12f, Math.Min(0.9f, alpha[i] * 2.6f));
                pixels[index] = (byte)(pixels[index] + (255 - pixels[index]) * strength);
            }
        }

        public static byte[] RenderIconLayer(Face face, bool pressed)
        {
            if (face == null)
            {
                return null;
            }
            const int size = Board.SourcePixels;
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var drawing = visual.RenderOpen())
            {
                PaintFace(drawing, face, pressed, true);
            }
            var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            var pixels = new byte[size * size * 4];
            rendered.CopyPixels(pixels, size * 4, 0);
            AddOutline(pixels, size);
            return pixels;
        }

        // upright pixels, DeckDevice.DrawKey turns them into what the deck wants
        public static byte[] RenderPixels(Face face, bool pressed)
        {
            var pixels = new byte[Board.SourcePixels * Board.SourcePixels * 4];
            RenderKey(face, Board.SourcePixels, false, pressed).CopyPixels(pixels, Board.SourcePixels * 4, 0);
            return pixels;
        }

        public static byte[] SolidPixels(Color color)
        {
            var pixels = new byte[Board.SourcePixels * Board.SourcePixels * 4];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = color.B;
                pixels[i + 1] = color.G;
                pixels[i + 2] = color.R;
            }
            return pixels;
        }

        public static byte[] ToJpeg(BitmapSource picture, int quality = 93)
        {
            var encoder = new JpegBitmapEncoder { QualityLevel = quality };
            encoder.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(picture, PixelFormats.Bgr24, null, 0)));
            var memory = new MemoryStream();
            encoder.Save(memory);
            return memory.ToArray();
        }

        public static void SavePng(BitmapSource picture, string path)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using (var openStream = System.IO.File.Create(path))
            {
                encoder.Save(openStream);
            }
        }
    }
}
