// The pixel critter. Everything is drawn from small rectangles on a 26 x 24 grid, 10 frames a second.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Critters
{
    public class Sprite : FrameworkElement
    {
        public const int W = 26, H = 24, Hats = 8;
        const int BX = 7, BY = 13; // top-left of the body

        public double Px = 4;
        public int Frame, Phase, Hat, Age;
        public Mood Mood;
        public Kind Kind;
        public bool Held; // being dragged

        static readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
        struct Block { public Rect At; public Brush Brush; }
        List<Block> drawn = new List<Block>(), next = new List<Block>();
        int ox, oy;

        public Sprite() { RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }

        protected override Size MeasureOverride(Size s) { return new Size(W * Px, H * Px); }

        void P(int x, int y, int w, int h, string color)
        {
            Brush b;
            if (!brushes.TryGetValue(color, out b))
            {
                b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
                b.Freeze();
                brushes[color] = b;
            }
            next.Add(new Block { At = new Rect((x + ox) * Px, (y + oy) * Px, w * Px, h * Px), Brush = b });
        }

        // Most frames look just like the one before, and working that out is far cheaper than redrawing the window.
        public void Refresh()
        {
            Compose();
            var same = next.Count == drawn.Count;
            for (int i = 0; same && i < next.Count; i++) same = next[i].Brush == drawn[i].Brush && next[i].At == drawn[i].At;
            if (!same) InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            Compose();
            foreach (var b in next) dc.DrawRectangle(b.Brush, null, b.At);
            var old = drawn;
            drawn = next;
            next = old;
        }

        // Body, shade, light, blush and eyes, in the order of Kind.
        static readonly string[][] Coats =
        {
            new[] { "#D97757", "#BD5D3E", "#E8957A", "#F2A08C", "#2B1B17" }, // Claude
            new[] { "#7C83F7", "#5E63D6", "#A3A8FC", "#C9A5FA", "#1D1B3A" }, // Codex
            new[] { "#4F8BF0", "#3A6FD0", "#84B2F9", "#B9A5F0", "#14233F" }, // Gemini
            new[] { "#2FB5A0", "#23917F", "#66D3C1", "#F5B8A0", "#0F2E29" }, // Antigravity
            new[] { "#5C5E6B", "#41424D", "#80828F", "#A3808F", "#FFFDF8" }, // Grok
            new[] { "#3E9BE8", "#2A7BC4", "#7CC0F6", "#F5A9B8", "#0E2A44" }  // Docker
        };
        string Body, Shade, Light, Blush, Ink;

        const string White = "#FFFDF8", Grey = "#C9C4BA", Dark = "#4A4642", Gold = "#F6C445", Green = "#6FA86B",
            Pink = "#F08BB0", Blue = "#6CA6DB", Red = "#D9483B", Purple = "#8E78C9";

        void Compose()
        {
            next.Clear();
            var coat = Coats[(int)Kind];
            Body = coat[0]; Shade = coat[1]; Light = coat[2]; Blush = coat[3]; Ink = coat[4];
            int f = Frame + Phase;
            int hop = 0, lean = 0, armL = 0, armR = 0;
            bool run = false, sit = false;

            switch (Mood)
            {
                case Mood.Typing: armL = f % 2; armR = 1 - f % 2; break;
                case Mood.Running: run = true; hop = f % 4 < 2 ? 1 : 0; lean = 1; break;
                case Mood.Team: hop = f % 8 < 2 ? 1 : 0; break;
                case Mood.Tool: armR = f % 6 < 3 ? -2 : 1; break;
                case Mood.Waiting: hop = Hop(f % 14); armR = f % 4 < 2 ? -3 : -2; armL = 0; break;
                case Mood.Done: hop = Hop(f % 10); armL = armR = -3; break;
                case Mood.Sleeping: sit = true; break;
                case Mood.Idle: hop = 0; break;
                default: hop = f % 16 < 2 ? 1 : 0; break;
            }
            if (Held) { run = true; sit = false; hop = 2; lean = 0; armL = armR = f % 2 == 0 ? -3 : -2; }
            if (Kind == Kind.Antigravity && !sit) hop += f % 12 < 6 ? 2 : 1; // it floats
            // New arrivals drop in from above.
            int drop = Age < 6 ? new[] { 12, 9, 5, 0, 2, 0 }[Age] : 0;
            hop += drop;

            ox = 0; oy = 0;
            int shrink = Math.Min(hop, 4) / 2;
            if (!Held) P(BX + shrink, 23, 12 - 2 * shrink, 1, "#38000000");

            Behind(f);
            ox = lean; oy = -hop;
            Critter(f, armL, armR, run, sit);
            ox = 0; oy = 0;
            if (!Held) InFront(f);
        }

        static int Hop(int t) { return t == 1 || t == 4 ? 2 : t == 2 || t == 3 ? 3 : 0; }

        void Critter(int f, int armL, int armR, bool run, bool sit)
        {
            int y = BY + (sit ? 2 : 0);
            // Sleeping critters breathe; the rest stand still between hops.
            int top = y + (sit && f % 24 >= 12 ? 1 : 0);
            int end = y + (sit ? 7 : 6), round = Kind == Kind.Claude || Kind == Kind.Gemini ? 0 : 1;
            P(BX, top + round, 12, end - top + 1 - 2 * round, Body);
            P(BX + round, top, 12 - 2 * round, 1, Light);
            P(BX + round, end, 12 - 2 * round, 1, Shade);

            // Arms
            if (Kind == Kind.Docker) { int wag = f % 8 < 4 ? 0 : 1; P(BX - 2, y + 2, 2, 2, Body); P(BX - 3, y + wag, 2, 2, Body); P(BX, y + 1, 1, 1, Body); }
            else { P(BX - 2, y + 3 + armL, 2, 2, Body); P(BX - 2, y + 4 + armL, 2, 1, Shade); }
            P(BX + 12, y + 3 + armR, 2, 2, Body); P(BX + 12, y + 4 + armR, 2, 1, Shade);

            // Legs
            if (Kind == Kind.Docker)
            {
                P(BX + 2, y + 5, 8, sit ? 2 : 1, "#D8EEFC"); // tummy, and the sea instead of legs
                if (!Held) for (int i = 0; i < 9; i++) P(BX - 3 + i * 2 + f / 4 % 2, 22 - oy, 1, 1, i % 2 == 0 ? "#9AD1F7" : "#5FB0EC");
            }
            else if (Kind == Kind.Antigravity && !sit)
            {
                P(BX + 2, y + 7, 2, 1 + f % 2, Gold); P(BX + 8, y + 7, 2, 2 - f % 2, Gold);
            }
            else if (!sit)
            {
                int[] legs = { 1, 3, 8, 10 };
                for (int i = 0; i < 4; i++)
                {
                    bool up = run && (i % 2 == 0) == (f % 2 == 0);
                    P(BX + legs[i] + (up ? 1 : 0), y + 7, 1, up ? 2 : 3, Shade);
                }
            }
            if (Kind == Kind.Codex && !sit) { P(BX + 5, y + 4, 1, 1, White); P(BX + 6, y + 5, 2, 1, White); } // a little >_
            Face(f, y + (sit ? 1 : 0));
            DrawHat(f, top);
        }

        void Face(int f, int y)
        {
            int lx = BX + 3, rx = BX + 8, ey = y + 2;
            P(BX + 1, y + 4, 2, 1, Blush); P(BX + 9, y + 4, 2, 1, Blush);
            if (Held) { P(lx, ey - 1, 1, 3, Ink); P(rx, ey - 1, 1, 3, Ink); P(BX + 5, y + 4, 2, 2, Ink); return; }
            if (Mood == Mood.Sleeping) { P(lx - 1, ey + 1, 2, 1, Ink); P(rx, ey + 1, 2, 1, Ink); return; }
            if (Mood == Mood.Done)
            {
                foreach (int x in new[] { lx, rx }) { P(x, ey, 1, 1, Ink); P(x - 1, ey + 1, 1, 1, Ink); P(x + 1, ey + 1, 1, 1, Ink); }
                P(BX + 5, y + 4, 2, 1, Ink);
                return;
            }
            int look = 0, up = 0;
            if (Mood == Mood.Thinking) { up = -1; look = 1; }
            else if (Mood == Mood.Typing) look = f % 12 < 6 ? 0 : 1;
            else if (Mood == Mood.Reading) look = (f / 3) % 4 == 0 ? -1 : (f / 3) % 4 == 2 ? 1 : 0;
            else if (Mood == Mood.Web || Mood == Mood.Tool) look = 1;
            else if (Mood == Mood.Idle) look = f % 80 < 14 ? -1 : f % 80 > 40 && f % 80 < 56 ? 1 : 0;
            if (f % 34 < 2) { P(lx + look, ey + 1, 1, 1, Ink); P(rx + look, ey + 1, 1, 1, Ink); }
            else
            {
                P(lx + look, ey + up, 1, 2, Ink); P(rx + look, ey + up, 1, 2, Ink);
            }
            if (Mood == Mood.Waiting) P(BX + 5, y + 4, 2, 2, Ink);
            if (Mood == Mood.Talking) P(BX + 5, y + 4, 2, f % 4 < 2 ? 2 : 1, Ink);
        }

        void DrawHat(int f, int y)
        {
            int c = BX + 5;
            if (Kind == Kind.Docker) // a stack of containers
            {
                P(BX + 1, y - 2, 3, 2, White); P(BX + 4, y - 2, 3, 2, Gold); P(BX + 7, y - 2, 3, 2, Red); P(BX + 4, y - 4, 3, 2, Green);
                P(BX + 2, y - 2, 1, 2, Grey); P(BX + 5, y - 2, 1, 2, "#D9A92E"); P(BX + 8, y - 2, 1, 2, "#B23A2E"); P(BX + 5, y - 4, 1, 2, "#568A53");
                return;
            }
            if (Kind == Kind.Gemini) // a twinkling star
            {
                int t = f % 10 < 5 ? 1 : 0;
                P(c, y - 5 + t, 1, 5 - t, "#C7B3FF"); P(c - 2 + t, y - 3, 5 - 2 * t, 1, "#C7B3FF"); P(c, y - 3, 1, 1, White);
                return;
            }
            switch (Hat % Hats)
            {
                case 0: // sprout
                    P(c, y - 2, 1, 2, Green); P(c - 2, y - 3, 2, 1, Green); P(c + 1, y - 4, 2, 1, "#8CC487"); P(c + 1, y - 3, 1, 1, "#8CC487"); break;
                case 1: // party hat
                    P(c - 2, y - 1, 6, 1, Blue); P(c - 1, y - 2, 4, 1, Gold); P(c, y - 3, 2, 1, Blue); P(c, y - 4, 2, 1, Pink); break;
                case 2: // bow
                    P(BX + 7, y - 2, 2, 3, Pink); P(BX + 10, y - 2, 2, 3, Pink); P(BX + 9, y - 1, 1, 1, "#C75A83"); break;
                case 3: // headphones
                    P(BX + 1, y - 2, 10, 1, Dark); P(BX, y - 1, 1, 3, Dark); P(BX + 11, y - 1, 1, 3, Dark);
                    P(BX - 1, y + 1, 2, 3, Purple); P(BX + 11, y + 1, 2, 3, Purple); break;
                case 4: // beanie
                    P(BX + 1, y - 1, 10, 1, White); P(BX + 2, y - 3, 8, 2, Red); P(c, y - 4, 2, 1, White); break;
                case 5: // flower
                    P(BX + 2, y - 3, 1, 1, White); P(BX + 1, y - 2, 3, 1, White); P(BX + 2, y - 1, 1, 1, White); P(BX + 2, y - 2, 1, 1, Gold); break;
                case 6: // crown
                    P(c - 2, y - 1, 6, 1, Gold); P(c - 2, y - 3, 1, 2, Gold); P(c, y - 2, 2, 1, Gold); P(c + 3, y - 3, 1, 2, Gold); P(c, y - 3, 1, 1, Red); break;
                default: // propeller cap
                    P(BX + 2, y - 1, 8, 1, Blue); P(BX + 3, y - 2, 6, 1, Gold); P(c, y - 3, 1, 1, Dark);
                    if (f % 4 < 2) P(c - 3, y - 4, 7, 1, Red); else P(c - 1, y - 4, 3, 1, Red);
                    break;
            }
        }

        void Behind(int f)
        {
            if (Mood != Mood.Running || Held || Kind == Kind.Docker) return;
            int t = f % 6; // dust kicked up behind
            P(4 - t / 2, 22 - t / 3, 2, 1, "#A0FFFFFF");
            P(5 - (t + 3) % 6, 21, 1, 1, "#80E8DFD2");
        }

        void InFront(int f)
        {
            switch (Mood)
            {
                case Mood.Thinking: Thought(f); break;
                case Mood.Talking:
                    Bubble(17, 2, 9, 6);
                    P(19, 4, 1 + f / 2 % 5, 1, Grey); P(19, 5, f / 2 % 5 > 2 ? 3 : 1, 1, Grey);
                    break;
                case Mood.Typing:
                    P(8, 17, 10, 5, Grey); P(9, 18, 8, 3, "#DAD5CB"); P(12, 19, 2, 1, Body); P(7, 22, 12, 1, Dark);
                    if (f % 3 == 0) P(4, 14 - f % 4, 1, 1, Gold);
                    if (f % 3 == 1) P(21, 13 - f % 4, 1, 1, White);
                    break;
                case Mood.Running:
                    P(20, 13 + f % 4, 1, 1, "#8CC8F0"); // a drop of sweat
                    break;
                case Mood.Reading:
                    P(7, 18, 12, 5, Red); P(8, 18, 5, 4, White); P(13, 18, 5, 4, White); P(13, 18, 1, 4, Grey);
                    P(9, 19, 3, 1, Grey); P(9, 21, 2, 1, Grey); P(15, 19, 2, 1, Grey); P(15, 21, 2, 1, Grey);
                    if (f % 20 < 3) P(12 - f % 20, 17, 3, 4, White); // page turn
                    break;
                case Mood.Web: Globe(f); break;
                case Mood.Team:
                    Mini(1, f % 6 < 2 ? 1 : 0, Purple); Mini(20, (f + 3) % 6 < 2 ? 1 : 0, Blue);
                    break;
                case Mood.Tool:
                    if (f % 6 < 3) { P(21, 9, 1, 6, "#9A6B43"); P(19, 8, 5, 2, Dark); }
                    else { P(20, 18, 5, 1, "#9A6B43"); P(23, 17, 2, 4, Dark); if (f % 6 == 3) { P(22, 21, 1, 1, Gold); P(25, 19, 1, 1, Gold); } }
                    P(20, 22, 6, 1, Grey);
                    break;
                case Mood.Waiting:
                    int j = f % 10 < 5 ? 0 : 1;
                    P(20, 1 + j, 5, 8, Gold); P(19, 2 + j, 7, 6, Gold); P(20, 9 + j, 1, 1, Gold);
                    P(22, 2 + j, 1, 4, "#2B1B17"); P(22, 7 + j, 1, 1, "#2B1B17");
                    break;
                case Mood.Done:
                    string[] c = { Gold, Pink, Blue, Green, Purple, White };
                    for (int i = 0; i < 12; i++)
                    {
                        int fall = (f + i * 5) % 22;
                        P((i * 7 + fall / 5) % W, fall, 1, 1, c[i % c.Length]);
                    }
                    break;
                case Mood.Sleeping:
                    int z = f / 3 % 12;
                    if (z > 0) Zed(18, 11 - z / 4, 3, "#7FA6E8");
                    if (z > 4) Zed(21, 6 - z / 5, 4, "#A3BFF0");
                    break;
            }
        }

        void Zed(int x, int y, int s, string c)
        {
            P(x, y, s, 1, c);
            for (int i = 1; i < s - 1; i++) P(x + s - 1 - i, y + i, 1, 1, c);
            P(x, y + s - 1, s, 1, c);
        }

        void Bubble(int x, int y, int w, int h)
        {
            P(x + 1, y, w - 2, h, White); P(x, y + 1, w, h - 2, White); P(x + 1, y + h, 1, 1, Grey);
            P(x + 1, y + h - 1, w - 2, 1, Grey); P(x + w - 1, y + 1, 1, h - 2, Grey); // edge that shows on light wallpapers
        }

        void Thought(int f)
        {
            Bubble(16, 2, 10, 5);
            P(17, 8, 2, 1, Grey); P(16, 10, 1, 1, Grey);
            int on = f / 3 % 4;
            for (int i = 0; i < 3; i++) P(18 + i * 2, 4, 1, 1, i < on ? Body : Grey);
        }

        void Globe(int f)
        {
            int y = 11 + (f % 12 < 6 ? 0 : 1);
            P(20, y, 4, 6, Blue); P(19, y + 1, 6, 4, Blue);
            int s = f / 2 % 6; // continents drift past
            for (int i = 0; i < 2; i++)
            {
                int x = 19 + (s + i * 3) % 6;
                P(x, y + 1 + i * 2, 1, 2, Green);
                if (x < 24) P(x + 1, y + 2 + i, 1, 1, Green);
            }
            P(20, y + 1, 1, 1, "#B5D8F5");
        }

        void Mini(int x, int hop, string color)
        {
            int y = 18 - hop;
            P(x, y, 5, 4, color); P(x + 1, y + 1, 1, 1, "#2B1B17"); P(x + 3, y + 1, 1, 1, "#2B1B17");
            P(x, y + 4, 1, 1, color); P(x + 4, y + 4, 1, 1, color);
        }
    }
}
