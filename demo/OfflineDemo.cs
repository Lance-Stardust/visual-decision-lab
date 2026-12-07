using System;
using System.Drawing;
using System.Globalization;

namespace QijieFarm {
    // The production detector consumes a 960-wide BGRA buffer. Supply that same
    // interface directly from the fixture generator, without accessing a screen.
    internal sealed class Pixels {
        internal readonly int Width = 960, Height = 540;
        internal readonly byte[] Data;

        internal Pixels(Func<int, int, bool> foreground, Color ink) {
            Data = new byte[Width * Height * 4];
            for (int y = 0; y < Height; y++) {
                for (int x = 0; x < Width; x++) {
                    int i = (y * Width + x) * 4;
                    bool on = foreground(x, y);
                    Data[i] = on ? ink.B : (byte)85;
                    Data[i + 1] = on ? ink.G : (byte)58;
                    Data[i + 2] = on ? ink.R : (byte)31;
                    Data[i + 3] = 255;
                }
            }
        }
    }

    internal static class OfflineDemo {
        private static readonly GroundHazardVision Detector = new GroundHazardVision();
        private static int total, failed;

        private static double RadiusSquared(int x, int y, int cx, int cy) {
            double dx = (x - cx) / 125.0, dy = (y - cy) / 50.0;
            return dx * dx + dy * dy;
        }

        private static bool Ring(int x, int y) {
            return Math.Abs(RadiusSquared(x, y, 490, 350) - 1.0) <= .055;
        }

        private static void Check(string name, bool matches, string actual) {
            total++;
            if (!matches) failed++;
            Console.WriteLine("{0,-4}  {1,-30}  {2}", matches ? "PASS" : "FAIL", name, actual);
        }

        private static void Inspect(string name, Func<int, int, bool> draw, Color color, bool expected) {
            GroundHazardObservation found = Detector.Read(new Pixels(draw, color));
            Check(name, found.Visible == expected, "visible=" + found.Visible + "  " + found.Evidence);
        }

        private static void Replay(BattleMemory memory, string name, double time,
                                   bool entered, bool enemy, bool ended, bool expected) {
            memory.Update(time, entered, ended, false, false, enemy, .80);
            bool permitted = memory.Confirmed(time);
            Check(name, permitted == expected, "permit=" + permitted + "  " + memory.Reason);
        }

        private static int Main() {
            System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Console.WriteLine("Synthetic image fixtures / production geometric detector");
            Inspect("yellow ring", Ring, Color.Gold, true);
            Inspect("red ring, same geometry", Ring, Color.Red, false);
            Inspect("yellow filled ellipse", (x,y) => RadiusSquared(x,y,490,350) <= 1, Color.Gold, true);
            Inspect("yellow filled rectangle", (x,y) => x >= 365 && x <= 615 && y >= 300 && y <= 400,
                    Color.Gold, false);
            Inspect("yellow ring, HUD strip", (x,y) => Math.Abs(RadiusSquared(x,y,490,65)-1) <= .055,
                    Color.Gold, false);

            Console.WriteLine("\nOrdered observation replay / production evidence memory");
            var memory = new BattleMemory();
            Replay(memory, "bar without entry",        0, false, true,  false, false);
            Replay(memory, "entry observed",           1, true,  false, false, true);
            Replay(memory, "recent enemy observation", 2, false, true,  false, true);
            Replay(memory, "fresh evidence expires",   5, false, false, false, false);
            Replay(memory, "enemy returns in grace",   6, false, true,  false, true);
            Replay(memory, "exit clears permission",   7, false, true,  true,  false);
            Console.WriteLine("\n{0}/{1} fixture expectations matched.", total - failed, total);
            return failed == 0 ? 0 : 1;
        }
    }
}
