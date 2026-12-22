// The always-on-top critters: one small window per session, so each can be moved on its own.
//   Critters.exe [--dir <fake user folder>] [--snapshot <out.png>] [--list <out.txt>] [--hide-names]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Critters")]
[assembly: AssemblyDescription("Your AI agent sessions as little desktop critters")]
[assembly: AssemblyCopyright("MIT licence")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")] // turns on long file paths

namespace Critters
{
    class CritterView : StackPanel
    {
        public readonly Sprite Sprite = new Sprite { HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock name = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        readonly TextBlock doing = new TextBlock { TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock says = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(43, 27, 23)), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center };
        readonly StackPanel bubble = new StackPanel { Visibility = Visibility.Collapsed };
        static readonly string[] Cheers = { "Hey! All done!", "Ta-da! Finished!", "Psst… I'm done!", "Done! Come and see!", "Yay, I did it!" };
        public string Nickname = "";
        public int Theme = -2; // none picked yet
        public Session Session;
        DateTime calledAt;

        // How much of the window is speech bubble, so the critter itself can stay put when it speaks.
        public double Above { get { return bubble.Visibility == Visibility.Visible ? bubble.ActualHeight : 0; } }
        public bool Calling { get { return bubble.Visibility == Visibility.Visible; } }

        public CritterView(int form, int phase)
        {
            Sprite.Form = form;
            Sprite.Phase = phase;
            Cursor = Cursors.Hand;
            var text = new StackPanel();
            text.Children.Add(name);
            text.Children.Add(doing);
            bubble.Children.Add(new Border
            {
                Child = says, Background = Brushes.White, BorderBrush = Brushes.Gold, BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 4, 7, 5), HorizontalAlignment = HorizontalAlignment.Center
            });
            bubble.Children.Add(new System.Windows.Shapes.Polygon
            {
                Points = new PointCollection { new Point(0, 0), new Point(12, 0), new Point(6, 7) }, Fill = Brushes.Gold, HorizontalAlignment = HorizontalAlignment.Center
            });
            Children.Add(bubble);
            Children.Add(Sprite);
            Children.Add(Pill(text));
        }

        // "Hey!" It keeps calling until it is clicked or goes back to work; a finished one gives up after two minutes.
        public void Call(bool hideWords)
        {
            calledAt = DateTime.UtcNow;
            says.Text = Session.Mood == Mood.Waiting ? "Hey! " + (hideWords && Session.AskIsPrivate ? "I have a question!" : Session.Ask ?? "I need you!")
                : Cheers[(Sprite.Phase + calledAt.Minute) % Cheers.Length];
            bubble.Visibility = Visibility.Visible;
        }

        public void Hush() { bubble.Visibility = Visibility.Collapsed; }

        public static Border Pill(UIElement content)
        {
            return new Border
            {
                Child = content, CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(3, 2, 3, 2),
                HorizontalAlignment = HorizontalAlignment.Center, Background = new SolidColorBrush(Color.FromArgb(225, 43, 34, 31))
            };
        }

        // Returns true when this is news worth calling you over for.
        public bool Update(Session s, double px, bool hideName)
        {
            var before = Session == null ? (Mood?)null : Session.Mood;
            var wasBusy = before != null && before != Mood.Done && before != Mood.Idle && before != Mood.Sleeping;
            var news = (s.Mood == Mood.Waiting && before != Mood.Waiting) || (s.Mood == Mood.Done && wasBusy);
            var question = before == Mood.Waiting && s.Mood == Mood.Waiting && s.Ask != Session.Ask;
            Session = s;
            Sprite.Kind = s.Kind;
            if (s.Levels != null) Sprite.Levels = s.Levels;
            hideName = hideName && s.Kind != Kind.Usage; // nothing private about the time
            var resting = s.Mood == Mood.Done || s.Mood == Mood.Idle;
            if (Calling && s.Mood != Mood.Waiting && (!resting || (DateTime.UtcNow - calledAt).TotalMinutes > 2)) Hush();
            if (news || (question && Calling)) Call(hideName);
            var mood = Calling && resting ? Mood.Done : s.Mood; // keep celebrating while it calls
            Sprite.Mood = mood;
            if (Sprite.Px != px) { Sprite.Px = px; Sprite.InvalidateMeasure(); }
            Width = Sprite.W * px + 6;
            name.FontSize = 7 + px * 0.5;
            name.LineHeight = Math.Ceiling(name.FontSize * 1.3);
            name.MaxHeight = name.LineHeight; // one line; hovering shows a long name in full
            doing.FontSize = 6.5 + px * 0.5;
            says.FontSize = 7.5 + px * 0.5;
            says.LineHeight = Math.Ceiling(says.FontSize * 1.3);
            says.MaxHeight = says.LineHeight * 5;
            name.Text = hideName ? Nickname : s.Name;
            doing.Text = s.Status ?? Words(mood);
            doing.Foreground = mood == Mood.Waiting ? Brushes.Gold : mood == Mood.Done ? Brushes.LightGreen
                : mood == Mood.Idle || mood == Mood.Sleeping ? Brushes.Silver : Brushes.LightSalmon;
            ToolTip = s.Tip ?? (hideName ? Nickname : s.Name + (string.IsNullOrEmpty(s.Detail) || s.Detail == s.Name ? "" : "\n" + s.Detail)) + "\n" + s.Kind + ": " + Words(s.Mood)
                + (s.Since == null ? "" : Ago(DateTime.UtcNow - s.Since.Value)) + (s.Link == null ? "" : "\nClick to open");
            return news;
        }

        static string Ago(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return ", for under a minute";
            if (t.TotalHours < 1) return ", for " + (int)t.TotalMinutes + " min";
            return ", for " + (int)t.TotalHours + " h " + t.Minutes + " min";
        }

        static string Words(Mood m)
        {
            switch (m)
            {
                case Mood.Thinking: return "thinking…";
                case Mood.Typing: return "typing away";
                case Mood.Running: return "running stuff";
                case Mood.Reading: return "reading";
                case Mood.Web: return "on the web";
                case Mood.Team: return "helpers at work";
                case Mood.Tool: return "tinkering";
                case Mood.Talking: return "talking";
                case Mood.Waiting: return "needs you!";
                case Mood.Done: return "all done!";
                case Mood.Sleeping: return "napping";
                default: return "chilling";
            }
        }
    }

    // Every critter, and what is remembered about how to show them.
    class Gang
    {
        readonly Dictionary<string, CritterView> views = new Dictionary<string, CritterView>();
        public double Px = 4;
        public bool HideNappers, HideNames, Quiet;
        public readonly HashSet<Kind> Off = new HashSet<Kind>();

        public List<CritterView> Update(List<Session> sessions)
        {
            foreach (var id in views.Keys.Where(k => sessions.All(s => s.Id != k)).ToList()) views.Remove(id);
            var shown = new List<CritterView>();
            foreach (var s in sessions)
            {
                CritterView v;
                int hash = s.Id.Aggregate(17, (h, c) => (h * 31 + c) & 0xFFFFFF);
                if (!views.TryGetValue(s.Id, out v))
                {
                    int form = Free(hash, Sprite.Forms, n => views.Values.Any(o => o.Sprite.Form == n && o.Session.Kind != Kind.Docker && o.Session.Kind != Kind.Usage));
                    views[s.Id] = v = new CritterView(form, hash % 97);
                }
                var theme = Nicknames.ThemeOf(s.Name);
                if (theme != v.Theme) // new here, or given a proper title since
                {
                    v.Theme = theme;
                    v.Nickname = Nicknames.Pick(s.Name, theme, s.Kind, hash, views.Values.Where(o => o != v).Select(o => o.Nickname).ToList());
                }
                var news = v.Update(s, Px, HideNames);
                if (news && !Quiet && !Off.Contains(s.Kind)) Chime.Play(s.Mood == Mood.Waiting);
                if (!Off.Contains(s.Kind) && !(HideNappers && s.Mood == Mood.Sleeping)) shown.Add(v);
            }
            return shown;
        }

        // The same session gets the same pick, or the next one nobody has.
        static int Free(int hash, int count, Func<int, bool> taken)
        {
            for (int i = 0; i < count; i++) if (!taken((hash + i) % count)) return (hash + i) % count;
            return hash % count;
        }
    }

    class App
    {
        class Perch
        {
            public Window Window;
            public CritterView View;
            public double Height { get { return Window.ActualHeight - View.Above; } } // without the speech bubble
        }

        struct CursorPosition { public int X, Y; }
        [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPosition at);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr window, int index, int value);

        readonly string settingsFile;
        readonly bool isTest;
        readonly Gang gang = new Gang();
        readonly Watcher watcher;
        readonly Dictionary<string, Perch> perches = new Dictionary<string, Perch>();
        readonly Dictionary<string, Point> pinned = new Dictionary<string, Point>(); // critters moved on their own
        List<Session> latest = new List<Session>();
        List<string> order = new List<string>();
        Window empty;
        ContextMenu menu;
        double right = double.NaN, bottom = double.NaN; // where the line-up starts
        int frame, scanning;

        Perch held;
        Point grabbed, heldFrom;
        bool moving, everyone;

        App(string fakeHome)
        {
            watcher = new Watcher(fakeHome);
            isTest = fakeHome != null;
            gang.Quiet = isTest;
            settingsFile = Path.Combine(fakeHome ?? AppDomain.CurrentDomain.BaseDirectory, "critters-settings.txt");
        }

        [STAThread]
        static void Main(string[] args)
        {
            string home = null, shot = null, list = null;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--dir") home = args[i + 1];
                if (args[i] == "--snapshot") shot = args[i + 1];
                if (args[i] == "--list") list = args[i + 1];
            }
            if (list != null) { new App(home).List(list); return; }
            if (shot != null) { new App(home).Snapshot(shot, args.Contains("--hide-names")); return; }
            if (home != null) { new App(home).Run(); return; }
            bool first;
            using (new Mutex(true, "Critters.OneInstance", out first))
                if (first) new App(null).Run();
        }

        void Run()
        {
            LoadSettings();
            // Windows this small are cheaper to draw without the graphics card, and the agents' work comes first.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            using (var me = Process.GetCurrentProcess()) me.PriorityClass = ProcessPriorityClass.BelowNormal;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            menu = BuildMenu(app);
            empty = NewWindow(CritterView.Pill(new TextBlock { Text = "No agents around", Foreground = Brushes.White, FontSize = 12, Margin = new Thickness(2) }));
            empty.ContextMenu = menu;
            Show(Look() ?? latest);

            var animate = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
            animate.Tick += delegate { Animate(); };
            animate.Start();
            var scan = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            scan.Tick += delegate { ScanInBackground(app.Dispatcher); };
            scan.Start();
            app.Run();
        }

        void Animate()
        {
            frame++;
            foreach (var p in perches.Values)
            {
                if (!p.Window.IsVisible) continue;
                var s = p.View.Sprite;
                s.Age++;
                // Resting critters move slowly, so they are drawn less often.
                var calm = (s.Mood == Mood.Idle || s.Mood == Mood.Sleeping) && s.Age > 8 && !s.Held;
                if (calm && (frame + s.Phase) % 2 != 0) continue;
                s.Frame = frame;
                s.Refresh();
            }
        }

        void ScanInBackground(Dispatcher ui)
        {
            if (Interlocked.Exchange(ref scanning, 1) == 1) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                var found = Look();
                ui.BeginInvoke(new Action(delegate
                {
                    if (found != null) Show(found);
                    scanning = 0;
                }));
            });
        }

        // The agents can change their files at any time. If one can't be understood, skip this look and keep the critters.
        List<Session> Look()
        {
            try { return watcher.Scan(); }
            catch (Exception e)
            {
                try { File.WriteAllText(settingsFile + ".error.txt", DateTime.Now + "\r\n" + e); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return null;
            }
        }

        static Window NewWindow(UIElement content)
        {
            var w = new Window
            {
                Title = "Critter", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
                ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, Content = content
            };
            // A tool window stays out of Alt+Tab.
            w.SourceInitialized += delegate { var h = new WindowInteropHelper(w).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80); };
            // Windows opens every window at least 136 pixels wide; asking again gives the real size.
            w.ContentRendered += delegate { w.SizeToContent = SizeToContent.Manual; w.SizeToContent = SizeToContent.WidthAndHeight; };
            return w;
        }

        void Show(List<Session> sessions)
        {
            latest = sessions;
            var shown = gang.Update(sessions);
            foreach (var id in perches.Keys.Where(k => sessions.All(s => s.Id != k)).ToList())
            {
                if (held == perches[id]) held = null;
                perches[id].Window.Close();
                perches.Remove(id);
            }
            foreach (var v in shown)
                if (!perches.ContainsKey(v.Session.Id)) perches[v.Session.Id] = NewPerch(v);
            foreach (var p in perches.Values)
            {
                var visible = shown.Contains(p.View);
                if (visible && !p.Window.IsVisible) p.Window.Show();
                if (!visible && p.Window.IsVisible) p.Window.Hide();
            }
            if (shown.Count == 0 && !empty.IsVisible) empty.Show();
            if (shown.Count > 0 && empty.IsVisible) empty.Hide();
            order = shown.Select(v => v.Session.Id).ToList();
            Place();
        }

        Perch NewPerch(CritterView view)
        {
            var p = new Perch { View = view, Window = NewWindow(view) };
            view.ContextMenu = menu;
            p.Window.SizeChanged += delegate { Place(); };
            p.Window.MouseLeftButtonDown += (o, e) =>
            {
                held = p;
                moving = false;
                everyone = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                grabbed = Cursor(p.Window);
                heldFrom = new Point(p.Window.Left, p.Window.Top + p.View.Above);
                p.Window.CaptureMouse();
            };
            p.Window.MouseMove += (o, e) => { if (held == p) Drag(Cursor(p.Window)); };
            p.Window.MouseLeftButtonUp += (o, e) => { if (held == p) Drop(true); };
            p.Window.LostMouseCapture += delegate { if (held == p) Drop(false); };
            return p;
        }

        // Asks Windows, because a mouse event's own position can lag behind while its window is moving.
        static Point Cursor(Window w)
        {
            CursorPosition at;
            GetCursorPos(out at);
            return PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice.Transform(new Point(at.X, at.Y));
        }

        void Drag(Point now)
        {
            var by = now - grabbed;
            if (!moving && by.Length < 4) return; // still a click
            moving = true;
            if (everyone)
            {
                grabbed = now;
                right += by.X;
                bottom += by.Y;
                foreach (var id in pinned.Keys.ToList()) pinned[id] += by;
                foreach (var p in perches.Values) p.View.Sprite.Held = true;
            }
            else
            {
                pinned[held.View.Session.Id] = heldFrom + by;
                held.View.Sprite.Held = true;
            }
            Place();
        }

        void Drop(bool released)
        {
            var p = held;
            held = null;
            p.Window.ReleaseMouseCapture();
            foreach (var other in perches.Values) other.View.Sprite.Held = false;
            if (moving) SaveSettings();
            else if (released)
            {
                p.View.Hush();
                if (p.View.Session.Link == null) return;
                try { Process.Start(new ProcessStartInfo(p.View.Session.Link) { UseShellExecute = true }).Dispose(); }
                catch (System.ComponentModel.Win32Exception) { }
                catch (NullReferenceException) { } // the app was already open, so there is no new process
            }
        }

        // Moved critters stay where they were put. The rest line up leftwards from the corner,
        // oldest first, so a new one never shifts the others.
        void Place()
        {
            var area = SystemParameters.WorkArea;
            if (double.IsNaN(right)) { right = area.Right - 12; bottom = area.Bottom - 4; }
            var from = right > area.Left && right <= area.Right + 1 ? area.Left : SystemParameters.VirtualScreenLeft;
            if (empty.IsVisible) Move(empty, right - empty.ActualWidth, bottom - empty.ActualHeight);

            var rows = new List<List<Perch>> { new List<Perch>() };
            double x = right;
            foreach (var id in order.Where(perches.ContainsKey))
            {
                var p = perches[id];
                Point pin;
                if (pinned.TryGetValue(id, out pin)) { Move(p.Window, pin.X, pin.Y - p.View.Above); continue; }
                if (rows.Last().Count > 0 && x - p.Window.ActualWidth < from) { rows.Add(new List<Perch>()); x = right; }
                rows.Last().Add(p);
                x -= p.Window.ActualWidth;
            }
            // Rows stack upwards, and everyone shuffles down if that would run off the top of the screen.
            // Tops line up within a row, so the critters stand level.
            var heights = rows.Select(r => r.Count == 0 ? 0 : r.Max(p => p.Height)).ToList();
            var y = Math.Max(bottom, SystemParameters.VirtualScreenTop + heights.Sum());
            for (int i = 0; i < rows.Count; i++)
            {
                y -= heights[i];
                x = right;
                foreach (var p in rows[i]) Move(p.Window, x -= p.Window.ActualWidth, y - p.View.Above);
            }
        }

        static void Move(Window w, double x, double y)
        {
            double minX = SystemParameters.VirtualScreenLeft, minY = SystemParameters.VirtualScreenTop;
            x = Math.Max(minX, Math.Min(minX + SystemParameters.VirtualScreenWidth - w.ActualWidth, x));
            y = Math.Max(minY, Math.Min(minY + SystemParameters.VirtualScreenHeight - w.ActualHeight, y));
            if (!(Math.Abs(w.Left - x) < 0.1)) w.Left = x; // also true while Left is still unset
            if (!(Math.Abs(w.Top - y) < 0.1)) w.Top = y;
        }

        ContextMenu BuildMenu(Application app)
        {
            var m = new ContextMenu();
            var names = new MenuItem { Header = "Hide names", IsCheckable = true, IsChecked = gang.HideNames };
            names.Click += delegate
            {
                gang.HideNames = names.IsChecked;
                foreach (var p in perches.Values) if (p.View.Calling) p.View.Call(gang.HideNames); // reword open questions
                Changed();
            };
            var nappers = new MenuItem { Header = "Hide nappers", IsCheckable = true, IsChecked = gang.HideNappers };
            nappers.Click += delegate { gang.HideNappers = nappers.IsChecked; Changed(); };

            var sounds = new MenuItem { Header = "Sounds", IsCheckable = true, IsChecked = !gang.Quiet };
            sounds.Click += delegate { gang.Quiet = !sounds.IsChecked; Changed(); };

            var who = new MenuItem { Header = "Show" };
            foreach (Kind k in Enum.GetValues(typeof(Kind)))
            {
                var kind = k;
                var item = new MenuItem { Header = kind == Kind.Grok ? "Grok Bot" : kind.ToString(), IsCheckable = true, IsChecked = !gang.Off.Contains(kind), StaysOpenOnClick = true };
                item.Click += delegate
                {
                    if (item.IsChecked) gang.Off.Remove(kind); else gang.Off.Add(kind);
                    Changed();
                };
                who.Items.Add(item);
            }

            var size = new MenuItem { Header = "Size" };
            foreach (var option in new[] { new { Text = "Small", Px = 3.0 }, new { Text = "Medium", Px = 4.0 }, new { Text = "Large", Px = 6.0 } })
            {
                var px = option.Px;
                var item = new MenuItem { Header = option.Text, IsChecked = gang.Px == px };
                item.Click += delegate
                {
                    foreach (MenuItem other in size.Items) other.IsChecked = other == item;
                    gang.Px = px;
                    Changed();
                };
                size.Items.Add(item);
            }

            var line = new MenuItem { Header = "Line up again" };
            line.Click += delegate { pinned.Clear(); Changed(); };
            var home = new MenuItem { Header = "Back to the corner" };
            home.Click += delegate { pinned.Clear(); right = double.NaN; Changed(); };
            var quit = new MenuItem { Header = "Quit" };
            quit.Click += delegate { app.Shutdown(); };
            foreach (var item in new object[] { names, nappers, sounds, who, size, new Separator(), line, home, new Separator(), quit }) m.Items.Add(item);
            return m;
        }

        void Changed() { Show(latest); SaveSettings(); }

        // Line 1: size;hide nappers;right;bottom;hide names;quiet. Line 2: agents not shown. Then one line per moved critter.
        void LoadSettings()
        {
            try
            {
                var lines = File.ReadAllLines(settingsFile);
                var v = lines[0].Split(';').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                if (v.Length < 4) return;
                if (v[0] >= 2 && v[0] <= 10) gang.Px = v[0];
                gang.HideNappers = v[1] == 1;
                right = v[2];
                bottom = v[3];
                gang.HideNames = v.Length > 4 && v[4] == 1;
                gang.Quiet = v.Length > 5 && v[5] == 1;
                foreach (var word in lines.Skip(1).Take(1).SelectMany(l => l.Split(' ')))
                {
                    Kind kind;
                    if (Enum.TryParse(word, out kind)) gang.Off.Add(kind);
                }
                foreach (var part in lines.Skip(2).Select(l => l.Split(';')).Where(l => l.Length == 3))
                    pinned[part[0]] = new Point(double.Parse(part[1], CultureInfo.InvariantCulture), double.Parse(part[2], CultureInfo.InvariantCulture));
            }
            catch (IOException) { }
            catch (FormatException) { }
            catch (IndexOutOfRangeException) { }
        }

        void SaveSettings()
        {
            // Forget where long-gone critters stood once there are many.
            foreach (var id in pinned.Keys.Where(k => !perches.ContainsKey(k)).Take(Math.Max(0, pinned.Count - 100)).ToList()) pinned.Remove(id);
            var numbers = new[] { gang.Px, gang.HideNappers ? 1 : 0, right, bottom, gang.HideNames ? 1 : 0, gang.Quiet ? 1 : 0 };
            var lines = new List<string> { string.Join(";", numbers.Select(x => x.ToString(CultureInfo.InvariantCulture))), string.Join(" ", gang.Off) };
            lines.AddRange(pinned.Select(p => string.Format(CultureInfo.InvariantCulture, "{0};{1};{2}", p.Key, p.Value.X, p.Value.Y)));
            try { File.WriteAllLines(settingsFile, lines); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Test aid: one line per critter with its mood, agent, name, nickname and question.
        void List(string file)
        {
            gang.Quiet = true;
            watcher.WaitForSlowOnes();
            File.WriteAllLines(file, gang.Update(watcher.Scan()).Select(v => string.Join("\t", v.Session.Mood, v.Session.Kind, v.Session.Name, v.Nickname, v.Session.Ask, v.Session.Status, v.Session.Levels == null ? "" : string.Join(",", v.Session.Levels))));
        }

        // Test aid: every critter at three moments of its animation, on dark, mid and light backdrops.
        void Snapshot(string file, bool hideNames)
        {
            gang.HideNames = hideNames;
            gang.Quiet = true;
            watcher.WaitForSlowOnes();
            if (!isTest) { watcher.Scan(); Thread.Sleep(5000); } // Docker's processor use needs two readings
            var stage = new WrapPanel { MaxWidth = 1250 };
            var views = gang.Update(watcher.Scan());
            foreach (var v in views) { v.Sprite.Age = 100; stage.Children.Add(v); if (v.Session.Mood == Mood.Done) v.Call(hideNames); }
            stage.Measure(new Size(1250, double.PositiveInfinity));
            stage.Arrange(new Rect(stage.DesiredSize));
            var size = stage.DesiredSize;
            if (views.Count == 0) return;
            var shades = new[] { Color.FromRgb(30, 32, 40), Color.FromRgb(110, 140, 170), Color.FromRgb(240, 240, 240) };
            var sheet = new DrawingVisual();
            using (var dc = sheet.RenderOpen())
                for (int i = 0; i < shades.Length; i++)
                {
                    foreach (var v in views) { v.Sprite.Frame = 40 + i * 3; v.Sprite.InvalidateVisual(); }
                    stage.UpdateLayout();
                    var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(stage);
                    var at = new Rect(0, i * size.Height, bmp.PixelWidth, bmp.PixelHeight);
                    dc.DrawRectangle(new SolidColorBrush(shades[i]), null, at);
                    dc.DrawImage(bmp, at);
                }
            var all = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height * shades.Length), 96, 96, PixelFormats.Pbgra32);
            all.Render(sheet);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(all));
            using (var f = File.Create(file)) png.Save(f);
        }
    }
}
