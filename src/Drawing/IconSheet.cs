// Cuts a sprite sheet (one picture with many icons on it) into icons.
// A spec, a small JSON file, can say where each icon is. The README explains how to write one. Without a spec the size of the cells is guessed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>What is wrong with a sheet or its spec, in plain words.</summary>
    public class IconSheetError : Exception
    {
        public IconSheetError(string text) : base(text) { }
    }

    /// <summary>One icon on a sheet. Name is empty as long as nobody gave it one.</summary>
    public class SheetIcon
    {
        public string Name = "";
        public Int32Rect Area;
    }

    /// <summary>A sprite sheet and the icons on it.</summary>
    public class IconSheet
    {
        public const int MostIcons = 1024;
        const int LargestSide = 8192;

        public readonly string Name;
        public readonly BitmapSource Picture;
        public List<SheetIcon> Icons = new();
        /// <summary>True if a spec said where everything is, so there is nothing left to set.</summary>
        public bool HasSpec;
        public int CellWidth, CellHeight, Margin, Gap;
        readonly byte[] pixels;

        /// <summary>Opens a sheet. The spec is optional: if it isn't given, a .json with the same name next to the picture is used.</summary>
        public IconSheet(string picturePath, string specPath = null)
        {
            Name = OwnIcons.CleanName(Path.GetFileNameWithoutExtension(picturePath));
            var picture = Pictures.FromFile(picturePath) ?? throw new IconSheetError("can't open this picture");
            if (picture.PixelWidth > LargestSide || picture.PixelHeight > LargestSide)
            {
                throw new IconSheetError("this picture is too large, " + LargestSide + " pixels is the most");
            }
            pixels = Pictures.Pixels(picture);
            Color? background = null;
            specPath ??= Path.ChangeExtension(picturePath, ".json");
            if (File.Exists(specPath))
            {
                background = ReadSpec(File.ReadAllText(specPath), picture.PixelWidth, picture.PixelHeight);
                HasSpec = true;
            }
            RemoveBackground(picture.PixelWidth, background);
            Picture = Pictures.FromPixels(pixels, picture.PixelWidth, picture.PixelHeight);
            if (!HasSpec)
            {
                CellWidth = CellHeight = GuessCell();
                CutIntoCells();
            }
        }

        // ---- the spec ----
        Color? ReadSpec(string text, int width, int height)
        {
            try
            {
                using var json = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                var root = json.RootElement;
                if (root.TryGetProperty("frames", out var frames))
                {
                    ReadFrames(frames);   // made by TexturePacker, Aseprite and others
                }
                else if (root.TryGetProperty("icons", out var icons) && icons.ValueKind == JsonValueKind.Object)
                {
                    foreach (var icon in icons.EnumerateObject())
                    {
                        var numbers = icon.Value.EnumerateArray().Select(number => number.GetInt32()).ToArray();
                        if (numbers.Length != 4)
                        {
                            throw new IconSheetError("\"" + icon.Name + "\" needs four numbers: left, top, width, height");
                        }
                        Add(icon.Name, numbers[0], numbers[1], numbers[2], numbers[3]);
                    }
                }
                else
                {
                    ReadCells(root, width, height);
                }
                foreach (var icon in Icons)
                {
                    var area = icon.Area;
                    if (area.X < 0 || area.Y < 0 || area.Width < 1 || area.Height < 1 || (long)area.X + area.Width > width || (long)area.Y + area.Height > height)
                    {
                        throw new IconSheetError("\"" + icon.Name + "\" is outside the picture, that is " + width + " x " + height);
                    }
                }
                if (Icons.Count == 0)
                {
                    throw new IconSheetError("there are no icons in the spec");
                }
                return root.TryGetProperty("transparent", out var color) ? (Color)ColorConverter.ConvertFromString(color.GetString()) : null;
            }
            catch (JsonException error)
            {
                throw new IconSheetError("the spec is not right, look at line " + ((error.LineNumber ?? 0) + 1));
            }
            catch (Exception error) when (error is not IconSheetError)
            {
                throw new IconSheetError("the spec has something in it that macrokit can't read");
            }
        }

        // icons in rows of the same size: the names go from left to right, then the next row
        void ReadCells(JsonElement root, int width, int height)
        {
            if (!root.TryGetProperty("cell", out var cell))
            {
                throw new IconSheetError("the spec needs \"cell\", the size of one icon, such as 32");
            }
            CellWidth = cell.ValueKind == JsonValueKind.Array ? cell[0].GetInt32() : cell.GetInt32();
            CellHeight = cell.ValueKind == JsonValueKind.Array ? cell[1].GetInt32() : CellWidth;
            Margin = root.TryGetProperty("margin", out var margin) ? margin.GetInt32() : 0;
            Gap = root.TryGetProperty("gap", out var gap) ? gap.GetInt32() : 0;
            var cells = Cells(width, height).ToList();
            var names = root.TryGetProperty("icons", out var icons) ? icons.EnumerateArray().Select(name => name.ValueKind == JsonValueKind.String ? name.GetString() : "").ToList() : new();
            if (names.Count > cells.Count)
            {
                throw new IconSheetError("the spec names " + names.Count + " icons, but only " + cells.Count + " fit on the picture");
            }
            for (int i = 0; i < names.Count; i++)
            {
                if (names[i] != "")
                {
                    Add(names[i], cells[i].X, cells[i].Y, cells[i].Width, cells[i].Height);
                }
            }
        }

        void ReadFrames(JsonElement frames)
        {
            var list = frames.ValueKind == JsonValueKind.Object ? frames.EnumerateObject().Select(frame => (frame.Name, frame.Value)) :
                frames.EnumerateArray().Select(frame => (Name: frame.GetProperty("filename").GetString(), Value: frame));
            foreach (var (name, frame) in list)
            {
                if (frame.TryGetProperty("rotated", out var rotated) && rotated.ValueKind == JsonValueKind.True)
                {
                    throw new IconSheetError("\"" + name + "\" lies on its side. turn off \"allow rotation\" in the app that made the sheet");
                }
                var area = frame.GetProperty("frame");
                Add(Path.GetFileNameWithoutExtension(name), area.GetProperty("x").GetInt32(), area.GetProperty("y").GetInt32(), area.GetProperty("w").GetInt32(), area.GetProperty("h").GetInt32());
            }
        }

        void Add(string name, int x, int y, int width, int height)
        {
            if (Icons.Count >= MostIcons)
            {
                throw new IconSheetError("that is more than " + MostIcons + " icons");
            }
            Icons.Add(new SheetIcon { Name = OwnIcons.CleanName(name), Area = new Int32Rect(x, y, width, height) });
        }

        // ---- cells ----
        IEnumerable<Int32Rect> Cells(int width, int height)
        {
            if (CellWidth < 4 || CellHeight < 4 || Margin < 0 || Gap < 0 || Margin > LargestSide || Gap > LargestSide)
            {
                throw new IconSheetError("an icon has to be at least 4 pixels wide and high");
            }
            if ((long)(width / (CellWidth + Gap) + 1) * (height / (CellHeight + Gap) + 1) > MostIcons * 4)
            {
                throw new IconSheetError("that makes too many icons, try a larger size");
            }
            for (int y = Margin; y + CellHeight <= height; y += CellHeight + Gap)
            {
                for (int x = Margin; x + CellWidth <= width; x += CellWidth + Gap)
                {
                    yield return new Int32Rect(x, y, CellWidth, CellHeight);
                }
            }
        }

        /// <summary>Cuts the sheet with the sizes that are set now. Names that were given stay with their place. Empty cells are left out.</summary>
        public void CutIntoCells()
        {
            var named = Icons.Where(icon => icon.Name != "").ToDictionary(icon => icon.Area, icon => icon.Name);
            var icons = Cells(Picture.PixelWidth, Picture.PixelHeight).Where(HasSomething).Select(area => new SheetIcon { Area = area, Name = named.GetValueOrDefault(area, "") }).ToList();
            Icons = icons.Count <= MostIcons ? icons : throw new IconSheetError("that is more than " + MostIcons + " icons, try a larger size");
        }

        byte AlphaAt(int x, int y) => pixels[(y * Picture.PixelWidth + x) * 4 + 3];

        bool HasSomething(Int32Rect area)
        {
            for (int y = area.Y; y < area.Y + area.Height; y++)
            {
                for (int x = area.X; x < area.X + area.Width; x++)
                {
                    if (AlphaAt(x, y) > 24)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // the smallest usual size whose lines run between the icons and not through them
        int GuessCell()
        {
            int width = Picture.PixelWidth, height = Picture.PixelHeight;
            foreach (int size in new[] { 16, 20, 24, 32, 40, 48, 64, 72, 80, 96, 100, 112, 128, 144, 192, 256, 512 })
            {
                if (width % size != 0 || height % size != 0)
                {
                    continue;
                }
                int cut = 0, solid = 0;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (AlphaAt(x, y) <= 24)
                        {
                            continue;
                        }
                        solid++;
                        if (x > 0 && x % size == 0 && AlphaAt(x - 1, y) > 24 || y > 0 && y % size == 0 && AlphaAt(x, y - 1) > 24)
                        {
                            cut++;
                        }
                    }
                }
                if (cut <= solid / 200)
                {
                    return size;
                }
            }
            return Math.Max(4, Math.Min(width, height));
        }

        // A sheet without any see-through part has a background colour. If all four corners agree on one, that is it
        void RemoveBackground(int width, Color? background)
        {
            if (background == null)
            {
                int height = pixels.Length / 4 / width;
                var corners = new[] { 0, width - 1, (height - 1) * width, height * width - 1 }.Select(i => (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2])).Distinct().ToArray();
                for (int i = 3; i < pixels.Length; i += 4)
                {
                    if (pixels[i] < 250)
                    {
                        return;
                    }
                }
                if (corners.Length > 1)
                {
                    return;
                }
                background = Color.FromRgb(corners[0].Item3, corners[0].Item2, corners[0].Item1);
            }
            var color = background.Value;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (Math.Abs(pixels[i] - color.B) <= 6 && Math.Abs(pixels[i + 1] - color.G) <= 6 && Math.Abs(pixels[i + 2] - color.R) <= 6)
                {
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = pixels[i + 3] = 0;
                }
            }
        }

        // ---- saving ----
        public BitmapSource PictureOf(SheetIcon icon) => new CroppedBitmap(Picture, icon.Area);

        /// <summary>Saves every icon. The ones without a name get a number, so they can still be picked for a key.</summary>
        public void SaveTo(string set)
        {
            int number = 0;
            foreach (var icon in Icons)
            {
                number++;
                OwnIcons.Save(set, icon.Name != "" ? icon.Name : "icon-" + number, PictureOf(icon));
            }
        }

        /// <summary>Saves the built-in icons as a sheet with its spec, to draw over and import again.</summary>
        public static void SaveTemplate(string picturePath)
        {
            const int cell = 64, columns = 10;
            const string transparent = "#202024";
            Draw.SavePng(Draw.RenderTemplate(cell, columns, (Color)ColorConverter.ConvertFromString(transparent)), picturePath);
            File.WriteAllText(Path.ChangeExtension(picturePath, ".json"), JsonSerializer.Serialize(new { cell, transparent, icons = Draw.Names }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
