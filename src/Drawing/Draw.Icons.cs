// The built-in icons and the styles (icon packs) they can be drawn in.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    public static partial class Draw
    {
        static readonly Dictionary<string, Geometry[]> vectorIcons = new Dictionary<string, Geometry[]>();
        public static readonly List<string> Names = new List<string>();

        // ---- icon packs: ways to draw the built-in icons ---- the first three use the pixel icons, the rest the vector ones
        public static readonly string[] Packs = { "blocky", "dots", "scan", "smooth", "line", "solid", "tile", "neon", "retro" };
        public static string Pack = "blocky";
        public static bool Mono = true;   // everything in the two colours of the theme

        static bool IsPixel(string pack)
        {
            return pack == "blocky" || pack == "dots" || pack == "scan";
        }

        public static bool UsesPixelIcons
        {
            get
            {
                return IsPixel(Pack);
            }
        }

        // ---- hand drawn 16x16 pixel icons ----   # = white, + = accent
        static readonly Dictionary<string, string[]> pixelIcons = new Dictionary<string, string[]>();
        public static readonly List<string> PixelIconNames = new List<string>();

        static void LoadPixelIcons()
        {
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("blocks.txt")))
            {
                foreach (var part in reader.ReadToEnd().Replace("\r", "").Split(new[] { '[' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int end = part.IndexOf(']');
                    var name = part.Substring(0, end);
                    pixelIcons[name] = part.Substring(end + 1).Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    PixelIconNames.Add(name);
                }
            }
        }

        static void DrawCells(DrawingContext drawing, string[] rows, double x, double y, double cellSize, char want, Brush brush, string pack = "blocky")
        {
            if (pack == "dots")
            {
                for (int row = 0; row < rows.Length; row++)
                {
                    for (int i = 0; i < rows[row].Length; i++)
                    {
                        if (rows[row][i] == want)
                        {
                            drawing.DrawEllipse(brush, null, new Point(x + i * cellSize + cellSize / 2, y + row * cellSize + cellSize / 2), cellSize * 0.5, cellSize * 0.5);
                        }
                    }
                }
                return;
            }
            double height = pack == "scan" ? cellSize * 0.6 : cellSize;
            var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var pen = g.Open())
            {
                for (int row = 0; row < rows.Length; row++)
                {
                    for (int i = 0; i < rows[row].Length; i++)
                    {
                        if (rows[row][i] != want)
                        {
                            continue;
                        }
                        int runEnd = i;
                        while (runEnd < rows[row].Length && rows[row][runEnd] == want)
                        {
                            runEnd++;
                        }
                        pen.BeginFigure(new Point(x + i * cellSize, y + row * cellSize), true, true);
                        pen.LineTo(new Point(x + runEnd * cellSize, y + row * cellSize), false, false);
                        pen.LineTo(new Point(x + runEnd * cellSize, y + row * cellSize + height), false, false);
                        pen.LineTo(new Point(x + i * cellSize, y + row * cellSize + height), false, false);
                        i = runEnd;
                    }
                }
            }
            g.Freeze();
            drawing.DrawGeometry(brush, null, g);
        }

        static Draw()
        {
            LoadPixelIcons();
            using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("glyphs.txt")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var parts = line.Split('|');
                    if (parts.Length != 3)
                    {
                        continue;
                    }
                    var shape = Geometry.Parse("F1" + parts[1]);
                    var b = Geometry.Parse("F1" + parts[2]);
                    shape.Freeze();
                    b.Freeze();
                    vectorIcons[parts[0]] = new[] { shape, b };
                    Names.Add(parts[0]);
                }
            }
            // icons that only exist as pixels get a vector version made of squares
            foreach (var name in PixelIconNames)
            {
                if (!vectorIcons.ContainsKey(name))
                {
                    vectorIcons[name] = new[] { Squares(pixelIcons[name], '+'), Squares(pixelIcons[name], '#') };
                    Names.Add(name);
                }
            }
        }

        static Geometry Squares(string[] rows, char want)
        {
            const double cellSize = 14;
            double x = 128 - rows[0].Length * cellSize / 2, y = 128 - rows.Length * cellSize / 2;
            var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
            for (int row = 0; row < rows.Length; row++)
            {
                for (int i = 0; i < rows[row].Length; i++)
                {
                    if (rows[row][i] == want)
                    {
                        shape.Children.Add(new RectangleGeometry(new Rect(x + i * cellSize, y + row * cellSize, cellSize, cellSize)));
                    }
                }
            }
            shape.Freeze();
            return shape;
        }

        public static void DrawIcon(DrawingContext drawing, string name, Color accent, double centerX, double centerY, double size, bool dim, string pack = null)
        {
            if (name == null)
            {
                return;
            }
            if (name.StartsWith("px:"))
            {
                name = name.Substring(3);   // older settings name the pixel icons this way
            }
            if ((pack == null || name.StartsWith("own:")) && OwnIcons.Find(name) is { } own)
            {
                OwnIcons.Paint(drawing, own, accent, ((SolidColorBrush)White).Color, centerX, centerY, size, dim);
                return;
            }
            pack = pack ?? Pack;
            string[] rows;
            if (IsPixel(pack) && pixelIcons.TryGetValue(name, out rows))
            {
                double cellSize = Math.Max(1, Math.Round(size / 16)), x = Math.Round(centerX - rows[0].Length * cellSize / 2), y = Math.Round(centerY - rows.Length * cellSize / 2);
                if (dim)
                {
                    drawing.PushOpacity(0.42);
                }
                else
                {
                    DrawCells(drawing, rows, x, y, cellSize, '+', MakeBrush(accent), pack);
                }
                DrawCells(drawing, rows, x, y, cellSize, '#', White, pack);
                if (dim)
                {
                    drawing.Pop();
                }
                return;
            }
            Geometry[] shapes;
            if (!vectorIcons.TryGetValue(name, out shapes))
            {
                return;
            }
            drawing.PushTransform(new MatrixTransform(size / 256, 0, 0, size / 256, centerX - size / 2, centerY - size / 2));
            var brush = MakeBrush(accent);
            bool tile = pack == "tile";
            if (tile)
            {
                if (!dim)
                {
                    drawing.DrawRoundedRectangle(brush, null, new Rect(8, 8, 240, 240), 52, 52);
                }
                drawing.PushTransform(new ScaleTransform(0.68, 0.68, 128, 128));
            }
            // dim (switched off) is only the outline, in every pack
            if (dim)
            {
                drawing.PushOpacity(0.42);
                drawing.DrawGeometry(White, null, shapes[1]);
                drawing.Pop();
            }
            else
            {
                switch (pack)
                {
                    case "line":
                    case "tile":
                        drawing.DrawGeometry(White, null, shapes[1]);
                        break;
                    case "solid":
                        drawing.DrawGeometry(White, null, shapes[0]);
                        drawing.DrawGeometry(brush, new Pen(brush, 3), shapes[1]);
                        break;
                    case "neon":
                        foreach (var (width, opacity) in new[] { (44.0, 0.22), (24.0, 0.4), (10.0, 0.9) })
                        {
                            drawing.PushOpacity(opacity);
                            drawing.DrawGeometry(null, new Pen(brush, width) { LineJoin = PenLineJoin.Round }, shapes[1]);
                            drawing.Pop();
                        }
                        drawing.DrawGeometry(White, null, shapes[1]);
                        break;
                    case "retro":
                        drawing.PushTransform(new TranslateTransform(16, 16));
                        drawing.DrawGeometry(brush, null, shapes[0]);
                        drawing.DrawGeometry(brush, null, shapes[1]);
                        drawing.Pop();
                        drawing.DrawGeometry(White, null, shapes[1]);
                        break;
                    default:
                        drawing.DrawGeometry(brush, null, shapes[0]);
                        drawing.DrawGeometry(White, null, shapes[1]);
                        break;
                }
            }
            if (tile)
            {
                drawing.Pop();
            }
            drawing.Pop();
        }

        /// <summary>All built-in icons in greys, row by row, for people to draw their own over.</summary>
        // on a dark background, because white lines can't be seen on white
        public static BitmapSource RenderTemplate(int cell, int columns, Color background)
        {
            int rows = (Names.Count + columns - 1) / columns;
            var visual = new DrawingVisual();
            var before = White;
            White = Brushes.White;
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawRectangle(MakeBrush(background), null, new Rect(0, 0, columns * cell, rows * cell));
                for (int i = 0; i < Names.Count; i++)
                {
                    DrawIcon(drawing, Names[i], Color.FromRgb(0x70, 0x70, 0x70), (i % columns + 0.5) * cell, (i / columns + 0.5) * cell, cell, false, Pack);
                }
            }
            White = before;
            var rendered = new RenderTargetBitmap(columns * cell, rows * cell, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            rendered.Freeze();
            return rendered;
        }

        public static BitmapSource RenderIcon(string name, Color accent, int size, string pack = null)
        {
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                DrawIcon(drawing, name, accent, size / 2.0, size / 2.0, size, false, pack);
            }
            var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            rendered.Freeze();
            return rendered;
        }
    }
}
