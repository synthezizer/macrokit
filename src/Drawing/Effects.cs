// Effects across the whole deck. The keys are windows onto one picture: a field of blocks (or an image)
// that keeps going behind the gaps between keys. Icons are drawn on top, then each key is sent as its own picture.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>The moving background behind the keys.</summary>
    public partial class Effects
    {
        public static readonly string[] Names = { "off", "flow", "rain", "fire", "stars", "pulse", "cover", "picture" };
        const int KeyPixels = Board.SourcePixels, CellPixels = 7, KeyCells = 16, GapCells = 6, FrameRate = 15;
        // the panel in cells; set by FitToBoard, which only the effects thread calls once it runs
        int cols, rows, keyCount, cellsWide, cellsHigh;
        int pixelsWide => cellsWide * CellPixels;
        int pixelsHigh => cellsHigh * CellPixels;
        volatile Board board = Boards.Default, fittedBoard;

        public Board Board
        {
            get => board; set
            {
                board = value;
                backgroundSource = null;
                background = null;
                sendAll = true;
            }
        }

        void FitToBoard(Board board)
        {
            cols = board.Cols;
            rows = board.Rows;
            keyCount = board.GridCount;
            cellsWide = cols * KeyCells + (cols - 1) * GapCells;
            cellsHigh = rows * KeyCells + (rows - 1) * GapCells;
            glow = new float[cellsWide * cellsHigh];
            fire = new float[cellsWide * (cellsHigh + 1)];
            levels = new float[cellsWide / 8 + 1];
            Array.Clear(LastFrame);
            lock (ripples)
            {
                ripples.Clear();
            }
            letterScale = Math.Max(1, (cellsHigh - 4) / 7);
            fittedBoard = board;
            for (int i = 0; i < 160; i++)
            {
                StepFire();
            }
        }

        public volatile string Name = "off";
        public volatile bool Preview, Paused;
        public readonly byte[][] Icons = new byte[Boards.MaxKeys][];   // icons, premultiplied BGRA; null = empty key
        public readonly byte[][] LastFrame = new byte[Boards.MaxKeys][];
        public double FramesPerSecond;   // measured frames per second
        public event Action<byte[][]> FrameDrawn;   // copies for the window, only while Preview is on
        volatile uint[] palette = new uint[256];

        // PanelHeight = height of the panel it was made for
        class Background
        {
            public byte[] Pixels;
            public int Width, Height, PanelHeight;
        }

        volatile Background background;
        object backgroundSource;
        volatile bool sendAll;
        readonly DeckDevice deck;
        readonly List<(double x, double y, double t, bool sweep)> ripples = new();
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly Random random = new();
        float[] glow, fire;
        readonly double[][] stars = new double[190][];
        float[] levels;
        double levelsUpdatedAt, loudest = 0.05;

        public Effects(DeckDevice device)
        {
            deck = device;
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = new[] { random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1, random.NextDouble() };
            }
            FitToBoard(board);
            new Thread(Loop) { IsBackground = true, Name = "effects" }.Start();
        }

        public void SendAll()
        {
            sendAll = true;
        }

        public void Press(int key)
        {
            var newBoard = board;
            if (key < newBoard.GridCount)
            {
                AddRipple(key % newBoard.Cols * (KeyCells + GapCells) + KeyCells / 2, key / newBoard.Cols * (KeyCells + GapCells) + KeyCells / 2, false);
            }
        }

        public void Sweep()
        {
            AddRipple(0, 0, true);
        }

        void AddRipple(double x, double y, bool sweep)
        {
            lock (ripples)
            {
                if (ripples.Count > 7)
                {
                    ripples.RemoveAt(0);
                }
                ripples.Add((x, y, clock.Elapsed.TotalSeconds, sweep));
            }
        }

        // black, then the theme's accent, then nearly the icon colour
        public void SetColors(Color color, Color ink)
        {
            var colors = new uint[256];
            for (int i = 0; i < 256; i++)
            {
                double time = i / 255.0, first = Math.Min(1, time / 0.7), second = Math.Max(0, (time - 0.7) / 0.3) * 0.75;
                uint C(byte x, byte y) => (uint)(x * first * (1 - second) + y * second);
                colors[i] = C(color.B, ink.B) | C(color.G, ink.G) << 8 | C(color.R, ink.R) << 16;
            }
            palette = colors;
        }

        // UI thread: a picture that fills the panel; taller ones drift slowly up and down
        public void SetBackground(BitmapSource picture)
        {
            if (ReferenceEquals(picture, backgroundSource))
            {
                return;
            }
            backgroundSource = picture;
            var newBoard = board;
            int PicW = (newBoard.Cols * (KeyCells + GapCells) - GapCells) * CellPixels, PicH = (newBoard.Rows * (KeyCells + GapCells) - GapCells) * CellPixels;
            if (picture == null)
            {
                background = null;
                return;
            }
            double scale = Math.Max((double)PicW / picture.PixelWidth, (double)PicH / picture.PixelHeight), width = picture.PixelWidth * scale, height = picture.PixelHeight * scale;
            int drawnHeight = Math.Max(PicH, (int)Math.Min(height, PicH * 2));
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var drawing = visual.RenderOpen())
            {
                drawing.DrawImage(picture, new System.Windows.Rect((PicW - width) / 2, (drawnHeight - height) / 2, width, height));
                drawing.DrawRectangle(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), null, new System.Windows.Rect(0, 0, PicW, drawnHeight));
            }
            var rendered = new RenderTargetBitmap(PicW, drawnHeight, 96, 96, PixelFormats.Pbgra32);
            rendered.Render(visual);
            var pixels = new byte[PicW * drawnHeight * 4];
            rendered.CopyPixels(pixels, PicW * 4, 0);
            background = new Background { Pixels = pixels, Width = PicW, Height = drawnHeight, PanelHeight = PicH };
        }

        /// <summary>Draws and sends one frame after the other, on its own thread.</summary>
        void Loop()
        {
            SystemActions.LowerThisThread();   // moving pictures must never slow down a game
            var cur = new byte[Boards.MaxKeys][];
            int frames = 0;
            double since = 0, lastT = 0;
            bool noted = false, was = false;
            while (true)
            {
                try
                {
                    var newBoard = board;
                    if (newBoard != fittedBoard)
                    {
                        FitToBoard(newBoard);
                    }
                    if (was && !introPlaying)
                    {
                        was = false;
                        revealedFrom = 0;
                        sendAll = true;
                        if (deck.Connected)
                        {
                            Program.LogNote("intro, " + introFrames + " frames");
                        }
                        IntroDone?.Invoke();
                    }
                    was = introPlaying;
                    if ((Name == "off" && !introPlaying) || Paused || !(deck.Connected || Preview))
                    {
                        frames = 0;
                        Thread.Sleep(120);
                        continue;
                    }
                    double time = clock.Elapsed.TotalSeconds, wait = 1.0 / (introPlaying ? 30 : FrameRate) - (time - lastT);
                    if (wait > 0)
                    {
                        Thread.Sleep((int)(wait * 1000) + 1);
                    }
                    if (deck.Connected && !deck.Idle)
                    {
                        Thread.Sleep(3);
                        continue;
                    }   // never queue faster than the deck draws
                    time = clock.Elapsed.TotalSeconds;
                    double elapsed = Math.Min(0.2, time - lastT);
                    lastT = time;
                    bool all = sendAll;
                    sendAll = false;
                    var name = Name;
                    var picture = name is "cover" or "picture" ? background : null;
                    if (picture != null && (picture.Width != pixelsWide || picture.PanelHeight != pixelsHigh))
                    {
                        picture = null;
                    }
                    if (picture == null && name != "off")
                    {
                        DrawEffect(name, time, elapsed);
                    }
                    else
                    {
                        Array.Clear(glow);
                    }
                    DrawRipples(time);
                    if (was)
                    {
                        DrawIntroLetters(time);
                        introFrames++;
                    }
                    for (int i = 0; i < keyCount; i++)
                    {
                        DrawKey(i, cur[i] ??= new byte[KeyPixels * KeyPixels * 4], picture, time);
                        if (!all && LastFrame[i] != null && cur[i].AsSpan().SequenceEqual(LastFrame[i]))
                        {
                            continue;
                        }
                        if (deck.Connected)
                        {
                            deck.DrawKey(newBoard, i, cur[i], 84);
                        }
                        var old = LastFrame[i];
                        LastFrame[i] = cur[i];
                        cur[i] = old;
                    }
                    if (Preview)
                    {
                        var copy = new byte[keyCount][];
                        for (int i = 0; i < keyCount; i++)
                        {
                            copy[i] = (byte[])LastFrame[i].Clone();
                        }
                        FrameDrawn?.Invoke(copy);
                    }
                    if (frames++ == 0)
                    {
                        since = time;
                    }
                    else if (time - since > 8)
                    {
                        FramesPerSecond = (frames - 1) / (time - since);
                        frames = 0;
                        if (!noted && deck.Connected)
                        {
                            noted = true;
                            Program.LogNote("effects " + name + " at " + FramesPerSecond.ToString("0.0") + " fps");
                        }
                    }
                }
                catch (Exception error)
                {
                    Program.LogError(error);
                    Thread.Sleep(2000);
                }
            }
        }

        /// <summary>Puts together one key: its piece of the background with the icon on top.</summary>
        void DrawKey(int key, byte[] dst, Background picture, double time)
        {
            int keyX = key % cols * (KeyCells + GapCells), keyY = key / cols * (KeyCells + GapCells);
            var lay = Icons[key];
            var colors = palette;
            var output = MemoryMarshal.Cast<byte, uint>(dst.AsSpan());
            int drift = picture == null ? 0 : (int)((picture.Height - pixelsHigh) * (0.5 - 0.5 * Math.Cos(time / 9)));
            var src = picture == null ? default : MemoryMarshal.Cast<byte, uint>(picture.Pixels.AsSpan());
            for (int y = 0; y < KeyPixels; y++)
            {
                int row = (keyY + y / CellPixels) * cellsWide + keyX, sourceStart = picture == null ? 0 : (keyY * CellPixels + y + drift) * pixelsWide + keyX * CellPixels;
                for (int x = 0; x < KeyPixels; x++)
                {
                    int pixel = y * KeyPixels + x;
                    bool page = keyX + x / CellPixels >= revealedFrom;
                    float strength = glow[row + x / CellPixels];
                    uint color = colors[strength <= 0 ? 0 : strength >= 1 ? 255 : (int)(strength * 255)];
                    if (picture != null && page)
                    {
                        uint sourcePixel = src[sourceStart + x];
                        color = strength <= 0.01f ? sourcePixel & 0xFFFFFF : AddColors(sourcePixel, color);
                    }
                    if (lay != null && page)
                    {
                        int iconByte = pixel * 4;
                        uint behind = 255u - lay[iconByte + 3];
                        if (behind == 0)
                        {
                            color = (uint)(lay[iconByte] | lay[iconByte + 1] << 8 | lay[iconByte + 2] << 16);
                        }
                        else if (behind < 255)
                        {
                            color = Math.Min(255, lay[iconByte] + (color & 255) * behind / 255) | Math.Min(255, lay[iconByte + 1] + (color >> 8 & 255) * behind / 255) << 8 | Math.Min(255, lay[iconByte + 2] + (color >> 16 & 255) * behind / 255) << 16;
                        }
                    }
                    output[pixel] = color | 0xFF000000;
                }
            }
        }

        static uint AddColors(uint a, uint b) => Math.Min(255, (a & 255) + (b & 255)) | Math.Min(255, (a >> 8 & 255) + (b >> 8 & 255)) << 8 | Math.Min(255, (a >> 16 & 255) + (b >> 16 & 255)) << 16;

        // rings from pressed keys, and the diagonal sweep when the page changes
        void DrawRipples(double time)
        {
            (double x, double y, double t, bool sweep)[] active;
            lock (ripples)
            {
                ripples.RemoveAll(ripple => time - ripple.t > 1.3);
                if (ripples.Count == 0)
                {
                    return;
                }
                active = ripples.ToArray();
            }
            foreach (var ripple in active)
            {
                double age = time - ripple.t, radius = age * (ripple.sweep ? 190 : 85), strength = ripple.sweep ? 1.1 : 1.1 * (1 - age / 1.3);
                for (int y = 0; y < cellsHigh; y++)
                {
                    for (int x = 0; x < cellsWide; x++)
                    {
                        double distance = (ripple.sweep ? x + y : Math.Sqrt((x - ripple.x) * (x - ripple.x) + (y - ripple.y) * (y - ripple.y))) - radius;
                        if (distance > 8 || distance < -22)
                        {
                            continue;
                        }
                        glow[y * cellsWide + x] += (float)(strength * (distance > 0 ? Math.Exp(-distance * distance / 6) : Math.Exp(distance / 6)));   // sharp front, fading tail
                    }
                }
            }
        }
    }
}
