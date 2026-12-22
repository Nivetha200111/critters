// Docker Sandboxes (sbx), which run in their own small VMs and so never appear in Docker's container list.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;

namespace Critters
{
    class SandboxSource : ISource
    {
        readonly string exe;
        readonly Dictionary<string, Session> known = new Dictionary<string, Session>();
        readonly Dictionary<string, DateTime> gone = new Dictionary<string, DateTime>();
        volatile List<Session> latest = new List<Session>();
        readonly ManualResetEvent ready = new ManualResetEvent(false);

        // Listing takes a second or two, so it has its own thread. It lists every 12 seconds while a sandbox is
        // running or another sbx command has come or gone, and otherwise only once a minute.
        public SandboxSource(string exe)
        {
            this.exe = exe;
            if (!File.Exists(exe)) { ready.Set(); return; }
            var t = new Thread(delegate()
            {
                var listed = DateTime.MinValue;
                var before = "";
                while (true)
                {
                    var commands = string.Join(" ", Data.Running("sbx"));
                    var since = (DateTime.UtcNow - listed).TotalSeconds;
                    if (since < 12 || (since < 60 && known.Count == 0 && commands == before)) { Thread.Sleep(3000); continue; }
                    listed = DateTime.UtcNow;
                    before = commands;
                    try { Poll(); }
                    catch (Win32Exception) { }
                    catch (IOException) { }
                    catch (InvalidOperationException) { }
                    catch (ManagementException) { }
                    ready.Set();
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public void WaitForFirst() { ready.WaitOne(15000); }

        public List<Session> Scan() { return latest; }

        void Poll()
        {
            var parsed = Data.Parse(List());
            var top = parsed as Dictionary<string, object>;
            var rows = parsed is object[] ? ((object[])parsed).OfType<Dictionary<string, object>>().ToList() : Data.List(top, "sandboxes");
            if (parsed == null) return;
            var commands = rows.Any(r => Data.Str(r, "status") == "running") ? Commands() : new List<string>();
            var on = new HashSet<string>();
            foreach (var row in rows.Where(r => Data.Str(r, "status") == "running"))
            {
                var name = Data.Str(row, "name");
                if (string.IsNullOrEmpty(name)) continue;
                on.Add(name);
                gone.Remove(name);
                var agent = Data.Str(row, "agent") ?? "";
                // Something is working in it while an "sbx exec" or "sbx run" is attached to it.
                var busy = commands.Any(c => Regex.IsMatch(c, @"\s(exec|run)\s(.*[\s""])?" + Regex.Escape(name) + @"([\s""]|$)"));
                // "sd-" only says that a script made it.
                known[name] = new Session
                {
                    Kind = Kind.Docker, Id = "sbx-" + name, Name = Regex.Replace(name, "^sd-", ""), Mood = busy ? Mood.Running : Mood.Idle,
                    StartedAt = Data.Ms(Data.Time(row, "created_at") ?? DateTime.UtcNow),
                    Detail = (agent == "" || agent == "shell" ? "" : char.ToUpper(agent[0]) + agent.Substring(1) + " inside a ") + "Docker sandbox"
                };
            }
            foreach (var name in known.Keys.Where(k => !on.Contains(k)).ToList())
            {
                if (!gone.ContainsKey(name)) gone[name] = DateTime.UtcNow;
                var s = known[name];
                known[name] = new Session { Kind = s.Kind, Id = s.Id, Name = s.Name, StartedAt = s.StartedAt, Detail = s.Detail, Mood = Mood.Done, Since = gone[name] };
                if ((DateTime.UtcNow - gone[name]).TotalSeconds > 90) { known.Remove(name); gone.Remove(name); }
            }
            latest = known.Values.ToList();
        }

        string List()
        {
            var ask = new ProcessStartInfo(exe, "ls --json") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using (var p = Process.Start(ask))
            {
                var reading = p.StandardOutput.ReadToEndAsync();
                if (p.WaitForExit(10000)) return reading.Result;
                p.Kill(); // our own listing, stuck
                return "";
            }
        }

        static List<string> Commands()
        {
            using (var search = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name='sbx.exe'"))
            using (var rows = search.Get())
                return rows.Cast<ManagementObject>().Select(r => r["CommandLine"] as string).Where(c => c != null).ToList();
        }
    }
}
