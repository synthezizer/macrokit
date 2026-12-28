// Builds the messages MacroKit sends to a deck: pictures, brightness and reset.
using System;
using System.Collections.Generic;

namespace MacroKit
{
    public partial class Board
    {
        // ---- reports to the deck, each exactly as long as Windows says they must be ----
        // Mirabox: 00 'C' 'R' 'T' 00 00 <name> <args>
        public static byte[] Command(int len, string name, params byte[] args)
        {
            var report = new byte[len];
            report[1] = 0x43;
            report[2] = 0x52;
            report[3] = 0x54;
            int i = 6;
            foreach (char letter in name)
            {
                report[i++] = (byte)letter;
            }
            foreach (byte argument in args)
            {
                report[i++] = argument;
            }
            return report;
        }

        /// <summary>Cuts one key's picture into messages the deck accepts.</summary>
        public IEnumerable<byte[]> PictureReports(int key, byte[] img, int len)
        {
            int pictureNumber = PictureNumbers[key], page = 0, head = Protocol switch
            {
                Protocol.Mirabox => 1,
                Protocol.Elgato => 8,
                _ => 16
            };
            int room = Protocol == Protocol.ElgatoFirst ? (img.Length + 1) / 2 : len - head;   // the first Stream Deck wants exactly two halves
            if (Protocol == Protocol.Mirabox)
            {
                yield return Command(len, "BAT", 0, 0, (byte)(img.Length >> 8), (byte)img.Length, (byte)pictureNumber);
            }
            for (int off = 0; off < img.Length; off += room, page++)
            {
                int length = Math.Min(room, img.Length - off);
                byte last = (byte)(off + length >= img.Length ? 1 : 0);
                var report = new byte[len];
                byte[] start = Protocol switch
                {
                    Protocol.Mirabox => new byte[1],
                    Protocol.Elgato => new byte[] { 2, 7, (byte)(pictureNumber - 1), last, (byte)length, (byte)(length >> 8), (byte)page, (byte)(page >> 8) },
                    _ => new byte[] { 2, 1, (byte)(Protocol == Protocol.ElgatoFirst ? page + 1 : page), 0, last, (byte)pictureNumber },
                };
                start.CopyTo(report, 0);
                Buffer.BlockCopy(img, off, report, head, length);
                yield return report;
            }
        }

        // Elgato settings go out as feature reports
        public byte[] BrightnessReport(int len, int pct) => PadTo(len, Protocol == Protocol.Elgato ? new byte[] { 3, 8, (byte)pct } : new byte[] { 5, 0x55, 0xAA, 0xD1, 1, (byte)pct });
        public byte[] ResetReport(int len) => PadTo(len, Protocol == Protocol.Elgato ? new byte[] { 3, 2 } : new byte[] { 0x0B, 0x63 });

        static byte[] PadTo(int len, byte[] content)
        {
            var report = new byte[Math.Max(len, 17)];
            content.CopyTo(report, 0);
            return report;
        }
    }
}
