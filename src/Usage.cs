// The clock: how much of your plan limits is used. Codex writes its limits into its session logs. For Claude, the
// plugin leaves the latest ones in .critters/usage.json after each reply (hooks/register.ts). Without the plugin,
// Claude Code is asked to look them up with its own /usage command. That uses no tokens but keeps the processor
// busy for a while, so it happens once an hour at most, and only when Claude has been used since.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Critters
{
    class UsageSource : ISource
    {
        class Limit { public string Agent, Name; public bool Weekly, Scoped; public double Percent; public DateTime? Resets; }
        class Reading { public DateTime At; public List<Limit> Limits = new List<Limit>(); }

        public const string Folder = "critters-usage"; // where Claude is asked from, so that this never shows up as a session
        const int Warn = 90;

        readonly string home;
        readonly bool live;
        readonly Listing codexLogs;
        readonly Cache<Reading> codexReadings = new Cache<Reading>(), claudeReadings = new Cache<Reading>(), feedReadings = new Cache<Reading>();
        readonly Dictionary<string, DateTime> warned = new Dictionary<string, DateTime>();
        List<Session> latest = new List<Session>();
        DateTime next, asked;
        int asking;

        public UsageSource(string home, bool live)
        {
            this.home = home;
            this.live = live;
            codexLogs = new Listing(() => new[] { ".codex", ".codex-t3" }.SelectMany(d => Data.Files(Path.Combine(home, d, "sessions"), "rollout-*.jsonl", true)));
        }

        public List<Session> Scan()
        {
            if (DateTime.UtcNow < next) return latest;
            next = DateTime.UtcNow.AddSeconds(15);
            var claude = Claude();
            var codex = Codex();
            if (live) KeepFresh(claude);
            return latest = claude.Limits.Count + codex.Limits.Count == 0 ? new List<Session>() : new List<Session> { Clock(claude, codex) };
        }

        Session Clock(Reading claude, Reading codex)
        {
            var all = claude.Limits.Concat(codex.Limits).ToList();
            foreach (var l in all.Where(l => l.Resets < DateTime.UtcNow)) { l.Percent = 0; l.Resets = null; } // a new window has begun
            var top = all.OrderByDescending(l => l.Percent).First();
            var lines = new[] { Line("Claude", claude), Line("Codex", codex) }.Where(l => l != null).ToList();
            var tip = all.Select(l => string.Format("{0}, {1}: {2:0}% used{3}", l.Agent, l.Name, l.Percent, l.Resets == null ? "" : ", resets in " + In(l.Resets.Value - DateTime.UtcNow)));
            var ages = new[] { claude, codex }.Where(r => r.Limits.Count > 0).Select(r => r.Limits[0].Agent + " as of " + In(DateTime.UtcNow - r.At) + " ago");

            // Speaks up for two minutes when a limit is nearly used up, once per limit and window.
            string ask = null;
            foreach (var l in all.Where(l => l.Percent >= Warn))
            {
                var key = l.Agent + l.Name + (l.Resets == null ? "" : l.Resets.Value.ToString("yyyyMMddHH"));
                if (!warned.ContainsKey(key)) warned[key] = DateTime.UtcNow;
                if ((DateTime.UtcNow - warned[key]).TotalMinutes < 2) ask = string.Format("{0}'s {1} limit is {2:0}% used!", l.Agent, l.Name, l.Percent);
            }
            return new Session
            {
                Kind = Kind.Usage, Id = "usage", Name = lines[0], Status = lines.Count > 1 ? lines[1] : top.Resets == null ? "all fresh" : "resets in " + In(top.Resets.Value - DateTime.UtcNow),
                Tip = string.Join("\n", tip.Concat(ages)), Levels = new[] { top.Percent, Week(claude), Week(codex) },
                Mood = ask == null ? Mood.Idle : Mood.Waiting, Ask = ask, StartedAt = 0
            };
        }

        static double Week(Reading r) { return r.Limits.Where(l => l.Weekly && !l.Scoped).Select(l => l.Percent).DefaultIfEmpty(-1).First(); }

        static string Line(string agent, Reading r)
        {
            var session = r.Limits.FirstOrDefault(l => !l.Weekly);
            var week = r.Limits.FirstOrDefault(l => l.Weekly && !l.Scoped);
            if (session == null && week == null) return null;
            return agent + (session == null ? "" : string.Format(" {0:0}%", session.Percent)) + (session != null && week != null ? " ·" : "") + (week == null ? "" : string.Format(" wk {0:0}%", week.Percent));
        }

        static string In(TimeSpan t)
        {
            return t.TotalMinutes < 1 ? "under a minute" : t.TotalHours < 1 ? (int)t.TotalMinutes + " min" : t.TotalDays < 1 ? (int)t.TotalHours + " h " + t.Minutes + " min" : (int)t.TotalDays + " d " + t.Hours + " h";
        }

        Reading Claude()
        {
            var cached = Read(claudeReadings, Path.Combine(home, ".claude.json"), ReadClaude);
            var fed = Read(feedReadings, Path.Combine(home, ".critters", "usage.json"), ReadFeed);
            if (fed.Limits.Count == 0 || fed.At <= cached.At) return cached;
            // Limits for a single model come only from Claude Code's own look-up, so keep those while they are recent.
            var both = new Reading { At = fed.At, Limits = fed.Limits.ToList() };
            if ((fed.At - cached.At).TotalHours < 2) both.Limits.AddRange(cached.Limits.Where(l => l.Scoped));
            return both;
        }

        static Reading Read(Cache<Reading> cache, string file, Func<string, Reading> read)
        {
            try { return File.Exists(file) ? cache.Get(file, read) : new Reading(); }
            catch (IOException) { return new Reading(); }
        }

        static Reading ReadFeed(string file)
        {
            var d = Data.Obj(Data.ReadAll(file));
            var r = new Reading { At = Data.Epoch.AddMilliseconds(Data.Num(d, "at")) };
            foreach (var l in Data.List(d, "limits"))
            {
                var kind = Data.Str(l, "kind");
                if (kind != "five_hour" && kind != "seven_day") continue;
                var weekly = kind == "seven_day";
                r.Limits.Add(new Limit { Agent = "Claude", Name = weekly ? "weekly" : "5-hour", Weekly = weekly, Percent = Data.Num(l, "percent"), Resets = Data.Time(l, "resets_at") });
            }
            return r;
        }

        // This file holds other things too; only the cached percentages are looked at.
        static Reading ReadClaude(string file)
        {
            var cached = Data.Obj(Data.Obj(Data.ReadAll(file)), "cachedUsageUtilization");
            var r = new Reading { At = Data.Epoch.AddMilliseconds(Data.Num(cached, "fetchedAtMs")) };
            foreach (var l in Data.List(Data.Obj(cached, "utilization"), "limits"))
            {
                var model = Data.Str(Data.Obj(Data.Obj(l, "scope"), "model"), "display_name");
                var weekly = Data.Str(l, "group") == "weekly";
                r.Limits.Add(new Limit { Agent = "Claude", Name = !weekly ? "5-hour" : model == null ? "weekly" : "weekly " + model, Weekly = weekly, Scoped = Data.Obj(l, "scope") != null, Percent = Data.Num(l, "percent"), Resets = Data.Time(l, "resets_at") });
            }
            return r;
        }

        Reading Codex()
        {
            var best = new Reading();
            foreach (var log in codexLogs.Recent(24 * 8).OrderByDescending(f => File.GetLastWriteTimeUtc(f)).Take(3))
            {
                try
                {
                    var r = codexReadings.Get(log, ReadCodex);
                    if (r.Limits.Count > 0 && r.At > best.At) best = r;
                }
                catch (IOException) { }
            }
            return best;
        }

        static Reading ReadCodex(string log)
        {
            foreach (var line in Data.NewestLines(log))
            {
                if (line.IndexOf("\"token_count\"", StringComparison.Ordinal) < 0) continue;
                var d = Data.Obj(line);
                var limits = Data.Obj(Data.Obj(d, "payload"), "rate_limits");
                var r = new Reading { At = Data.Time(d, "timestamp") ?? DateTime.UtcNow };
                foreach (var l in new[] { Data.Obj(limits, "primary"), Data.Obj(limits, "secondary") }.Where(l => l != null))
                {
                    var minutes = Data.Num(l, "window_minutes");
                    var weekly = minutes >= 24 * 60;
                    var resets = Data.Num(l, "resets_at");
                    r.Limits.Add(new Limit { Agent = "Codex", Name = weekly ? "weekly" : minutes / 60 + "-hour", Weekly = weekly, Percent = Data.Num(l, "used_percent"), Resets = resets == 0 ? (DateTime?)null : Data.Epoch.AddSeconds(resets) });
                }
                if (r.Limits.Count > 0) return r;
            }
            return new Reading();
        }

        void KeepFresh(Reading claude)
        {
            if ((DateTime.UtcNow - claude.At).TotalMinutes < 60 || (DateTime.UtcNow - asked).TotalMinutes < 60) return;
            var used = Data.Files(Path.Combine(home, ".claude", "sessions"), "*.json", false).Select(f => File.GetLastWriteTimeUtc(f)).DefaultIfEmpty().Max();
            if (used < claude.At || Interlocked.Exchange(ref asking, 1) == 1) return;
            asked = DateTime.UtcNow;
            var t = new Thread(delegate()
            {
                try { AskClaude(); }
                catch (Win32Exception) { }
                catch (IOException) { }
                catch (InvalidOperationException) { }
                catch (UnauthorizedAccessException) { }
                finally { asking = 0; }
            });
            t.IsBackground = true;
            t.Start();
        }

        void AskClaude()
        {
            var claude = FindClaude();
            if (claude == null) return;
            var here = Path.Combine(Path.GetTempPath(), Folder);
            Directory.CreateDirectory(here);
            // Without the user's plugins, servers and settings it is quick, and it leaves no session behind.
            var ask = new ProcessStartInfo("cmd.exe", "/d /s /c \"\"" + claude + "\" -p /usage --output-format json --strict-mcp-config --no-session-persistence --setting-sources local\"")
            {
                WorkingDirectory = here, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
            };
            using (var p = Process.Start(ask))
            {
                p.StandardInput.Close();
                p.OutputDataReceived += delegate { };
                p.ErrorDataReceived += delegate { };
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                p.WaitForExit(60000);
            }
        }

        string FindClaude()
        {
            var folders = new[] { Path.Combine(home, ".local", "bin") }
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Select(d => d.Trim(' ', '"')))
                .Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm") });
            return folders.Where(d => d.IndexOfAny(Path.GetInvalidPathChars()) < 0 && Path.IsPathRooted(d))
                .SelectMany(d => new[] { Path.Combine(d, "claude.exe"), Path.Combine(d, "claude.cmd") }).FirstOrDefault(File.Exists);
        }
    }
}
