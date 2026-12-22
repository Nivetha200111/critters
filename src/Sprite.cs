// The critters: enchanted castle objects in tiny retro pixels. Bodies and props are drawn as shapes on a stage 104 wide
// and 96 high with the floor at 92, without smoothing and with stepped shading, onto a grid of 78 by 72 pixels, with some room above for hopping.
// Faces are placed on that grid pixel by pixel. Every finished frame is kept, so a repeated pose costs nothing.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Critters
{
    public class Sprite : FrameworkElement
    {
        public const int W = 26, H = 27, Forms = 7; // the size in units of Px
        const int PixelsWide = 78, PixelsHigh = 81, Headroom = 9;
        const double Grid = 0.75; // pixels per unit of the stage
        public double Px = 4;
        public int Frame, Phase, Form, Age;
        public Mood Mood;
        public Kind Kind;
        public bool Held; // being dragged
        public double[] Levels = new double[0]; // for the clock: the fullest limit, then the weekly ones, in percent

        // Everything that can differ between two frames. When it is the same, nothing is redrawn.
        struct Pose { public int Lift, Squash, Lean, Bend, Magic, ArmL, ArmR, LookX, LookY, Eyes, Mouth, Beat, Flicker, Look, Dial; }
        const int Open = 0, Shut = 1, Happy = 2, Wide = 3, Wink = 4, Joy = 5; // eyes
        const int Swirl = 32, Moment = 300; // frames in one turn of the dust, and between two quirks at rest
        const int Smile = 0, Laugh = 1, Oh = 2, Hmm = 3, Sleepy = 4, Grin = 5; // mouths
        Pose shown, p;

        protected override Size MeasureOverride(Size s) { return new Size(W * Px, H * Px); }

        // Sharp when a pixel covers a whole number of screen pixels, and evenly blended when it does not.
        void Sharpen()
        {
            var source = PresentationSource.FromVisual(this);
            double each = Px * W / PixelsWide * (source == null || source.CompositionTarget == null ? 1 : source.CompositionTarget.TransformToDevice.M11);
            var mode = Math.Abs(each - Math.Round(each)) < 0.02 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
            if (RenderOptions.GetBitmapScalingMode(this) != mode) RenderOptions.SetBitmapScalingMode(this, mode);
        }

        protected override Size ArrangeOverride(Size s) { Sharpen(); return s; }

        public void Refresh() { if (!Strike().Equals(shown)) InvalidateVisual(); }

        static int Wave(int f, int length, double height) { return (int)Math.Round(Math.Sin(f * 2 * Math.PI / length) * height); }

        Pose Strike()
        {
            int f = Frame + Phase, blink = f % 46;
            var n = new Pose { Look = (int)Mood * 1000 + (int)Kind * 100 + Form * 2 + (Held ? 1 : 0), Eyes = blink < 2 ? Shut : Open };
            foreach (var level in Levels) n.Dial = n.Dial * 101 + (int)level + 1;
            switch (Mood)
            {
                case Mood.Typing: n.ArmR = Wave(f, 4, 3); n.LookX = 2; n.LookY = 2; n.Beat = f % 8; break;
                case Mood.Running: n.Lift = Math.Abs(Wave(f, 8, 6)); n.Squash = n.Lift < 2 ? 2 : -1; n.Lean = 6; n.ArmL = Wave(f, 8, 8); n.ArmR = -n.ArmL; n.Mouth = Laugh; n.Beat = f % 8; break;
                case Mood.Reading: n.LookY = 2; n.LookX = f / 5 % 4 - 2; n.Beat = f % 40 < 6 ? f % 40 : 0; break;
                case Mood.Web: n.LookX = 3; n.Mouth = Grin; n.ArmR = -6 + Wave(f, 12, 2); n.Beat = f / 2 % 12; break;
                case Mood.Team: n.Lift = Math.Abs(Wave(f, 16, 3)); n.ArmL = n.ArmR = -5; n.Mouth = Laugh; n.Beat = f % 12; break;
                case Mood.Tool: n.LookX = 2; n.ArmR = f % 8 < 4 ? -10 : 2; n.Squash = f % 8 == 4 ? 2 : 0; n.Beat = f % 8; break;
                case Mood.Talking: n.Mouth = f % 6 < 3 ? Laugh : Smile; n.ArmR = -5 + Wave(f, 12, 3); n.Beat = f / 2 % 6; break;
                case Mood.Waiting: n.Lift = Hop(f % 16); n.Squash = f % 16 == 0 || f % 16 == 7 ? 3 : n.Lift > 4 ? -2 : 0; n.ArmR = -15 + Wave(f, 6, 4); if (n.Eyes == Open) n.Eyes = Wide; n.Mouth = Laugh; n.Beat = f / 3 % 2; break;
                case Mood.Done: n.Lift = Hop(f % 12); n.Squash = f % 12 == 0 || f % 12 == 7 ? 3 : n.Lift > 4 ? -2 : 0; n.ArmL = n.ArmR = -14; n.Eyes = Happy; n.Mouth = Laugh; n.Beat = f % 24; break;
                case Mood.Sleeping: n.Eyes = Shut; n.Mouth = Sleepy; n.Squash = Wave(f / 4, 12, 1.4); n.Beat = f / 6 % 8; break;
                case Mood.Idle: n.Mouth = Grin; n.LookX = f % 160 > 90 && f % 160 < 110 ? 3 : 0; n.Squash = f % 40 < 20 ? 0 : 1; if (n.Eyes == Open) n.Eyes = Joy; break; // breathing
                default: n.LookX = 2; n.LookY = -3; n.Mouth = Hmm; n.ArmR = -8; n.Beat = f / 4 % 4; break;
            }
            if (Mood != Mood.Running) n.Bend = Kind == Kind.Docker ? -3 : Kind == Kind.Usage ? 4 : new[] { 8, -5, 5, -6, 4, -4, 6 }[Form % Forms];
            if (Mood == Mood.Talking || Mood == Mood.Team || Mood == Mood.Waiting || Mood == Mood.Done) n.Bend = Wave(f / 2, 12, 9);
            else if (Mood == Mood.Thinking) n.Bend += Wave(f / 4, 12, 3);
            else if (Mood == Mood.Sleeping) n.Bend = -n.Bend / 2;
            // Fairy dust: all the time when something is up, now and then otherwise, never during a nap.
            bool special = Mood == Mood.Waiting || Mood == Mood.Done || Mood == Mood.Thinking || Age < Swirl;
            int every = special ? Swirl : Mood == Mood.Idle ? Moment : Swirl * 3;
            n.Magic = Mood == Mood.Sleeping || f % every >= Swirl ? -1 : f % Swirl / 2 * 2;
            if (Kind == Kind.Antigravity && Mood != Mood.Sleeping) { n.Lift += 6 + Wave(f / 2, 12, 2); n.Beat += 100 * (f / 3 % 4); }
            if (Held) { n.Lift = 8; n.Squash = -3; n.Lean = Wave(f, 8, 7); n.Bend = 0; n.ArmL = n.ArmR = -14 + Wave(f, 4, 3); n.Eyes = Wide; n.Mouth = Oh; }
            if (Age < 6) { n.Lift += new[] { 48, 34, 16, 0, 5, 0 }[Age]; n.Squash = Age == 3 ? 5 : 0; } // new arrivals drop in
            if (Mood == Mood.Idle || Mood == Mood.Waiting) Watch(ref n);
            if (Mood == Mood.Idle && !Held && f % Moment < 26) Quirk(f % Moment, ref n);
            if (n.Mouth == Laugh && n.Eyes == Open) n.Eyes = Joy; // a real smile reaches the eyes
            // At rest only fire and stars still move, so that nothing else has to be redrawn.
            bool fire = Kind != Kind.Docker && Kind != Kind.Usage && (Form % Forms == 0 || Form % Forms == 5);
            if (Mood == Mood.Idle) n.Flicker = fire || Kind == Kind.Gemini ? f / 6 % 4 : 0;
            else if (Mood != Mood.Sleeping) n.Flicker = f / 2 % 4;
            return n;
        }

        // Everyone has a little habit of their own, shown now and then while there is nothing to do.
        void Quirk(int t, ref Pose n)
        {
            n.Mouth = Laugh;
            if (Kind == Kind.Docker) { n.ArmL = n.ArmR = Wave(t, 8, 9); n.Eyes = Happy; return; } // flaps its doors
            if (Kind == Kind.Usage) { n.Mouth = Oh; n.Eyes = Wide; n.LookX = t < 13 ? -4 : 4; n.ArmL = -8; n.ArmR = -8 + Wave(t, 4, 3); n.Bend = t < 13 ? -5 : 5; return; } // worries about the time
            switch (Form % Forms)
            {
                case 0: n.Eyes = Wink; n.Mouth = Grin; n.Bend += (int)(12 * Math.Sin(t * Math.PI / 25)); n.ArmR = -(int)(14 * Math.Sin(t * Math.PI / 25)); break; // winks and bows
                case 1: n.Eyes = Happy; n.Squash = Wave(t, 6, 2); n.ArmR = t % 6 < 3 ? -9 : 0; break; // chuckles until the lid rattles
                case 2: n.Eyes = Happy; n.Lift = Math.Abs(Wave(t, 12, 9)); n.Squash = n.Lift < 2 ? 3 : -1; break; // giggles and hops
                case 3: n.Eyes = Happy; n.Bend = Wave(t, 12, 14); n.ArmL = Wave(t, 12, 10); n.ArmR = -n.ArmL; break; // twirls
                case 4: n.Eyes = Joy; n.Beat = 1 + t % 2; n.Squash = Wave(t, 4, 2); break; // wags its tail
                case 5: n.Eyes = t < 16 ? Shut : Joy; n.Mouth = t < 16 ? Oh : Laugh; n.Squash = t < 16 ? -t / 4 : 4; break; // takes a deep breath and puffs
                default: n.Eyes = Wink; n.Mouth = Grin; n.Bend = Wave(t, 26, 9); n.ArmL = -10; break; // admires itself
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point p);

        // Looks at the mouse pointer when it is near enough to be interesting.
        void Watch(ref Pose n)
        {
            System.Drawing.Point mouse;
            if (PresentationSource.FromVisual(this) == null || !GetCursorPos(out mouse)) return;
            var me = PointToScreen(new Point(ActualWidth / 2, ActualHeight / 2));
            double dx = mouse.X - me.X, dy = mouse.Y - me.Y, far = Math.Sqrt(dx * dx + dy * dy);
            if (far > 900) return;
            n.LookX = far < 30 ? 0 : (int)Math.Round(dx / far * 2) * 2;
            n.LookY = far < 30 ? 0 : (int)Math.Round(dy / far) * 3;
        }

        static int Hop(int t) { return t < 1 || t > 6 ? 0 : new[] { 0, 6, 10, 12, 10, 6, 0 }[t]; }

        // ---- Drawing tools. Every shape, brush and pen is made once and kept.

        DrawingContext dc;
        static readonly Dictionary<string, Geometry> shapes = new Dictionary<string, Geometry>();
        static readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();
        static readonly Dictionary<string, Pen> pens = new Dictionary<string, Pen>();

        static Color Tone(string c) { return (Color)ColorConverter.ConvertFromString(c); }

        static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        // "#main" or "#top>#bottom" for shading
        static Brush Ink(string c)
        {
            Brush b;
            if (c == null) return null;
            if (brushes.TryGetValue(c, out b)) return b;
            var two = c.Split('>');
            if (two.Length == 1) b = new SolidColorBrush(Tone(c));
            else
            {
                const int steps = 4;
                var bands = new GradientStopCollection();
                for (int i = 0; i < steps; i++)
                {
                    var tone = Mix(Tone(two[0]), Tone(two[1]), i / (steps - 1.0));
                    bands.Add(new GradientStop(tone, i / (double)steps));
                    bands.Add(new GradientStop(tone, (i + 1) / (double)steps));
                }
                b = new LinearGradientBrush(bands, new Point(0.2, 0), new Point(0.8, 1));
            }
            b.Freeze();
            return brushes[c] = b;
        }

        static Pen Line(string c, double width)
        {
            Pen pen;
            if (c == null) return null;
            var key = c + width;
            if (pens.TryGetValue(key, out pen)) return pen;
            pen = new Pen(Ink(c), Math.Max(width, 1 / Grid)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pens[key] = pen;
        }

        static Geometry Shape(string path)
        {
            Geometry g;
            if (shapes.TryGetValue(path, out g)) return g;
            g = Geometry.Parse(path);
            g.Freeze();
            return shapes[path] = g;
        }

        void Fill(string path, string fill, string line = null, double width = 1.5) { dc.DrawGeometry(Ink(fill), Line(line, width), Shape(path)); }
        void Stroke(string path, string line, double width) { dc.DrawGeometry(null, Line(line, width), Shape(path)); }
        void Oval(double x, double y, double rx, double ry, string fill, string line = null, double width = 1.5) { dc.DrawEllipse(Ink(fill), Line(line, width), new Point(x, y), rx, ry); }
        void Box(double x, double y, double w, double h, double r, string fill, string line = null, double width = 1.5) { dc.DrawRoundedRectangle(Ink(fill), Line(line, width), new Rect(x, y, w, h), r, r); }
        void Tube(string path, string fill, double width) { Stroke(path, Edge, width + 2.6); Stroke(path, fill, width); }
        void At(double x, double y, double turn = 0, double sx = 1, double sy = 1)
        {
            var m = Matrix.Identity;
            m.Scale(sx, sy);
            m.Rotate(turn);
            m.Translate(x, y);
            dc.PushTransform(new MatrixTransform(m));
        }
        void Back() { dc.Pop(); }

        // Light, main, dark, outline and eyes, in the order of Kind.
        static readonly string[][] Coats =
        {
            new[] { "#FFE28A", "#E8A53A", "#A9611F", "#4A220E", "#E08A1E" }, // Claude: antique gold
            new[] { "#C9B8FF", "#8F79EE", "#5B45B8", "#2C1D63", "#8A5CF0" }, // Codex: violet
            new[] { "#B5DAFF", "#5B9DF2", "#2F67BE", "#14305F", "#2E8BF0" }, // Gemini: sapphire
            new[] { "#A9F2DF", "#3FC2A8", "#1F8371", "#0C4138", "#18B08A" }, // Antigravity: jade
            new[] { "#C4C8D8", "#787D95", "#454960", "#1E2030", "#D0506A" }, // Grok: pewter
            new[] { "#A8E0FF", "#4AA9EA", "#1F6FB0", "#0D3557", "#2AA0E8" }, // Docker: harbour blue
            new[] { "#E9B26B", "#B87434", "#7A4519", "#3E200A", "#5FA03A" }  // Usage: walnut
        };
        string Light, Main, Deep, Edge, Iris;

        const string China = "#FFFDF6>#F3DFC2", ChinaEdge = "#6B4632", Gold = "#FFE9A0>#D9982B", GoldEdge = "#7A4C10", Dark = "#2A1712", Shine = "#99FFFFFF";

        static readonly Dictionary<string, ImageSource> frames = new Dictionary<string, ImageSource>();

        protected override void OnRender(DrawingContext screen)
        {
            p = shown = Strike();
            var key = string.Join(",", p.Lift, p.Squash, p.Lean, p.Bend, p.ArmL, p.ArmR, p.LookX, p.LookY, p.Eyes, p.Mouth, p.Beat, p.Flicker, p.Look, p.Dial);
            ImageSource frame;
            if (!frames.TryGetValue(key, out frame))
            {
                if (frames.Count >= 400) frames.Clear(); // 9 MB at most
                frames[key] = frame = Paint();
            }
            var all = new Rect(0, 0, W * Px, H * Px);
            screen.DrawImage(frame, all);
            if (p.Magic < 0) return;
            screen.DrawImage(Dust(p.Magic), all);
        }

        // ---- Magic

        static readonly ImageSource[] dust = new ImageSource[Swirl];
        static ImageSource glow;

        // Warm light around the critter, fading out in a dotted pattern as old games did it.
        static ImageSource Glow()
        {
            if (glow != null) return glow;
            int[] order = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            var bits = new byte[PixelsWide * PixelsHigh * 4] /* blue, green, red, alpha */;
            for (int y = 0; y < PixelsHigh; y++)
                for (int x = 0; x < PixelsWide; x++)
                {
                    double dx = (x - 38.5) / 38, dy = (y - 47) / 33.0;
                    double strength = Math.Max(0, 1 - Math.Sqrt(dx * dx + dy * dy)) * 4;
                    int level = (int)(strength + (order[y % 4 * 4 + x % 4] + 0.5) / 16);
                    int i = (y * PixelsWide + x) * 4, alpha = level * 24;
                    bits[i] = (byte)(150 * alpha / 255); bits[i + 1] = (byte)(228 * alpha / 255); bits[i + 2] = (byte)alpha; bits[i + 3] = (byte)alpha;
                }
            glow = BitmapSource.Create(PixelsWide, PixelsHigh, 96, 96, PixelFormats.Pbgra32, null, bits, PixelsWide * 4);
            glow.Freeze();
            return glow;
        }

        // A trail of sparkles that winds upwards around the critter, fainter on the far side.
        static ImageSource Dust(int turn)
        {
            if (dust[turn] != null) return dust[turn];
            var v = new DrawingVisual();
            using (var d = v.RenderOpen())
                for (int k = 0; k < 26; k++)
                {
                    double up = (turn * 1.5 - k * 0.75) / Swirl;
                    if (up < 0 || up > 1) continue;
                    double angle = up * 3 * Math.PI + 0.6;
                    bool near = Math.Sin(angle) > 0;
                    if (!near && k % 3 == 1) continue;
                    int x = (int)(38.5 + Math.Cos(angle) * (36 - 12 * up) + (k * 7 % 3 - 1)), y = (int)(76 - 66 * up + Math.Sin(angle) * 5 + k * 5 % 3);
                    if (k > 6) { x += k * 5 % 7 - 3; y += (k - 6) / 3 + k * 3 % 4; } // the tail drifts apart and falls
                    int size = !near ? (k % 4 == 0 ? 1 : 0) : k == 0 ? 4 : k % 4 == 0 ? 2 + (turn / 2 + k) % 2 : k % 2 == 0 ? 1 : 0;
                    var tone = Ink(k % 4 == 3 ? "#FFB8E8" : k % 4 == 2 ? "#BFE8FF" : "#FFD75A");
                    if (size > 1) { d.DrawRectangle(Ink("#70FFD75A"), null, new Rect(x - 1, y - 1, 3, 3)); }
                    if (size > 0) { d.DrawRectangle(tone, null, new Rect(x - size, y, size * 2 + 1, 1)); d.DrawRectangle(tone, null, new Rect(x, y - size, 1, size * 2 + 1)); }
                    d.DrawRectangle(size > 0 ? Brushes.White : tone, null, new Rect(x, y, 1, 1));
                }
            var image = new RenderTargetBitmap(PixelsWide, PixelsHigh, 96, 96, PixelFormats.Pbgra32);
            image.Render(v);
            image.Freeze();
            return dust[turn] = image;
        }

        Matrix body;

        ImageSource Paint()
        {
            var coat = Coats[(int)Kind];
            Light = coat[0]; Main = coat[1]; Deep = coat[2]; Edge = coat[3]; Iris = coat[4];
            body = Matrix.Identity; // squash and stretch from the feet up
            body.ScaleAt(1 + p.Squash * 0.02, 1 - p.Squash * 0.02, 52, 92);
            body.Translate(0, -92); body.Skew(-p.Bend, 0); body.Translate(0, 92);
            body.RotateAt(p.Lean, 52, 92);
            body.Translate(0, -p.Lift);
            var v = new DrawingVisual();
            var art = new DrawingGroup();
            RenderOptions.SetEdgeMode(art, EdgeMode.Aliased);
            using (dc = art.Open())
            {
                dc.PushTransform(new TranslateTransform(0, Headroom));
                dc.PushTransform(new ScaleTransform(Grid, Grid));
                if (!Held) { Oval(52, 92.5, 27 - Math.Min(p.Lift, 14), 2.6, "#48000000"); Behind(); }
                dc.PushTransform(new MatrixTransform(body));
                Character();
                Back();
                Back();
                Face();
                dc.PushTransform(new ScaleTransform(Grid, Grid));
                if (!Held) InFront();
                Back();
                Back();
            }
            dc = null;
            using (var whole = v.RenderOpen())
            {
                if (Mood != Mood.Sleeping) whole.DrawImage(Glow(), new Rect(0, 0, PixelsWide, PixelsHigh));
                whole.DrawDrawing(art);
            }
            var image = new RenderTargetBitmap(PixelsWide, PixelsHigh, 96, 96, PixelFormats.Pbgra32);
            image.Render(v);
            image.Freeze();
            return image;
        }

        // ---- The cast. The agent decides the colour and the session decides the object, except that Docker is always
        // a wardrobe, because it keeps things in it, and usage is always the clock.
        void Character()
        {
            if (Kind == Kind.Docker) { Wardrobe(); return; }
            if (Kind == Kind.Usage) { Clock(); return; }
            switch (Form % Forms)
            {
                case 0: Candlestick(); break;
                case 1: Teapot(); break;
                case 2: Teacup(); break;
                case 3: Duster(); break;
                case 4: Footstool(); break;
                case 5: Stove(); break;
                default: Mirror(); break;
            }
        }

        string Metal { get { return Light + ">" + Deep; } }
        string Coat { get { return Light + ">" + Main; } }

        void Flame(double x, double y, double size)
        {
            if (Mood == Mood.Sleeping) { At(x, y, 0, size, size); Stroke("M0,0 C-4,-4 4,-7 0,-12", "#80D8D2C8", 1.6); Back(); return; } // blown out for a nap
            At(x, y, new[] { -5, 3, 6, -2 }[(p.Flicker + (int)x) % 4], size, size * new[] { 1, 1.1, 0.95, 1.06 }[p.Flicker]);
            Oval(0, -7, 15, 16, "#22FFE070"); Oval(0, -7, 10, 11, "#40FFE070");
            Fill("M0,-20 C3,-13 8,-10 7,-4 C6,2 -6,2 -7,-4 C-8,-10 -2,-12 0,-20 Z", "#FFE25A>#FF9A1E");
            Fill("M0,-12 C2,-8 4,-6 3.6,-3 C3,0.6 -3,0.6 -3.6,-3 C-4,-6 -1,-7 0,-12 Z", "#FFFFF0>#FFF08A");
            Back();
        }

        void Hand(double x, double y, string fill, string edge) { Oval(x, y, 3.6, 3.4, fill, edge, 1.2); }

        void Candlestick()
        {
            double l = p.ArmL, r = p.ArmR;
            CandleArm(-1, l); CandleArm(1, r);
            Fill("M29,92 C29,85 41,86 46,79 L58,79 C63,86 75,85 75,92 Z", Metal, Edge);
            Stroke("M35,88.5 C44,86.5 58,86.5 66,88", Light, 1.4);
            Fill("M47,80 C42,74 44,70 48,66 L56,66 C60,70 62,74 57,80 Z", Metal, Edge);
            Oval(49.5, 73, 1.4, 3.4, Shine);
            Flame(52, 23, 0.9);
            Fill("M38,60 L38,33 C38,26 43,28 45,25 C48,21 56,22 58,25 C61,28 66,26 66,33 L66,60 Z", China, ChinaEdge);
            Fill("M38.8,34 C41,30 43,36 42,44 C41.5,48 39.5,47 38.8,44 Z", "#FFFFFF"); // wax running down
            Fill("M65.2,33 C62,31 61.5,36 62.4,40 C63,43 65,42 65.2,40 Z", "#F1D9B4");
            Fill("M34,60 C36,68 68,68 70,60 Z", Metal, Edge); Oval(52, 60, 18, 3, Coat, Edge, 1.3);
            FaceAt(52, 43);
        }

        void CandleArm(int side, double lift)
        {
            At(52, 0, 0, side, 1);
            double y = 58 + lift;
            string arm = string.Format(System.Globalization.CultureInfo.InvariantCulture, "M3,73 C14,78 26,{0} 27,{1}", y + 14, y + 3);
            Tube(arm, Main, 3.4);
            Fill(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M20,{0} C21,{1} 33,{1} 34,{0} Z", y, y + 5), Metal, Edge, 1.2);
            Box(23.5, y - 11, 7, 11, 1.6, China, ChinaEdge, 1.1);
            Back();
            Flame(52 + side * 27, y - 11, 0.5);
        }

        bool Boiling { get { return Mood != Mood.Idle && Mood != Mood.Sleeping; } }

        void Teapot()
        {
            Tube("M77,56 C95,48 97,78 75,79", Main, 4.4);
            Fill("M29,76 C14,74 20,59 8,53 C9,49 14,47 18,48 C27,51 25,59 33,60 Z", China, ChinaEdge);
            Stroke("M8.5,52.5 C10,49.5 14,48 17.5,48.6", Main, 2.4);
            if (Boiling) { At(9, 44 - p.Beat % 4, 0, 1, 1); Stroke("M0,0 C-4,-4 4,-7 0,-12", "#B0FFFFFF", 2); Back(); }
            Fill("M36,87 C38,93 66,93 68,87 Z", Metal, Edge);
            Oval(52, 66, 28, 23, China, ChinaEdge);
            Fill("M26.2,75 C32,82 72,82 77.8,75 C72,93 32,93 26.2,75 Z", Main + ">" + Deep);
            Stroke("M26.2,75 C32,82 72,82 77.8,75", "#E5AE3E", 1.6);
            for (int i = 0; i < 6; i++) { double x = 35 + i * 6.8, y = 82 + (i == 0 || i == 5 ? -1.4 : 0.6); Box(x - 0.7, y - 0.7, 1.4, 1.4, 0, "#FFE28A"); if (i % 2 == 1) { Box(x - 2, y - 0.7, 4, 1.4, 0, "#FFE28A"); Box(x - 0.7, y - 2, 1.4, 4, 0, "#FFE28A"); } } // painted flowers
            double lid = p.ArmR < -8 || (Boiling && p.Flicker == 1) ? 2.5 : 0; // it rattles when things boil
            At(0, -lid);
            Oval(52, 33, 4.2, 4.2, Gold, GoldEdge, 1.2);
            Fill("M31,48 C33,33 71,33 73,48 C62,52 42,52 31,48 Z", Coat, Edge);
            Fill("M39,43 C42,38.5 47,37.6 51,37.6 C46,39.5 42,41 39,43 Z", Shine);
            Back();
            Oval(33, 60, 2.4, 5.5, "#A0FFFFFF");
            FaceAt(52, 65);
        }

        void Teacup()
        {
            int up = p.ArmR < -8 ? 3 : 0; // bounces on its saucer
            Oval(52, 88, 31, 5, Metal, Edge); Oval(52, 86.8, 22, 2.6, Light);
            At(0, -up);
            Tube("M73,53 C91,48 89,75 69,75", Main, 3.8);
            Fill("M27,44 C27,73 38,87 52,87 C66,87 77,73 77,44 Z", China, ChinaEdge);
            Fill("M34.4,74 C42,78.6 62,78.6 69.6,74 C65,83 59,87 52,87 C45,87 39,83 34.4,74 Z", Main + ">" + Deep);
            Stroke("M34.4,74 C42,78.6 62,78.6 69.6,74", "#E5AE3E", 1.5);
            Oval(52, 44, 25, 4.4, "#FFFDF6", ChinaEdge); Oval(52, 44.6, 21, 2.8, "#B9743A");
            Fill("M62,47.4 L66,52.6 L70.4,46 Z", "#8A5228", ChinaEdge, 1.1); // the chip
            FaceAt(51, 61 - up);
            Back();
        }

        // A wooden handle, a gold collar and one big plume, which has the face. The outer feathers do the waving.
        void Duster()
        {
            int sway = p.Mouth == Laugh || p.Mouth == Hmm ? new[] { -2, 0, 2, 0 }[p.Flicker] : 0;
            Fill("M49,38 L48.4,24 C46.6,20 47,14 49.6,11 L54.4,11 C57,14 57.4,20 55.6,24 L55,38 Z", "#D29A5C>#7A4519", "#3E200A");
            Oval(52, 8.6, 3.6, 3.6, Gold, GoldEdge, 1.2); Box(47.6, 23, 8.8, 3.4, 1.2, Gold, GoldEdge, 1.1);
            Feather(-1, 100 + p.ArmL * 3.4, 1); Feather(1, 100 + p.ArmR * 3.4, 1);
            foreach (int a in new[] { 74, 52, 30 }) { Feather(-1, a + sway, 1.06); Feather(1, a - sway, 1.06); }
            Feather(1, sway, 1.06);
            Fill("M52,42 C70,40 80,52 78,65 C76,78 64,82 52,82 C40,82 28,78 26,65 C24,52 34,40 52,42 Z", Coat);
            Fill("M34,52 C38,46 45,45 50,45 C43,48 38,52 36,58 C34,57 33,55 34,52 Z", Shine);
            Stroke("M28,72 C31,76 34,75 36,71 M68,71 C70,75 73,76 76,72", Deep, 1.3);
            Fill("M43,45 L46.4,35 L57.6,35 L61,45 C56,48 48,48 43,45 Z", Gold, GoldEdge, 1.2);
            FaceAt(52, 61);
        }

        void Feather(int side, double turn, double size)
        {
            At(52, 52, -side * turn, side * size, size);
            Fill("M-4,2 C-10,12 -11,26 -6,34 L-4,31.6 L0,37 L4,31.6 L6,34 C11,26 10,12 4,2 Z", Coat, Edge, 1.2);
            Stroke("M0,12 L0,32 M0,27 L-5,23 M0,27 L5,23", Deep, 1);
            Back();
        }


        void Footstool()
        {
            int step = Mood == Mood.Running ? (p.Beat < 4 ? 3 : -3) : 0;
            At(80, 54, Boiling ? (p.Flicker % 2 == 0 ? -14 : 10) : p.Beat % 100 == 1 ? -16 : p.Beat % 100 == 2 ? 14 : 0); Tube("M0,2 C8,0 12,-6 9,-13", Main, 3); Oval(9.5, -15, 3, 2.6, Gold, GoldEdge, 1.1); Fill("M7,-17 L5,-25 L14,-25 L12,-17 Z", Gold, GoldEdge, 1.1); Back(); // a tassel for a tail
            foreach (int x in new[] { 32, 72 })
            {
                double y = 92 - (x == 32 ? Math.Max(0, step) : Math.Max(0, -step));
                Box(x - 3.4, 72, 6.8, y - 76, 2.4, "#B97B45>#7A4519", "#3E200A", 1.3); Oval(x + 1, y - 3, 5.4, 3.4, Gold, GoldEdge, 1.2);
            }
            Fill("M22,72 L82,72 C82,76 80,79 78,79 C75,79 75,76 72,76 C69,76 69,80 65,80 C61,80 62,76 58.5,76 C55,76 55,80 52,80 C49,80 49,76 45.5,76 C42,76 43,80 39,80 C35,80 35,76 32,76 C29,76 29,79 26,79 C24,79 22,76 22,72 Z", Gold, GoldEdge, 1.2);
            Fill("M21,54 C20,39 84,39 83,54 L83,68 C83,75 21,75 21,68 Z", Light + ">" + Main, Edge);
            Fill("M28,49 C33,44 44,43 52,43 C42,45 34,47 28,49 Z", Shine);
            Fill("M25,46 C14,46 11,58 15,68 C18,72 24,69 25,62 Z", Main + ">" + Deep, Edge); Fill("M79,46 C90,46 93,58 89,68 C86,72 80,69 79,62 Z", Main + ">" + Deep, Edge); // floppy ears
            FaceAt(52, 56);
            Fill("M48.6,61 C48.6,58.4 55.4,58.4 55.4,61 C55.4,63.4 52.6,64.6 52,64.6 C51.4,64.6 48.6,63.4 48.6,61 Z", Dark); Oval(50.8, 60.4, 1, 0.6, "#C0FFFFFF");
        }

        void Stove()
        {
            Tube("M66,38 L66,18 C66,13 70,13 74,13", Main, 7);
            if (Boiling) { At(79, 11 - p.Beat % 4); Stroke("M0,0 C4,-3 1,-7 5,-9", "#90E4DED4", 2.4); Back(); }
            Fill("M29,84 C27,88 28,92 33,92 L38,92 L38,84 Z", Deep, Edge); Fill("M75,84 C77,88 76,92 71,92 L66,92 L66,84 Z", Deep, Edge);
            Tube(Swing(-1, p.ArmL), Deep, 4); Tube(Swing(1, p.ArmR), Deep, 4);
            Hand(52 - 35, 62 + p.ArmL, Coat, Edge); Hand(52 + 35, 62 + p.ArmR, Coat, Edge);
            Fill("M25,42 C22,58 22,76 27,87 L77,87 C82,76 82,58 79,42 Z", Main + ">" + Deep, Edge);
            Box(20, 35, 64, 8, 4, Metal, Edge); Stroke("M25,37.6 L70,37.6", Shine, 1.4);
            Fill("M34,73 C42,71 62,71 70,73 L69,84 C62,85.5 42,85.5 35,84 Z", Mood == Mood.Sleeping ? "#5A3A30" : p.Flicker % 2 == 0 ? "#FFE27A>#F0701E" : "#FFD25A>#E85A1A", Edge); // the fire inside
            Stroke("M43,72 L43.6,84 M52,71.6 L52,85 M61,72 L60.4,84", Edge, 1.7);
            FaceAt(52, 55);
        }

        static string Swing(int side, int lift)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "M{0},58 C{1},62 {2},{3} {4},{5}", 52 + side * 26, 52 + side * 30, 52 + side * 34, 68 + lift * 0.5, 52 + side * 35, 62 + lift);
        }

        void Mirror()
        {
            Tube(Swing(-1, p.ArmL - 8), Main, 2.6); Tube(Swing(1, p.ArmR - 8), Main, 2.6);
            Hand(52 - 35, 54 + p.ArmL, Gold, GoldEdge); Hand(52 + 35, 54 + p.ArmR, Gold, GoldEdge);
            Fill("M36,92 C37,86 47,88 48,82 L56,82 C57,88 67,86 68,92 Z", Metal, Edge);
            Fill("M48,68 C45,74 46,79 48,84 L56,84 C58,79 59,74 56,68 Z", Metal, Edge);
            Fill("M43,13 C38,7 45,3 48,8 C49,2 55,2 56,8 C59,3 66,7 61,13 Z", Gold, GoldEdge, 1.2);
            Oval(52, 41, 28, 31, Metal, Edge); Oval(52, 41, 25.4, 28.4, null, Light, 1.4);
            Oval(52, 41, 22, 25, "#F2FBFF>#A9D3EA", Edge, 1.4);
            Fill("M35,34 C37,25 43,20 49,18.6 C44,24 39,33 37.4,44 C35.6,41 34.6,38 35,34 Z", "#A8FFFFFF");
            FaceAt(52, 42);
        }

        void Wardrobe()
        {
            Fill("M31,86 L30,92 L39,92 L40,86 Z", Deep, Edge); Fill("M73,86 L74,92 L65,92 L64,86 Z", Deep, Edge);
            foreach (int side in new[] { -1, 1 }) // the doors are its arms
            {
                At(52 + side * 27, 48, side * (6 + (side < 0 ? p.ArmL : p.ArmR) * -4), side, 1);
                Fill("M0,0 C5,-2 9,0 10,3 L10,27 C7,31 3,30 0,28 Z", Coat, Edge); Oval(6.8, 15, 1.4, 1.4, Gold, GoldEdge, 0.9);
                Back();
            }
            Fill("M26,20 L78,20 C80,42 80,66 78,87 L26,87 C24,66 24,42 26,20 Z", Main + ">" + Deep, Edge);
            Fill("M21,21 C24,17 30,17 33,12 C40,3 64,3 71,12 C74,17 80,17 83,21 C80,25 24,25 21,21 Z", Metal, Edge);
            Oval(52, 13, 5.5, 4, Gold, GoldEdge, 1.2);
            Box(31, 58, 19, 25, 4, Coat, Edge, 1.2); Box(54, 58, 19, 25, 4, Coat, Edge, 1.2);
            Oval(47, 70, 1.7, 1.7, Gold, GoldEdge, 0.9); Oval(57, 70, 1.7, 1.7, Gold, GoldEdge, 0.9);
            FaceAt(52, 39);
        }

        // The ring round the dial fills with the fullest limit, clockwise from the top. The two bars below it are
        // the weekly limits: Claude, then Codex.
        void Clock()
        {
            Tube(Swing(-1, p.ArmL), Main, 3.4); Tube(Swing(1, p.ArmR), Main, 3.4);
            Hand(52 - 35, 62 + p.ArmL, Gold, GoldEdge); Hand(52 + 35, 62 + p.ArmR, Gold, GoldEdge);
            Oval(52, 8, 3.4, 4, Gold, GoldEdge, 1.2);
            Fill("M27,86 C31,72 26,60 26,42 C26,24 38,12 52,12 C66,12 78,24 78,42 C78,60 73,72 77,86 Z", Metal, Edge);
            Fill("M31,30 C35,20 43,16 50,15.4 C43,20 36,28 33,38 C31.6,36 30.6,33 31,30 Z", "#70FFFFFF");
            foreach (int side in new[] { -1, 1 }) { Oval(52 + side * 25.5, 20, 4.4, 4.4, Gold, GoldEdge, 1.2); Oval(52 + side * 25.5, 20, 1.4, 1.4, GoldEdge); Oval(52 + side * 27, 80, 3.4, 3.4, Gold, GoldEdge, 1.2); }
            Fill("M44,14 C46,8 58,8 60,14 C56,17 48,17 44,14 Z", Gold, GoldEdge, 1.2);
            Fill("M22,92 C22,86 26,84 30,84 L74,84 C78,84 82,86 82,92 Z", Gold, GoldEdge);
            Oval(52, 41, 23.5, 23.5, Gold, GoldEdge, 1.3); Oval(52, 41, 17.6, 17.6, China, ChinaEdge, 1);
            double full = Levels.Length > 0 ? Math.Min(100, Levels[0]) : 0;
            dc.DrawEllipse(null, Line("#8A5A24", 4.2), new Point(52, 41), 20.6, 20.6);
            if (full >= 1)
            {
                double turn = Math.Min(full, 99.9) / 100 * 2 * Math.PI;
                var arc = new StreamGeometry();
                using (var g = arc.Open()) { g.BeginFigure(new Point(52, 20.4), false, false); g.ArcTo(new Point(52 + 20.6 * Math.Sin(turn), 41 - 20.6 * Math.Cos(turn)), new Size(20.6, 20.6), 0, full > 50, SweepDirection.Clockwise, true, false); }
                dc.DrawGeometry(null, Line(full >= 90 ? "#F0442E" : full >= 75 ? "#FFC02E" : "#58C878", 3.4), arc);
            }
            FaceAt(52, 39);
            Box(35, 68, 34, 14, 4, "#3A2114", Edge, 1.3);
            for (int n = 0; n < 2; n++)
            {
                double level = Levels.Length > n + 1 ? Levels[n + 1] : -1;
                if (level < 0) continue;
                Box(38 + 2 / 3.0, 70 + 2 / 3.0 + n * 5 + n / 3.0, 28, 4, 0, "#6E5646");
                if (level >= 1) Box(38 + 2 / 3.0, 70 + 2 / 3.0 + n * 5 + n / 3.0, Math.Max(1, Math.Round(21 * Math.Min(1, level / 100))) / Grid, 4, 0, Coats[n][1]);
            }
        }

        // ---- Faces: from here to the props, every unit is one pixel.

        Point face;
        void FaceAt(double x, double y) { face = body.Transform(new Point(x, y)); }
        void Dot(int x, int y, string c, int w = 1, int h = 1) { dc.DrawRectangle(Ink(c), null, new Rect(x, y, w, h)); }

        // One eye, as drawn for the right-hand side: the lashes point to the right. K lash line, k fine lash, w white, v shaded
        // white, u lower lid. The iris goes on top of w and v only.
        static readonly string[] OpenEye =
        {
            "...eeeek..k.",
            "..eKKKKk..k.",
            ".eKKvvKKKk..",
            ".KvvvvvvvKKk",
            ".kvvvvvvvK..",
            ".wwwwwwwwKk.",
            ".wwwwwwwwK..",
            ".wwwwwwwwk..",
            ".wwwwwwwww..",
            ".wwwwwwwww..",
            "..wwwwwww...",
            "...uuuuu...."
        };
        static readonly string[] JoyEye = // cheeks pushed up by a smile
        {
            "...eeeek..k.",
            "..eKKKKk..k.",
            ".eKKvvKKKk..",
            ".KvvvvvvvKKk",
            ".kvvvvvvvK..",
            ".wwwwwwwwKk.",
            ".wwwwwwwwK..",
            ".wwwwwwwwk..",
            ".wwwwwwwww..",
            ".uuuwwwuuu..",
            "u...uuu...u.",
            "............"
        };
        static readonly string[] ShutEye =
        {
            "............",
            "............",
            "...eeeee....",
            "..eeeeeee...",
            ".eeeeeeeee..",
            ".eeeeeeeee..",
            ".KeeeeeeeK..",
            ".KKeeeeeKKkk",
            "..KKKKKKKk..",
            "...kKKKk.kk.",
            "...k.k..k...",
            "............"
        };
        static readonly string[] HappyEye =
        {
            "............",
            "............",
            "...KKKK...k.",
            "..KKKKKK.k..",
            ".KKk..kKKkkk",
            ".KK.....KK..",
            ".K.......Kk.",
            ".k.......k..",
            "............",
            "............",
            "............",
            "............"
        };

        void Face()
        {
            int cx = (int)Math.Round(face.X * Grid), cy = (int)Math.Round(face.Y * Grid);
            var tint = Mix(Tone(Light), Tone(Kind == Kind.Usage || Kind == Kind.Claude ? "#C98AD8" : Main), 0.6);
            if (p.Eyes == Shut) tint.A = 110;
            var lid = tint.ToString();
            foreach (int side in new[] { 1, -1 })
            {
                bool winks = p.Eyes == Wink && side > 0;
                var eye = p.Eyes == Shut ? ShutEye : p.Eyes == Happy || winks ? HappyEye : p.Eyes == Joy || p.Eyes == Wink ? JoyEye : OpenEye;
                for (int y = 0; y < eye.Length; y++)
                    for (int x = 0; x < eye[y].Length; x++)
                    {
                        string c = eye[y][x] == 'K' ? Dark : eye[y][x] == 'k' ? "#5A3426" : eye[y][x] == 'w' ? "#FFFFFF" : eye[y][x] == 'v' ? "#C9D3EE" : eye[y][x] == 'u' ? "#8A9A5A48" : eye[y][x] == 'e' ? lid : null;
                        if (c != null) Dot(cx + (side > 0 ? x : -1 - x), cy - 7 + y, c);
                    }
                if (p.Eyes != Shut && p.Eyes != Happy && !winks) Enchant(eye, cx, cy - 7, side);
                Brow(cx, cy, side);
                Dot(side > 0 ? cx + 8 : cx - 11, cy + 6, "#66F0606C", 3); Dot(side > 0 ? cx + 9 : cx - 12, cy + 5, "#44F0606C", 3);
            }
            if (Kind == Kind.Usage) Moustache(cx, cy); else Mouth(cx, cy);
        }

        // The iris: dark at the top, glowing towards the bottom, with a big sparkle and a small one.
        void Enchant(string[] eye, int cx, int top, int side)
        {
            var dark = Mix(Tone(Iris), Tone("#1A0A20"), 0.6).ToString();
            var glow = Mix(Tone(Iris), Tone("#FFFFC8"), 0.6).ToString();
            string[] iris = { "..dd..", ".dddd.", "ddPPdd", "dPPPPd", "iPPPPi", "iiPPii", ".gggg.", "..gg.." };
            int left = (side > 0 ? cx + 2 : cx - 8) + (int)Math.Round(p.LookX * 0.67) - (p.LookX == 0 ? side : 0), down = 3 + (int)Math.Round(p.LookY / 3.0);
            for (int y = 0; y < iris.Length; y++)
                for (int x = 0; x < 6; x++)
                {
                    int gx = left + x, ex = side > 0 ? gx - cx : cx - 1 - gx, ey = down + y;
                    if (iris[y][x] == '.' || ex < 0 || ex > 11 || ey > 11 || (eye[ey][ex] != 'w' && eye[ey][ex] != 'v')) continue;
                    Dot(gx, top + ey, iris[y][x] == 'd' ? dark : iris[y][x] == 'P' ? "#140818" : iris[y][x] == 'g' ? glow : Iris);
                }
            Dot(left + 1, top + down + 1, "#FFFFFF", 2, 2);
            Dot(left + 4, top + down + 5, "#FFFFFF");
        }

        void Brow(int cx, int cy, int side)
        {
            int lift = p.Eyes == Wide || p.Eyes == Happy || p.Eyes == Joy ? -2 : p.Eyes == Wink ? (side > 0 ? 0 : -2) : p.Mouth == Hmm && side > 0 ? -2 : Mood == Mood.Sleeping ? 2 : 0;
            string[] arc = { "..KKKK..", ".K....K." };
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 8; x++) if (arc[y][x] == 'K') Dot(side > 0 ? cx + 2 + x : cx - 3 - x, cy - 10 + y + lift, "#8A5A3C");
        }

        static readonly Dictionary<char, string> lips = new Dictionary<char, string> { { 'K', Dark }, { 'r', "#7A1C2C" }, { 't', "#F08088" }, { 'w', "#FFFFFF" }, { 'l', "#B0D06060" }, { 'm', "#6B3A1C" }, { 'h', "#A8683A" }, { 'n', "#F2A78E" }, { 'o', "#C06A50" } };

        void Pattern(int cx, int y, params string[] rows)
        {
            foreach (var row in rows)
            {
                for (int x = 0; x < row.Length; x++) if (row[x] != '.') Dot(cx - row.Length / 2 + x, y, lips[row[x]]);
                y++;
            }
        }

        void Mouth(int cx, int cy)
        {
            int y = cy + 6;
            switch (p.Mouth)
            {
                case Laugh: Pattern(cx, y - 1, "K..........K", ".KKKKKKKKKK.", ".KwwwwwwwwK.", ".KrrrrrrrrK.", "..KrttttrK..", "...KttttK...", "....KKKK...."); break;
                case Grin: Pattern(cx, y - 1, "l........l", "K........K", "KKKKKKKKKK", ".KwwwwwwK.", "..KrttrK..", "...KKKK..."); break;
                case Oh: Pattern(cx, y, ".KK.", "KrrK", "KttK", ".KK."); break;
                case Hmm: Pattern(cx, y, "......K", ".....K.", "KKKKK..", "..ll..."); break;
                case Sleepy: Pattern(cx, y, "K..K", ".KK."); break;
                default: Pattern(cx, y - 1, "l........l", "K........K", ".KK....KK.", "...KKKK...", "....ll...."); break;
            }
        }

        void Moustache(int cx, int cy)
        {
            if (p.Mouth == Laugh || p.Mouth == Oh) Pattern(cx, cy + 8, "KrrK", "KttK", ".KK.");
            Pattern(cx, cy + 3, "nn", "no");
            Pattern(cx, cy + 5, "K...hhhh...K", "Kmhhmmmmhhm K".Replace(" ", ""), ".KKKK..KKKK.");
        }

        // ---- Props

        void Behind()
        {
            if (Mood == Mood.Running)
            {
                int t = p.Beat % 100;
                Oval(20 - t * 1.6, 88 - t * 0.7, 3 + t * 0.5, 2.6 + t * 0.35, "#70FFFFFF"); Oval(28 - (t + 4) % 8 * 1.6, 90 - (t + 4) % 8 * 0.5, 2 + (t + 4) % 8 * 0.4, 1.8 + (t + 4) % 8 * 0.3, "#58FFFFFF");
            }
            if (Kind == Kind.Gemini) Sparkle(12, 24, p.Flicker % 2 == 0 ? 7 : 5, "#F4ECFF>#B79CFF");
            if (Kind == Kind.Antigravity && Mood != Mood.Sleeping)
            {
                int t = p.Beat / 100; // the magic that holds it up
                Oval(52, 90, 24, 3, "#4090FFE4"); Sparkle(34 + t * 3, 90 - t, 3, "#FFF6C8>#FFD25A"); Sparkle(70 - t * 3, 88 + t, 2.4, "#E8FFF8>#6FE3CC");
            }
        }

        void Sparkle(double x, double y, double size, string fill)
        {
            At(x, y, 0, size / 10, size / 10);
            Fill("M0,-10 C1.4,-2.6 2.6,-1.4 10,0 C2.6,1.4 1.4,2.6 0,10 C-1.4,2.6 -2.6,1.4 -10,0 C-2.6,-1.4 -1.4,-2.6 0,-10 Z", fill);
            Back();
        }

        void InFront()
        {
            int t = p.Beat % 100;
            switch (Mood)
            {
                case Mood.Typing: // writing with a quill
                    Fill("M56,92 L62,76 C74,73 88,74 99,77 L95,93 C82,90 68,90 56,92 Z", "#FFF8E2>#EBD2A0", "#7A5426", 1.3);
                    Stroke("M66,80 C72,78.6 78,79 84,79.6 M64.6,83.6 C70,82.4 75,82.4 80,83", "#8A6A48", 1.1);
                    if (t > 2) Stroke("M63.4,87 C67,86 70,86 72,86.4", "#8A6A48", 1.1);
                    At(74 + t * 1.6, 87 + p.ArmR * 0.4, 24 + p.ArmR * 2);
                    Fill("M0,0 C-1,-10 1,-24 10,-32 C13,-22 9,-10 1.4,-6 Z", "#FFFFFF>" + Light, Edge, 1.2); Stroke("M0,0 C1,-10 4,-20 9,-29", Deep, 1);
                    Back();
                    break;
                case Mood.Reading:
                    Fill("M22,73 C32,69 44,70 52,75 C60,70 72,69 82,73 L82,91 C72,88 60,89 52,93 C44,89 32,88 22,91 Z", "#C23B3B>#8A1F28", "#4A0F14", 1.4);
                    Fill("M25,72 C34,68 45,69.6 52,74 L52,90 C45,86 34,85 25,88 Z", "#FFFBEC>#F1DEB6", "#7A5426", 1); Fill("M79,72 C70,68 59,69.6 52,74 L52,90 C59,86 70,85 79,88 Z", "#FFFBEC>#F1DEB6", "#7A5426", 1);
                    Stroke("M30,75.6 C36,73.8 42,74.6 47,77 M30,80 C36,78.2 42,79 47,81.4 M74,75.6 C68,73.8 62,74.6 57,77 M74,80 C68,78.2 62,79 57,81.4", "#B08C5C", 1.1);
                    if (t > 0) { double w = 27 - t * 9; At(52, 0, 0, w / 27, 1); Fill("M27,71 C18,66 7,68 0,74 L0,90 C7,85 18,84 27,87 Z", "#FFFFFF>#F6E6C4", "#7A5426", 1); Back(); }
                    break;
                case Mood.Web: Globe(t); break;
                case Mood.Team: Helper(14, t < 6 ? 0 : 3, 0); Helper(90, t < 6 ? 3 : 0, 1); break;
                case Mood.Tool:
                    At(80, 84, t < 4 ? -8 : 58); Box(-1.8, -26, 3.6, 26, 1.8, "#C58A50>#8A5528", "#3E200A", 1.2); Box(-8, -34, 16, 10, 2.6, "#E6EAF0>#8C94A4", "#2E3442", 1.3); Back();
                    if (t == 4 || t == 5) { Sparkle(98, 70, 6, "#FFFBD0>#FFC23A"); Sparkle(90, 62, 4, "#FFFBD0>#FFC23A"); }
                    break;
                case Mood.Talking:
                    Cloud("M74,6 C74,1 100,1 100,8 C100,16 90,17 84,16 L77,21 L78,15 C75,13 74,10 74,6 Z");
                    for (int i = 0; i < 3; i++) Box(80 + i * 20 / 3.0, t % 3 == i ? 20 / 3.0 : 8, 8 / 3.0, 8 / 3.0, 0, Main);
                    break;
                case Mood.Waiting:
                    At(92, 14, t == 0 ? -6 : 6, 1.04, 1.04);
                    Fill("M0,-13 C8,-13 11,-8 11,-3 C11,4 6,7 1,7 L-5,13 L-4,6 C-9,4 -11,1 -11,-3 C-11,-8 -8,-13 0,-13 Z", "#FFF0A8>#FFBE2E", GoldEdge, 1.4);
                    Fill("M-1.9,-9.4 L1.9,-9.4 L1,-1.6 L-1,-1.6 Z", "#6A2A10", "#6A2A10", 0.8); Oval(0, 2, 1.7, 1.7, "#6A2A10");
                    Back();
                    break;
                case Mood.Done:
                    string[] c = { "#FFFBD0>#FFC23A", "#FFE0EA>#F47CA4", "#E0F4FF>#62B4F0", "#E6FFE0>#6CCB6A", "#F0E6FF>#A47CF0" };
                    for (int i = 0; i < 9; i++) { int fall = (t + i * 7) % 24; Sparkle((i * 23 + 8) % 100 + 2, 4 + fall * 3.6, 2.4 + (i + t / 3) % 3 * 1.3, c[i % 5]); }
                    break;
                case Mood.Sleeping:
                    if (t > 0) Zed(76, 34 - t, 0.62); if (t > 2) Zed(84, 24 - t, 0.86); if (t > 4) Zed(93, 13 - t * 0.6, 1.1);
                    break;
                case Mood.Thinking:
                    Cloud("M72,10 C70,4 77,1 81,4 C84,-1 93,0 94,4 C100,3 103,10 99,14 C98,19 90,20 87,17 C83,21 75,19 75,15 C72,15 71,12 72,10 Z");
                    Oval(73, 24, 2.4, 2, "#FFFFFF", "#8A90A6", 1); Oval(69, 29, 1.4, 1.2, "#FFFFFF", "#8A90A6", 0.9);
                    for (int i = 0; i < 3; i++) Box(76 + i * 20 / 3.0, 8, 4, 4, 0, i < t ? Main : "#C4CAD9");
                    break;
            }
        }

        void Cloud(string path) { Fill(path, "#FFFFFF>#EEF1F8", "#8A90A6", 1.2); }

        void Zed(double x, double y, double size)
        {
            At(x, y, -8, size, size);
            Stroke("M-5,-5 L5,-5 L-5,5 L5,5", "#3A5A9A", 4.4); Stroke("M-5,-5 L5,-5 L-5,5 L5,5", "#CFE0FF", 2.4);
            Back();
        }

        void Globe(int t)
        {
            Fill("M80,90 C82,86 96,86 98,90 L98,92 L80,92 Z", Gold, GoldEdge, 1.2); Stroke("M78,62 C74,76 82,86 90,86", "#C98A2A", 2);
            var ball = new EllipseGeometry(new Point(89, 71), 11.5, 11.5);
            dc.DrawGeometry(Ink("#BFE8FF>#2F7FCB"), Line("#123A66", 1.4), ball);
            dc.PushClip(ball);
            foreach (int turn in new[] { 0, 30 })
            {
                At(66 + (t * 5 + turn) % 60 - 6, 0);
                Fill("M8,62 C14,59 18,63 15,67 C13,71 17,73 13,78 C9,76 10,71 7,69 C4,67 5,64 8,62 Z M20,74 C24,72 26,76 23,79 C20,79 18,76 20,74 Z", "#A6E08A>#4C9A4A");
                Back();
            }
            Back();
            Oval(85, 65.6, 3, 2, "#A0FFFFFF");
        }

        void Helper(double x, int hop, int which) // helpers are little teacups
        {
            string tint = which == 0 ? "#F4A6BE>#D45C84" : "#A6D8F4>#4C94CC", edge = which == 0 ? "#6A1F3A" : "#173F60";
            Oval(x, 91.4, 10, 2, "#FFFDF6>#D8C8AE", ChinaEdge, 1);
            At(x, -hop, 0, which == 0 ? -1 : 1, 1);
            Stroke("M7,80 C13,78 13,87 6,87", edge, 3.6); Stroke("M7,80 C13,78 13,87 6,87", which == 0 ? "#D45C84" : "#4C94CC", 1.8);
            Fill("M-8.4,76 C-8.4,87 -5,90.6 0,90.6 C5,90.6 8.4,87 8.4,76 Z", tint, edge, 1.2); Oval(0, 76, 8.4, 1.9, "#FFFDF6", edge, 1);
            Back();
            int px = (int)Math.Round(x * Grid), py = (int)Math.Round((79 - hop) * Grid);
            dc.PushTransform(new ScaleTransform(1 / Grid, 1 / Grid));
            foreach (int s in new[] { -3, 2 }) { Dot(px + s, py, Dark, 2, 3); Dot(px + s, py, "#FFFFFF"); }
            Dot(px - 1, py + 4, Dark, 2);
            Back();
        }
    }
}
