// The MACROKIT letters that slide across the deck when it starts.
using System;
using System.Collections.Generic;

namespace MacroKit
{
    public partial class Effects
    {
        // ---- intro: MACROKIT in letters as tall as the deck slides through, and the page appears behind the last one ----
        int letterScale = 8;   // cells per letter pixel, so that a letter fills the height of the deck
        const double IntroSpeed = 150;   // cells per second
        static readonly bool[,] introWord = MakeWord("MACROKIT");

        static bool[,] MakeWord(string text)
        {
            var font = new Dictionary<char, string>
            {
                ['M'] = "#...###.###.#.##.#.##...##...##...#",
                ['A'] = ".###.#...##...#######...##...##...#",
                ['C'] = ".###.#...##....#....#....#...#.###.",
                ['R'] = "####.#...##...#####.#.#..#..#.#...#",
                ['O'] = ".###.#...##...##...##...##...#.###.",
                ['K'] = "#...##..#.#.#..##...#.#..#..#.#...#",
                ['I'] = "#####..#....#....#....#....#..#####",
                ['T'] = "#####..#....#....#....#....#....#.."
            };
            var grid = new bool[text.Length * 6, 7];
            for (int letter = 0; letter < text.Length; letter++)
            {
                for (int i = 0; i < 35; i++)
                {
                    grid[letter * 6 + i % 5, i / 5] = font[text[letter]][i] == '#';
                }
            }
            return grid;
        }

        volatile bool introPlaying;
        double introStart;
        int revealedFrom, introFrames;   // revealedFrom = first column that already shows the page
        public bool IntroPlaying => introPlaying;
        public event Action IntroDone;   // finished or skipped; on the effects thread

        // the LCD needs a moment to light up
        public void StartIntro()
        {
            introStart = clock.Elapsed.TotalSeconds + 0.35;
            introFrames = 0;
            introPlaying = true;
            sendAll = true;
        }

        public void EndIntro()
        {
            introPlaying = false;
        }

        void DrawIntroLetters(double time)
        {
            int left = cellsWide - (int)(Math.Max(0, time - introStart) * IntroSpeed), end = left + introWord.GetLength(0) * letterScale;
            revealedFrom = Math.Clamp(end, 0, cellsWide);
            if (end <= 0)
            {
                introPlaying = false;
                return;
            }
            bool On(int x, int y) => x >= 0 && y >= 0 && x / letterScale < introWord.GetLength(0) && y / letterScale < 7 && introWord[x / letterScale, y / letterScale];
            for (int y = 0; y < cellsHigh; y++)
            {
                for (int x = 0; x < revealedFrom; x++)
                {
                    glow[y * cellsWide + x] = On(x - left, y - 1) ? 1 : On(x - left - 3, y - 4) ? 0.4f : 0;
                }
            }
        }
    }
}
