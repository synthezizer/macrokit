// The moving patterns: flow, rain, fire, stars and pulse.
using System;

namespace MacroKit
{
    public partial class Effects
    {
        /// <summary>Works out how bright every block is, from 0 to 1, for this moment.</summary>
        void DrawEffect(string name, double time, double elapsed)
        {
            switch (name)
            {
                case "rain":
                    Array.Clear(glow);
                    for (int column = 0; column < cellsWide / 2; column++)
                    {
                        for (int drop = 0; drop < 2; drop++)
                        {
                            double chance = Hash(column * 7 + drop * 131), speed = 14 + 26 * chance, tail = 14 + 18 * Hash(column + 57 + drop * 31), span = cellsHigh + tail + 30 * Hash(column * 3 + drop);
                            double head = (time * speed + Hash(column * 13 + drop * 17) * 500) % span;
                            for (int y = Math.Max(0, (int)(head - tail)); y <= Math.Min(cellsHigh - 1, (int)head); y++)
                            {
                                double distance = head - y, light = distance < 1.5 ? 1 : 0.72 * (1 - distance / tail) * (0.55 + 0.45 * Hash(column * 97 + y * 31 + (int)(time * 5 + chance * 9)));
                                for (int side = 0; side < 2; side++)
                                {
                                    int i = y * cellsWide + column * 2 + side;
                                    if (light > glow[i])
                                    {
                                        glow[i] = (float)light;
                                    }
                                }
                            }
                        }
                    }
                    break;
                case "fire":
                    StepFire();
                    if (elapsed > 0.05)
                    {
                        StepFire();
                    }
                    for (int i = 0; i < glow.Length; i++)
                    {
                        glow[i] = fire[i] * fire[i];
                    }
                    break;
                case "stars":
                    for (int i = 0; i < glow.Length; i++)
                    {
                        glow[i] = 0;
                    }
                    foreach (var star in stars)
                    {
                        star[2] -= elapsed * 0.38;
                        if (star[2] < 0.04)
                        {
                            star[0] = random.NextDouble() * 2 - 1;
                            star[1] = random.NextDouble() * 2 - 1;
                            star[2] = 1;
                        }
                        for (int trail = 0; trail < 10; trail++)
                        {
                            double depth = star[2] + trail * 0.012;
                            int x = (int)(cellsWide / 2.0 + star[0] * 26 / depth), y = (int)(cellsHigh / 2.0 + star[1] * 18 / depth);
                            if (x < 0 || y < 0 || x >= cellsWide || y >= cellsHigh)
                            {
                                continue;
                            }
                            float light = (float)((1 - star[2] * 0.75) * (1 - trail / 10.0));
                            if (light > glow[y * cellsWide + x])
                            {
                                glow[y * cellsWide + x] = light;
                            }
                        }
                    }
                    break;
                case "pulse":
                    if (time - levelsUpdatedAt > 0.06)
                    {
                        levelsUpdatedAt = time;
                        double peak = 0;
                        try
                        {
                            peak = Audio.Peak();
                        }
                        catch { }
                        loudest = Math.Max(0.05, Math.Max(peak, loudest * 0.995));
                        Array.Copy(levels, 0, levels, 1, levels.Length - 1);
                        levels[0] = (float)Math.Pow(peak / loudest, 1.6);
                    }
                    for (int x = 0; x < cellsWide; x++)
                    {
                        int bar = Math.Abs(x - cellsWide / 2) / 4;
                        bool slit = Math.Abs(x - cellsWide / 2) % 4 == 3;
                        double barHeight = 6 + 4 * Math.Sin(time * 1.6 + bar * 0.6) + levels[Math.Min(bar, levels.Length - 1)] * (cellsHigh / 2 - 6) * (1 - bar * 0.025);
                        for (int y = 0; y < cellsHigh; y++)
                        {
                            double distance = Math.Abs(y - (cellsHigh - 1) / 2.0);
                            glow[y * cellsWide + x] = slit || distance > barHeight ? 0 : (float)(0.35 + 0.6 * distance / (cellsHigh / 2.0));
                        }
                    }
                    break;
                default:   // flow, also while there is no cover or picture to show
                    for (int y = 0; y < cellsHigh; y++)
                    {
                        for (int x = 0; x < cellsWide; x++)
                        {
                            double across = x * 0.075, down = y * 0.085, warpedX = across + 1.3 * Math.Sin(down * 0.9 + time * 0.35), warpedY = down + 1.3 * Math.Sin(across * 0.8 - time * 0.28);
                            double wave = Math.Sin(warpedX * 1.2 + time * 0.5) + Math.Sin(warpedY * 1.7 - time * 0.4) + Math.Sin((warpedX + warpedY) * 0.9 + time * 0.3);
                            double closeness = 1 - Math.Abs(wave) / 1.9;
                            glow[y * cellsWide + x] = closeness <= 0 ? 0 : (float)(closeness * closeness * 0.95);
                        }
                    }
                    break;
            }
        }

        void StepFire()
        {
            for (int x = 0; x < cellsWide; x++)
            {
                fire[cellsHigh * cellsWide + x] = 0.82f + 0.18f * (float)random.NextDouble();
            }
            // flames: some columns cool faster than others, and that pattern wanders
            double seconds = clock.Elapsed.TotalSeconds;
            var cool = new float[cellsWide];
            for (int x = 0; x < cellsWide; x++)
            {
                cool[x] = (float)(0.012 + 0.04 * Math.Pow(0.5 + 0.5 * Math.Sin(x * 0.33 + 1.6 * Math.Sin(x * 0.11 + seconds * 0.9) + seconds * 0.5), 2));
            }
            for (int y = 0; y < cellsHigh; y++)
            {
                for (int x = 0; x < cellsWide; x++)
                {
                    int from = Math.Clamp(x + random.Next(3) - 1, 0, cellsWide - 1);
                    fire[y * cellsWide + x] = Math.Max(0, fire[(y + 1) * cellsWide + from] - cool[x] * (float)random.NextDouble());
                }
            }
        }

        static double Hash(int number)
        {
            unchecked
            {
                uint x = (uint)number * 2654435761u;
                x ^= x >> 15;
                x *= 2246822519u;
                x ^= x >> 13;
                return (x & 0xFFFFFF) / 16777216.0;
            }
        }
    }
}
