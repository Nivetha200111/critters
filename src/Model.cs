// Shared pieces: what a session is, and how the agents' own files are read.
// Everything is read-only and stays on this PC. Only names, event types and tool names are kept,
// plus the text of a question an agent is asking you, so its critter can ask it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Critters
{
    public enum Kind { Claude, Codex, Gemini, Antigravity, Grok, Docker, Usage }
    public enum Mood { Thinking, Typing, Running, Reading, Web, Team, Tool, Talking, Waiting, Done, Idle, Sleeping }

    public class Session
    {
        public Kind Kind;
        public string Id, Name, Detail, Link;
        public string Ask; // what it wants from you, when it is waiting
        public bool AskIsPrivate; // the agent's own words, not shown while names are hidden
        public long StartedAt;
        public DateTime? Since;
        public Mood Mood;
        public string Status, Tip; // shown instead of the mood in words, and instead of the usual hover text
        public double[] Levels; // for the clock
    }

    public interface ISource { List<Session> Scan(); }

    public class Watcher
    {
        readonly List<ISource> sources = new List<ISource>();
        readonly SandboxSource sandboxes;

        // fakeHome: a folder laid out like a user folder, for tests. Running apps and Docker are then ignored.
        public Watcher(string fakeHome)
        {
            var home = fakeHome ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roaming = fakeHome == null ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) : Path.Combine(home, "AppData", "Roaming");
            var live = fakeHome == null;
            sources.Add(new UsageSource(home, live));
            sources.Add(new ClaudeSource(Path.Combine(home, ".claude")));
            sources.Add(new CodexSource(Path.Combine(home, ".codex"), live));
            sources.Add(new CodexSource(Path.Combine(home, ".codex-t3"), live));
            sources.Add(new GeminiSource(Path.Combine(home, ".gemini", "tmp")));
            sources.Add(new AntigravitySource(home));
            sources.Add(new GrokBotSource(Path.Combine(roaming, "Grok Bot", "sand-client-persistence"), live));
            var local = fakeHome == null ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) : Path.Combine(home, "AppData", "Local");
            sandboxes = new SandboxSource(Path.Combine(local, "DockerSandboxes", "bin", "sbx.exe"));
            sources.Add(sandboxes);
            if (live) sources.Add(new DockerSource());
        }

        public void WaitForSlowOnes() { sandboxes.WaitForFirst(); }

        public List<Session> Scan()
        {
            var all = new Dictionary<string, Session>();
            foreach (var source in sources)
            {
                try { foreach (var s in source.Scan()) all[s.Id] = s; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return all.Values.OrderBy(s => s.StartedAt).ThenBy(s => s.Id).ToList();
        }
    }

    static class Moods
    {
        public static Mood Resting(DateTime since)
        {
            var age = DateTime.UtcNow - since;
            return age.TotalSeconds < 90 ? Mood.Done : age.TotalMinutes < 10 ? Mood.Idle : Mood.Sleeping;
        }

        public static Mood ForTool(string tool)
        {
            switch (tool)
            {
                case "Write": case "Edit": case "MultiEdit": case "NotebookEdit": case "apply_patch": return Mood.Typing;
                case "Bash": case "PowerShell": case "Monitor": case "exec": case "exec_command": case "shell": case "shell_command": case "wait": case "write_stdin": return Mood.Running;
                case "Read": case "Grep": case "Glob": case "ToolSearch": case "Skill": case "view_image": return Mood.Reading;
                case "Agent": case "Task": case "Workflow": case "spawn_agent": case "wait_agent": return Mood.Team;
                case "AskUserQuestion": case "ExitPlanMode": case "request_user_input": return Mood.Waiting;
                case "advisor": case "update_plan": return Mood.Thinking;
            }
            return Regex.IsMatch(tool, "browser|chrome|firecrawl|fetch|web", RegexOptions.IgnoreCase) ? Mood.Web : Mood.Tool;
        }
    }

    static class Data
    {
        public const int TailBytes = 256 * 1024;
        public static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        // One serializer per thread: the Docker watcher runs on its own.
        static readonly ThreadLocal<JavaScriptSerializer> json =
            new ThreadLocal<JavaScriptSerializer>(() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 500 });

        // Null for anything that is not JSON, such as a line still being written.
        public static object Parse(string text)
        {
            try { return json.Value.DeserializeObject(text); }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        public static Dictionary<string, object> Obj(string text) { return Parse(text) as Dictionary<string, object>; }

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) ? v as Dictionary<string, object> : null;
        }

        public static List<Dictionary<string, object>> List(Dictionary<string, object> d, string key)
        {
            object v;
            var items = d != null && d.TryGetValue(key, out v) && !(v is string) ? v as IEnumerable : null;
            return items == null ? new List<Dictionary<string, object>>() : items.OfType<Dictionary<string, object>>().ToList();
        }

        public static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) ? v as string : null;
        }

        public static long Num(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null && !(v is string) && v is IConvertible ? Convert.ToInt64(v) : 0;
        }

        public static DateTime? Time(Dictionary<string, object> d, string key)
        {
            DateTime t;
            var text = Str(d, key);
            return text != null && DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out t) ? t : (DateTime?)null;
        }

        public static long Ms(DateTime t) { return (long)(t - Epoch).TotalMilliseconds; }

        // The agents keep these files open for writing, so they must be opened fully shared.
        static FileStream Open(string path) { return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

        public static string ReadAll(string path)
        {
            using (var r = new StreamReader(Open(path), Encoding.UTF8)) return r.ReadToEnd();
        }

        public static string FirstLine(string path)
        {
            using (var r = new StreamReader(Open(path), Encoding.UTF8)) return r.ReadLine() ?? "";
        }

        // The last lines of a log, newest first, without the line the cut went through.
        public static IEnumerable<string> NewestLines(string path)
        {
            using (var f = Open(path))
            {
                var end = f.Length; // the log may grow meanwhile
                var given = 0;
                // The answer is nearly always in the last few lines, so start small.
                foreach (var size in new[] { TailBytes / 16, TailBytes })
                {
                    var start = Math.Max(0, end - size);
                    var bytes = new byte[end - start];
                    f.Seek(start, SeekOrigin.Begin);
                    int got = 0, n;
                    while (got < bytes.Length && (n = f.Read(bytes, got, bytes.Length - got)) > 0) got += n;
                    var lines = Encoding.UTF8.GetString(bytes, 0, got).Split('\n');
                    var first = start > 0 ? 1 : 0;
                    for (var i = lines.Length - 1 - given; i >= first; i--)
                        if (lines[i].Length > 1) yield return lines[i];
                    if (start == 0) yield break;
                    given = lines.Length - first;
                }
            }
        }

        public static string[] Files(string dir, string pattern, bool deep)
        {
            return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly) : new string[0];
        }

        public static string[] Dirs(string dir) { return Directory.Exists(dir) ? Directory.GetDirectories(dir) : new string[0]; }

        public static string FolderName(string path)
        {
            return Regex.Match((path ?? "").TrimEnd('\\', '/'), @"[^\\/]*$").Value;
        }

        public static string FirstText(params string[] options) { return options.FirstOrDefault(o => !string.IsNullOrWhiteSpace(o)); }

        static readonly object processLock = new object();
        static ILookup<string, int> processes;
        static DateTime processesRead;

        // Asking Windows for every process is slow, so all watchers share one list that is at most 5 seconds old.
        public static List<int> Running(string process)
        {
            lock (processLock)
            {
                if ((DateTime.UtcNow - processesRead).TotalSeconds > 5)
                {
                    var all = Process.GetProcesses();
                    processes = all.ToLookup(p => p.ProcessName, p => p.Id, StringComparer.OrdinalIgnoreCase);
                    foreach (var p in all) p.Dispose();
                    processesRead = DateTime.UtcNow;
                }
                return processes[process].OrderBy(id => id).ToList();
            }
        }

        public static bool IsRunning(string process) { return Running(process).Count > 0; }
    }

    // Re-reads a file only when it has changed.
    class Cache<T>
    {
        class Entry { public long Length = -1; public DateTime Written; public T Value; }
        readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

        public T Get(string path, Func<string, T> read)
        {
            Entry e;
            if (!entries.TryGetValue(path, out e)) entries[path] = e = new Entry();
            var info = new FileInfo(path);
            if (info.Length != e.Length || info.LastWriteTimeUtc != e.Written)
            {
                e.Value = read(path);
                e.Length = info.Length;
                e.Written = info.LastWriteTimeUtc;
            }
            return e.Value;
        }
    }

    // Searching folders is the slow part, so that happens every 10 seconds only. In between, just the
    // files that were recent are looked at again.
    class Listing
    {
        readonly Func<IEnumerable<string>> find;
        List<string> files = new List<string>();
        DateTime next;

        public Listing(Func<IEnumerable<string>> find) { this.find = find; }

        public List<string> Recent(double hours)
        {
            var searched = DateTime.UtcNow > next;
            if (searched) next = DateTime.UtcNow.AddSeconds(10);
            var recent = (searched ? find() : files).Where(f => (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalHours < hours).ToList();
            files = recent;
            return recent;
        }
    }
}
