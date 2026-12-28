// Turns a finished key picture into the size, rotation and file format that this deck wants.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    public partial class Board
    {
        // ---- pictures: from 112 x 112 upright BGRx pixels to what the deck wants ----
        public const int SourcePixels = 112;

        /// <summary>Makes the picture for one key, ready to send.</summary>
        public byte[] Encode(byte[] pixels, int key, int quality)
        {
            int size = InputCodes[key] == 0 ? SmallKeyPixels : KeyPixels;
            var source = MemoryMarshal.Cast<byte, uint>(Resize(pixels, SourcePixels, size).AsSpan());
            var output = new byte[size * size * 4];
            var destination = MemoryMarshal.Cast<byte, uint>(output.AsSpan());
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int column = Mirror ? size - 1 - x : x;   // undo the mirror, then the turn
                    var (sourceX, sourceY) = Rotation switch
                    {
                        90 => (y, size - 1 - column),
                        180 => (size - 1 - column, size - 1 - y),
                        270 => (size - 1 - y, column),
                        _ => (column, y)
                    };
                    destination[y * size + x] = source[sourceY * size + sourceX];
                }
            }
            if (Protocol is Protocol.ElgatoMini or Protocol.ElgatoFirst)
            {
                return ToBmp(output, size);
            }
            return Draw.ToJpeg(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgr32, null, output, size * 4), quality);
        }

        // every target pixel is the average of what it covers; for the larger pictures of the Stream Deck + a plain blend
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (int at, float w)[][]> weights = new();

        static (int, float)[][] Weights(int size)
        {
            double ratio = (double)SourcePixels / size, half = Math.Max(1, ratio) / 2;
            var weights = new (int, float)[size][];
            for (int i = 0; i < size; i++)
            {
                double center = (i + 0.5) * ratio;
                var changes = new List<(int at, double w)>();
                for (int sourceIndex = (int)Math.Floor(center - half); sourceIndex <= (int)Math.Ceiling(center + half); sourceIndex++)
                {
                    if (Math.Min(sourceIndex + 1, center + half) - Math.Max(sourceIndex, center - half) is > 1e-9 and var overlap)
                    {
                        changes.Add((Math.Clamp(sourceIndex, 0, SourcePixels - 1), overlap));
                    }
                }
                double sum = changes.Sum(entry => entry.w);
                weights[i] = changes.Select(entry => (entry.at, (float)(entry.w / sum))).ToArray();
            }
            return weights;
        }

        /// <summary>Shrinks a picture smoothly.</summary>
        static byte[] Resize(byte[] source, int from, int size)
        {
            if (from == size)
            {
                return source;
            }
            var weightsPerPixel = weights.GetOrAdd(size, Weights);
            var halfway = new float[size * from * 3];
            var output = new byte[size * size * 4];
            for (int y = 0; y < from; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float blue = 0, green = 0, red = 0;
                    foreach (var (start, weight) in weightsPerPixel[x])
                    {
                        int q = (y * from + start) * 4;
                        blue += source[q] * weight;
                        green += source[q + 1] * weight;
                        red += source[q + 2] * weight;
                    }
                    int p = (y * size + x) * 3;
                    halfway[p] = blue;
                    halfway[p + 1] = green;
                    halfway[p + 2] = red;
                }
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float blue = 0, green = 0, red = 0;
                    foreach (var (start, weight) in weightsPerPixel[y])
                    {
                        int q = (start * size + x) * 3;
                        blue += halfway[q] * weight;
                        green += halfway[q + 1] * weight;
                        red += halfway[q + 2] * weight;
                    }
                    int p = (y * size + x) * 4;
                    output[p] = (byte)Math.Min(255, blue + 0.5f);
                    output[p + 1] = (byte)Math.Min(255, green + 0.5f);
                    output[p + 2] = (byte)Math.Min(255, red + 0.5f);
                }
            }
            return output;
        }

        static byte[] ToBmp(byte[] pixels, int size)
        {
            int row = (size * 3 + 3) / 4 * 4;
            var bytes = new byte[54 + row * size];
            var writer = new BinaryWriter(new MemoryStream(bytes));
            writer.Write((byte)'B');
            writer.Write((byte)'M');
            writer.Write(bytes.Length);
            writer.Write(0);
            writer.Write(54);
            writer.Write(40);
            writer.Write(size);
            writer.Write(size);
            writer.Write((short)1);
            writer.Write((short)24);
            writer.Write(0);
            writer.Write(row * size);
            writer.Write(3780);
            writer.Write(3780);
            writer.Write(0);
            writer.Write(0);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Buffer.BlockCopy(pixels, ((size - 1 - y) * size + x) * 4, bytes, 54 + y * row + x * 3, 3);
                }
            }
            return bytes;
        }
    }
}
