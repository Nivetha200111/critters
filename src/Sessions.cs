// One watcher per agent. Each turns what that agent leaves on disk into sessions with a mood.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Critters
{
    // Claude Code keeps sessions/<pid>.json for every live session, with its status, plus a transcript.
    class ClaudeSource : ISource
    {
        readonly string root;
        readonly Dictionary<string, string> transcripts = new Dictionary<string, string>();
        class Now { public Mood Mood = Mood.Thinking; public string Tool, Question; }
        readonly Cache<Now> nows = new Cache<Now>();
        readonly Cache<string> closings = new Cache<string>();

        public ClaudeSource(string root) { this.root = root; }

        public List<Session> Scan()
        {
            var found = new List<Session>();
            foreach (var file in Data.Files(Path.Combine(root, "sessions"), "*.json", false))
            {
                if (!Regex.IsMatch(Path.GetFileName(file), @"^\d+\.json$")) continue; // the .key files are secrets
                try
                {
                    var s = Read(Data.Obj(Data.ReadAll(file)));
                    if (s != null) found.Add(s);
                }
                catch (IOException) { }
            }
            return found;
        }

        Session Read(Dictionary<string, object> d)
        {
            var id = Data.Str(d, "sessionId");
            if (id == null || !Regex.IsMatch(id, "^[0-9A-Za-z-]+$")) return null;
            if (!IsAlive((int)Data.Num(d, "pid"), Data.Str(d, "procStart"))) return null;

            var folder = Data.FolderName(Data.Str(d, "cwd"));
            if (folder == UsageSource.Folder) return null; // only the clock asking for the time
            var host = Data.Str(d, "hostSessionId");
            var s = new Session
            {
                Kind = Kind.Claude, Id = "claude-" + id, Detail = folder, StartedAt = Data.Num(d, "startedAt"),
                Name = Data.FirstText(Data.Str(d, "name"), folder, "Claude"),
                Link = host != null && Regex.IsMatch(host, "^local_[0-9A-Za-z-]+$") ? "claude://claude.ai/epitaxy/" + host : null
            };
            var changed = Data.Num(d, "statusUpdatedAt");
            if (changed == 0) changed = s.StartedAt;
            s.Since = Data.Epoch.AddMilliseconds(changed);
            var status = Data.Str(d, "status");
            if (status == "waiting" || status == "busy")
            {
                var doing = Activity(id);
                s.Mood = status == "waiting" ? Mood.Waiting : doing.Mood;
                if (s.Mood == Mood.Waiting)
                {
                    s.Ask = doing.Question ?? AskFor(doing.Tool);
                    s.AskIsPrivate = doing.Question != null;
                }
            }
            else
            {
                s.Mood = Moods.Resting(s.Since.Value);
                if (s.Mood == Mood.Done && changed - s.StartedAt < 5000) s.Mood = Mood.Idle; // just opened, nothing done yet
                var question = (DateTime.UtcNow - s.Since.Value).TotalHours < 1 ? Closing(id) : null;
                if (question != null)
                {
                    s.Mood = Mood.Waiting;
                    s.Ask = question;
                    s.AskIsPrivate = true;
                }
            }
            return s;
        }

        // A crashed session leaves its file behind, and Windows reuses process ids,
        // so the process must exist and have started when the file says it did.
        static bool IsAlive(int pid, string procStart)
        {
            if (pid <= 0) return false;
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    long expected;
                    if (!long.TryParse(procStart, out expected)) return true;
                    try { return Math.Abs(p.StartTime.ToFileTimeUtc() - expected) < TimeSpan.TicksPerSecond * 2; }
                    catch (Win32Exception) { return true; }
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        static string AskFor(string tool)
        {
            if (tool == null) return "I need you!";
            if (tool == "ExitPlanMode") return "My plan is ready. Take a look?";
            if (tool == "AskUserQuestion") return "I have a question!";
            switch (Moods.ForTool(tool))
            {
                case Mood.Typing: return "Can I edit a file?";
                case Mood.Running: return "Can I run a command?";
                case Mood.Web: return "Can I use the web?";
                case Mood.Reading: return "Can I read something?";
                default: return "Can I use a tool?";
            }
        }

        Now Activity(string id)
        {
            var path = Transcript(id);
            try { return path == null ? new Now() : nows.Get(path, Latest); }
            catch (IOException) { return new Now(); }
        }

        string Transcript(string id)
        {
            string path;
            if (transcripts.TryGetValue(id, out path) && File.Exists(path)) return path;
            path = Data.Dirs(Path.Combine(root, "projects")).Select(p => Path.Combine(p, id + ".jsonl")).FirstOrDefault(File.Exists);
            if (path != null) transcripts[id] = path;
            return path;
        }

        string Closing(string id)
        {
            var path = Transcript(id);
            try { return path == null ? null : closings.Get(path, ClosingQuestion); }
            catch (IOException) { return null; }
        }

        // A turn can end by asking you something, and its status is then plain "idle". The desktop app keeps
        // that question in the turn's wrap_up call; elsewhere it is a last line that ends in a question mark.
        static string ClosingQuestion(string path)
        {
            var sawText = false;
            foreach (var line in Data.NewestLines(path))
            {
                if (line.IndexOf("\"type\":\"assistant\"", StringComparison.Ordinal) < 0 && line.IndexOf("\"type\":\"user\"", StringComparison.Ordinal) < 0) continue;
                var d = Data.Obj(line);
                if (d == null || (d.ContainsKey("isSidechain") && true.Equals(d["isSidechain"]))) continue;
                var type = Data.Str(d, "type");
                var msg = Data.Obj(d, "message");
                if (msg == null || (type != "assistant" && type != "user")) continue;
                var blocks = Data.List(msg, "content");
                if (type == "user" && blocks.All(b => Data.Str(b, "type") != "tool_result")) return null; // the start of the turn
                if (type == "user") continue;
                foreach (var b in Enumerable.Reverse(blocks))
                {
                    if (Data.Str(b, "type") == "text" && !sawText)
                    {
                        sawText = true;
                        var last = (Data.Str(b, "text") ?? "").Trim().Split('\n').Last().Trim(' ', '*', '_', '`', '\r');
                        if (last.EndsWith("?")) return last;
                    }
                    if ((Data.Str(b, "name") ?? "").EndsWith("wrap_up")) return Data.FirstText(Data.Str(Data.Obj(b, "input"), "ask"));
                }
            }
            return null;
        }

        // Walks back from the newest line. A tool call with no result yet is what the session is
        // doing now; if every call in the latest message has its result, it is thinking again.
        static Now Latest(string path)
        {
            var finished = new HashSet<string>();
            string message = null;
            foreach (var line in Data.NewestLines(path))
            {
                if (line.IndexOf("\"type\":\"assistant\"", StringComparison.Ordinal) < 0 && line.IndexOf("\"type\":\"user\"", StringComparison.Ordinal) < 0) continue;
                var d = Data.Obj(line);
                if (d == null || (d.ContainsKey("isSidechain") && true.Equals(d["isSidechain"]))) continue;
                var type = Data.Str(d, "type");
                var msg = Data.Obj(d, "message");
                if (msg == null || (type != "assistant" && type != "user")) continue;
                var blocks = Data.List(msg, "content");
                if (type == "user")
                {
                    var results = blocks.Where(b => Data.Str(b, "type") == "tool_result").ToList();
                    if (results.Count == 0) return new Now(); // a fresh prompt
                    foreach (var r in results) finished.Add(Data.Str(r, "tool_use_id") ?? "");
                    continue;
                }
                var id = Data.Str(msg, "id") ?? "";
                if (message == null) message = id;
                else if (message != id) return new Now();
                for (var b = blocks.Count - 1; b >= 0; b--)
                {
                    var kind = Data.Str(blocks[b], "type") ?? "";
                    if (kind.EndsWith("tool_use") && !finished.Contains(Data.Str(blocks[b], "id") ?? ""))
                    {
                        var tool = Data.Str(blocks[b], "name") ?? "";
                        var question = tool == "AskUserQuestion" ? Data.Str(Data.List(Data.Obj(blocks[b], "input"), "questions").FirstOrDefault(), "question") : null;
                        return new Now { Mood = Moods.ForTool(tool), Tool = tool, Question = question };
                    }
                    if (finished.Count > 0) continue;
                    if (kind == "text") return new Now { Mood = Mood.Talking };
                    if (kind == "thinking") return new Now();
                }
            }
            return new Now();
        }
    }

    // Codex writes one rollout log per thread, with task_started and task_complete around each turn.
    class CodexSource : ISource
    {
        class Meta { public string Id, Folder; public DateTime Started; public bool Main; }
        class State { public Mood Mood; public bool Resting; public DateTime? At; }

        readonly string root;
        readonly bool live;
        readonly Listing logs;
        readonly Dictionary<string, Meta> metas = new Dictionary<string, Meta>();
        readonly Cache<State> states = new Cache<State>();
        readonly Cache<Dictionary<string, string>> names = new Cache<Dictionary<string, string>>();

        public CodexSource(string root, bool live)
        {
            this.root = root;
            this.live = live;
            logs = new Listing(() => Data.Files(Path.Combine(root, "sessions"), "rollout-*.jsonl", true));
        }

        public List<Session> Scan()
        {
            var found = new List<Session>();
            var recent = logs.Recent(2);
            if (recent.Count == 0 || (live && !Data.IsRunning("codex"))) return found;
            var index = Path.Combine(root, "session_index.jsonl");
            var titles = File.Exists(index) ? names.Get(index, ReadTitles) : new Dictionary<string, string>();
            foreach (var log in recent)
            {
                Meta meta;
                if (!metas.TryGetValue(log, out meta))
                {
                    meta = ReadMeta(Data.FirstLine(log));
                    if (meta == null) continue; // still being created
                    metas[log] = meta;
                }
                if (!meta.Main) continue;
                var state = states.Get(log, Latest);
                var at = state.At ?? File.GetLastWriteTimeUtc(log);
                // A turn that has logged nothing for half an hour was most likely killed.
                var resting = state.Resting || (DateTime.UtcNow - at).TotalMinutes > 30;
                string title;
                titles.TryGetValue(meta.Id, out title);
                found.Add(new Session
                {
                    Kind = Kind.Codex, Id = "codex-" + meta.Id, Name = Data.FirstText(title, meta.Folder, "Codex"), Detail = meta.Folder,
                    StartedAt = Data.Ms(meta.Started), Since = resting ? at : (DateTime?)null, Mood = resting ? Moods.Resting(at) : state.Mood,
                    Link = Regex.IsMatch(meta.Id, "^[0-9a-f-]{36}$") ? "codex://threads/" + meta.Id : null
                });
            }
            return found;
        }

        static Dictionary<string, string> ReadTitles(string path)
        {
            var titles = new Dictionary<string, string>();
            foreach (var line in Data.NewestLines(path))
            {
                var d = Data.Obj(line);
                var id = Data.Str(d, "id");
                if (id != null && !titles.ContainsKey(id)) titles[id] = Data.Str(d, "thread_name");
            }
            return titles;
        }

        static Meta ReadMeta(string line)
        {
            var p = Data.Obj(Data.Obj(line), "payload");
            var id = Data.Str(p, "id");
            if (id == null) return null;
            var source = Data.Str(p, "thread_source");
            // Helper threads belong to the thread that started them.
            return new Meta { Id = id, Folder = Data.FolderName(Data.Str(p, "cwd")), Started = Data.Time(p, "timestamp") ?? DateTime.UtcNow, Main = (source == null || source == "user") && Data.Obj(p, "source") == null };
        }

        static State Latest(string path)
        {
            var finished = new HashSet<string>();
            DateTime? newest = null;
            foreach (var line in Data.NewestLines(path))
            {
                var d = Data.Obj(line);
                if (newest == null) newest = Data.Time(d, "timestamp");
                var p = Data.Obj(d, "payload");
                var type = Data.Str(p, "type") ?? "";
                if (Data.Str(d, "type") == "event_msg")
                {
                    if (type == "task_complete" || type == "turn_aborted") return new State { Resting = true, At = Data.Time(d, "timestamp") ?? newest };
                    if (type == "task_started") return new State { Mood = Mood.Thinking, At = newest };
                    continue;
                }
                if (Data.Str(d, "type") != "response_item") continue;
                var call = Data.Str(p, "call_id");
                if (type.EndsWith("_output")) { finished.Add(call ?? ""); continue; }
                if (type == "web_search_call") return new State { Mood = finished.Count > 0 ? Mood.Thinking : Mood.Web, At = newest };
                if (type.EndsWith("_call"))
                {
                    if (call != null && finished.Contains(call)) continue;
                    var name = Data.Str(p, "name") ?? "shell";
                    if ((Data.Str(p, "input") ?? Data.Str(p, "arguments") ?? "").Contains("apply_patch")) name = "apply_patch";
                    return new State { Mood = Moods.ForTool(name), At = newest };
                }
                var talking = type == "message" && Data.Str(p, "role") == "assistant" && finished.Count == 0;
                return new State { Mood = talking ? Mood.Talking : Mood.Thinking, At = newest };
            }
            return new State { Mood = Mood.Thinking, At = newest };
        }
    }

    // Gemini CLI logs each finished message, so a prompt with no answer yet means it is working.
    class GeminiSource : ISource
    {
        class State { public string Id; public bool Mine; public DateTime? At; }
        readonly Listing logs;
        readonly Cache<State> states = new Cache<State>();

        public GeminiSource(string tmp) { logs = new Listing(() => Data.Dirs(tmp).SelectMany(p => Data.Files(Path.Combine(p, "chats"), "session-*.jsonl", false))); }

        public List<Session> Scan()
        {
            var found = new List<Session>();
            foreach (var log in logs.Recent(0.5))
            {
                var s = states.Get(log, Latest);
                if (s.At == null) continue;
                var age = DateTime.UtcNow - s.At.Value;
                var working = s.Mine && age.TotalMinutes < 10;
                var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(log)));
                found.Add(new Session
                {
                    Kind = Kind.Gemini, Id = "gemini-" + (s.Id ?? Path.GetFileName(log)), Name = folder, Detail = "Gemini CLI",
                    StartedAt = Data.Ms(File.GetCreationTimeUtc(log)), Since = s.At,
                    Mood = working ? Mood.Thinking : !s.Mine && age.TotalSeconds < 10 ? Mood.Talking : Moods.Resting(s.At.Value)
                });
            }
            return found;
        }

        static State Latest(string path)
        {
            var id = Data.Str(Data.Obj(Data.FirstLine(path)), "sessionId");
            foreach (var line in Data.NewestLines(path))
            {
                var d = Data.Obj(line);
                var type = Data.Str(d, "type");
                if (type == "user" || type == "gemini") return new State { Id = id, Mine = type == "user", At = Data.Time(d, "timestamp") };
            }
            return new State { Id = id };
        }
    }

    // Antigravity's chats are private databases: all that shows is when one was last written to.
    class AntigravitySource : ISource
    {
        readonly Listing chats;

        public AntigravitySource(string home)
        {
            chats = new Listing(() => new[] { Path.Combine(home, ".gemini", "antigravity") }
                .Concat(Data.Dirs(Path.Combine(home, ".t3", "userdata", "providers", "antigravity")).Select(d => Path.Combine(d, "antigravity-acp")))
                .SelectMany(d => Data.Files(Path.Combine(d, "conversations"), "*", false))
                .Where(f => f.EndsWith(".db") || f.EndsWith(".db-wal")));
        }

        public List<Session> Scan()
        {
            return chats.Recent(0.5).GroupBy(f => Regex.Replace(f, "-wal$", "")).Select(g =>
            {
                var at = g.Max(f => File.GetLastWriteTimeUtc(f));
                return new Session
                {
                    Kind = Kind.Antigravity, Id = "antigravity-" + Path.GetFileNameWithoutExtension(g.Key), Name = "Antigravity chat", Detail = "Antigravity",
                    StartedAt = Data.Ms(File.GetCreationTimeUtc(g.Key)), Since = at,
                    Mood = (DateTime.UtcNow - at).TotalSeconds < 45 ? Mood.Thinking : Moods.Resting(at)
                };
            }).ToList();
        }
    }

    // Grok Bot caches its list of bots and each bot's messages, under base32 file names.
    class GrokBotSource : ISource
    {
        class Last { public string Kind, Type, Question; public DateTime At; public DateTime First; }
        readonly bool live;
        readonly Listing transcripts;
        readonly Func<string[]> rosterFiles;
        string[] rosterList = new string[0];
        DateTime rosterNext;
        readonly Dictionary<string, string> keys = new Dictionary<string, string>();
        readonly Cache<Dictionary<string, string>> rosters = new Cache<Dictionary<string, string>>();
        readonly Cache<Last> lasts = new Cache<Last>();

        // Its file names are too long for ordinary Windows paths, hence the \\?\ prefix.
        public GrokBotSource(string folder, bool live)
        {
            var dir = @"\\?\" + Path.GetFullPath(folder);
            this.live = live;
            transcripts = new Listing(() => Data.Files(dir, "*.blob", false).Where(f => BotId(f) != ""));
            rosterFiles = () => Data.Files(dir, "*.blob", false).Where(f => Key(f).EndsWith("roster.last-roster")).ToArray();
        }

        string BotId(string file) { return Regex.Match(Key(file), @"transcript\.replicas\.([0-9a-f-]{36})$").Groups[1].Value; }

        public List<Session> Scan()
        {
            var found = new Dictionary<string, Session>();
            var files = transcripts.Recent(2);
            if (files.Count == 0 || (live && !Data.IsRunning("Grok Bot"))) return new List<Session>();
            if (DateTime.UtcNow > rosterNext) { rosterList = rosterFiles(); rosterNext = DateTime.UtcNow.AddSeconds(10); }
            var names = new Dictionary<string, string>();
            foreach (var f in rosterList)
                foreach (var bot in rosters.Get(f, ReadRoster)) names[bot.Key] = bot.Value;
            foreach (var f in files)
            {
                var id = BotId(f);
                var last = lasts.Get(f, ReadLast);
                if (last == null || (DateTime.UtcNow - last.At).TotalHours > 2) continue;
                string name;
                names.TryGetValue(id, out name);
                var asked = last.Kind == "message" && (DateTime.UtcNow - last.At).TotalMinutes < 10;
                found[id] = new Session
                {
                    Kind = Kind.Grok, Id = "grok-" + id, Name = Data.FirstText(name, "Grok bot"), Detail = "Grok Bot", StartedAt = Data.Ms(last.First), Since = last.At,
                    Mood = asked ? Mood.Thinking : last.Type == "widget" ? Mood.Waiting : Moods.Resting(last.At),
                    Ask = asked ? null : last.Question ?? "I have a question!", AskIsPrivate = last.Question != null
                };
            }
            return found.Values.ToList();
        }

        string Key(string file)
        {
            string key;
            if (keys.TryGetValue(file, out key)) return key;
            var bytes = new List<byte>();
            int bits = 0, value = 0;
            foreach (var c in Path.GetFileNameWithoutExtension(file))
            {
                var digit = "abcdefghijklmnopqrstuvwxyz234567".IndexOf(c);
                if (digit < 0) break;
                value = ((value << 5) | digit) & 0xFFFF;
                bits += 5;
                if (bits >= 8) { bits -= 8; bytes.Add((byte)(value >> bits)); }
            }
            return keys[file] = Encoding.UTF8.GetString(bytes.ToArray());
        }

        static Dictionary<string, string> ReadRoster(string path)
        {
            var names = new Dictionary<string, string>();
            foreach (var row in Data.List(Data.Obj(Data.Obj(Data.ReadAll(path)), "value"), "rows"))
                if (Data.Str(row, "id") != null) names[Data.Str(row, "id")] = Data.Str(row, "name");
            return names;
        }

        static Last ReadLast(string path)
        {
            var entries = Data.List(Data.Obj(Data.Obj(Data.ReadAll(path)), "value"), "entries");
            if (entries.Count == 0) return null;
            var e = entries[entries.Count - 1];
            return new Last
            {
                Kind = Data.Str(e, "kind"), Type = Data.Str(Data.Obj(e, "message"), "type"), Question = Data.Str(Data.Obj(Data.Obj(e, "message"), "widget"), "prompt"),
                At = Data.Epoch.AddMilliseconds(Data.Num(e, "timestampMs")), First = Data.Epoch.AddMilliseconds(Data.Num(entries[0], "timestampMs"))
            };
        }
    }

    // Harness task boxes, through Docker's local read-only calls. Runs on its own thread so that
    // a stuck Docker never freezes the others.
    class DockerSource : ISource
    {
        class Box { public Session Session; public double Cpu = -1; public DateTime Read, Gone; }
        readonly Dictionary<string, Box> boxes = new Dictionary<string, Box>();
        volatile List<Session> latest = new List<Session>();

        public DockerSource()
        {
            var t = new Thread(delegate()
            {
                while (true)
                {
                    try { Poll(); }
                    catch (IOException) { latest = new List<Session>(); }
                    catch (TimeoutException) { latest = new List<Session>(); }
                    catch (UnauthorizedAccessException) { latest = new List<Session>(); }
                    Thread.Sleep(boxes.Count > 0 ? 3000 : 8000);
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public List<Session> Scan() { return latest; }

        void Poll()
        {
            var running = new HashSet<string>();
            var all = Data.Parse(Get("/containers/json")) as object[];
            if (all == null) return;
            foreach (var c in all.OfType<Dictionary<string, object>>())
            {
                var id = Data.Str(c, "Id");
                var name = BoxName(c);
                if (id == null || name == null) continue;
                running.Add(id);
                Box box;
                if (!boxes.TryGetValue(id, out box))
                    boxes[id] = box = new Box { Session = new Session { Kind = Kind.Docker, Id = "docker-" + id, Name = name, StartedAt = Data.Num(c, "Created") * 1000 } };
                Update(box, id);
            }
            foreach (var id in boxes.Keys.Where(k => !running.Contains(k)).ToList())
            {
                var box = boxes[id];
                if (box.Gone == default(DateTime)) box.Gone = DateTime.UtcNow;
                box.Session = Copy(box.Session, Mood.Done, box.Session.Detail, box.Gone);
                if ((DateTime.UtcNow - box.Gone).TotalSeconds > 90) boxes.Remove(id);
            }
            latest = boxes.Values.Select(b => b.Session).ToList();
        }

        // Harbor names a task's box <task>__<run>__env and calls its main service "main"; its network
        // sidecars and ordinary containers such as databases are left out.
        static string BoxName(Dictionary<string, object> c)
        {
            var labels = Data.Obj(c, "Labels");
            var harbor = Regex.Match(Data.Str(labels, "com.docker.compose.project") ?? "", "^(.+?)__[A-Za-z0-9]+(__env)?$");
            if (harbor.Success) return Data.Str(labels, "com.docker.compose.service") == "main" ? harbor.Groups[1].Value : null;
            object names;
            var first = c.TryGetValue("Names", out names) && names is object[] ? ((object[])names).OfType<string>().FirstOrDefault() : null;
            return first != null && first.IndexOf("sandbox", StringComparison.OrdinalIgnoreCase) >= 0 ? first.TrimStart('/') : null;
        }

        void Update(Box box, string id)
        {
            var stats = Data.Obj(Get("/containers/" + id + "/stats?stream=false&one-shot=true"));
            var cpu = Data.Num(Data.Obj(Data.Obj(stats, "cpu_stats"), "cpu_usage"), "total_usage") / 1e9;
            var now = DateTime.UtcNow;
            var cores = box.Cpu < 0 ? 0 : (cpu - box.Cpu) / Math.Max(0.1, (now - box.Read).TotalSeconds);
            box.Cpu = cpu;
            box.Read = now;
            var agent = Regex.Match(Get("/containers/" + id + "/top?ps_args=-eo%20pid,comm"), "\"(claude|codex|gemini|opencode|aider|goose|qwen)\"").Groups[1].Value;
            var inside = agent == "" ? "Docker box" : char.ToUpper(agent[0]) + agent.Substring(1) + " inside a Docker box";
            box.Session = Copy(box.Session, cores > 0.15 ? Mood.Running : agent != "" ? Mood.Thinking : Mood.Idle, inside, null);
        }

        // The window may be reading the old one, so each change is a new object.
        static Session Copy(Session s, Mood mood, string detail, DateTime? since)
        {
            return new Session { Kind = s.Kind, Id = s.Id, Name = s.Name, StartedAt = s.StartedAt, Mood = mood, Detail = detail, Since = since };
        }

        static string Get(string path)
        {
            using (var pipe = new NamedPipeClientStream(".", "docker_engine", PipeDirection.InOut))
            {
                pipe.Connect(500);
                var ask = Encoding.ASCII.GetBytes("GET " + path + " HTTP/1.0\r\nHost: docker\r\n\r\n");
                pipe.Write(ask, 0, ask.Length);
                using (var r = new StreamReader(pipe, Encoding.UTF8))
                {
                    var reply = r.ReadToEnd();
                    var body = reply.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                    return body > 0 && Regex.IsMatch(reply, @"^HTTP/1\.\d 200") ? reply.Substring(body + 4) : "";
                }
            }
        }
    }
}
