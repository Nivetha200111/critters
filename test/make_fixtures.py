"""Writes a fake user folder with sessions from every agent in every mood, plus ones that must NOT show up.

usage: python make_fixtures.py <out folder> <pid of a live process>
"""
import base64, json, os, sys, time, uuid
from datetime import datetime, timezone
from pathlib import Path

home, live = Path(sys.argv[1]), int(sys.argv[2])
out = home / ".claude"
(out / "sessions").mkdir(parents=True, exist_ok=True)
(out / "projects" / "demo_x").mkdir(parents=True, exist_ok=True)
now = int(time.time() * 1000)
n = 0


def tool(name, i, mid="m1"):
    return {"type": "assistant", "message": {"id": mid, "content": [{"type": "tool_use", "id": i, "name": name}]}}


def result(i):
    return {"type": "user", "message": {"content": [{"type": "tool_result", "tool_use_id": i, "content": "x"}]}}


def say(kind):
    return {"type": "assistant", "message": {"id": "m1", "content": [{"type": kind, kind: "x"}]}}


def session(name, status, lines=(), ago=5, pid=live, **extra):
    global n
    n += 1
    sid = f"fixture-{n:02d}"
    d = {"pid": pid, "sessionId": sid, "name": name, "cwd": "C:\\demo\\project", "status": status,
         "startedAt": now - 3_600_000 + n, "statusUpdatedAt": now - ago * 1000, **extra}
    (out / "sessions" / f"{1000 + n}.json").write_text(json.dumps(d), encoding="utf8")
    if lines:
        text = "\n".join(json.dumps(x, separators=(",", ":")) for x in lines) + "\n"
        (out / "projects" / "demo_x" / f"{sid}.jsonl").write_text(text, encoding="utf8")


prompt = {"type": "user", "message": {"content": "hi"}}
session("want: thinking", "busy", [prompt, say("thinking")])
session("want: typing", "busy", [prompt, tool("Edit", "a")])
session("want: running", "busy", [prompt, tool("Bash", "a")])
session("want: reading", "busy", [prompt, tool("Read", "a")])
session("want: web", "busy", [prompt, tool("mcp__Claude_Browser__navigate", "a")])
session("want: helpers", "busy", [prompt, tool("Agent", "a")])
session("want: tinkering", "busy", [prompt, tool("mcp__x__y", "a")])
session("want: talking", "busy", [prompt, say("text")])
session("want: needs you", "waiting")
asking = tool("AskUserQuestion", "a")
asking["message"]["content"][0]["input"] = {"questions": [{"question": "Should the button be blue or green?"}]}
session("want: needs you (question)", "busy", [prompt, asking])
session("want: may I run", "waiting", [prompt, tool("Bash", "a")])
session("want: done", "idle", ago=5)
session("want: chilling", "idle", ago=300)
session("want: napping", "idle", ago=3000)
session("want: typing Penny pricing", "busy", [prompt, tool("Edit", "a")])  # its nickname must not be Penny


def wrap(**given):
    d = tool("mcp__ccd_turn__wrap_up", "w")
    d["message"]["content"][0]["input"] = {"recap": "x", **given}
    return d


def ends(text): return {"type": "assistant", "message": {"id": "m2", "content": [{"type": "text", "text": text}]}}


session("want: needs you (closing ask)", "idle", [prompt, wrap(ask="Want me to send it?"), result("w"), ends("All finished.")])
session("want: needs you (last line)", "idle", [prompt, ends("Here it is.\n\n**Shall I deploy it?**")])
session("want: done (no ask)", "idle", [prompt, wrap(), result("w"), ends("Is it good? Yes.")])
session("want: done (old ask answered)", "idle", [prompt, wrap(ask="OLD"), result("w"), prompt, ends("Sent.")])
# Two parallel tools, one finished: still running the other.
session("want: running (parallel)", "busy", [prompt, tool("Bash", "a"), tool("Read", "b"), result("b")])
session("want: thinking (tool ended)", "busy", [prompt, tool("Bash", "a"), result("a")])
session("want: typing, 1MB log", "busy", [prompt] + [say("text") | {"pad": "z" * 5000}] * 200 + [tool("Write", "a", "m2")])
session("want: thinking, no log", "busy")
# None of these may appear.
session("BAD dead process", "busy", pid=4_000_000)
session("BAD reused pid", "busy", procStart="1")
(out / "sessions" / "1999.json").write_text('{"pid": 12', encoding="utf8")
(out / "sessions" / "1998.abc.key").write_text("not a session", encoding="utf8")
shown = n - 2


def iso(ago): return datetime.fromtimestamp(time.time() - ago, timezone.utc).isoformat().replace("+00:00", "Z")


# ---- Codex
codex = home / ".codex" / "sessions" / "2026" / "12" / "22"
codex.mkdir(parents=True, exist_ok=True)
titles = []


def thread(name, *events, ago=5, source="user"):
    global shown
    tid = str(uuid.uuid5(uuid.NAMESPACE_DNS, name))
    lines = [{"timestamp": iso(3000), "type": "session_meta", "payload": {"id": tid, "timestamp": iso(3000), "cwd": "C:\\demo\\app", "thread_source": source}}]
    lines += [{"timestamp": iso(ago), "type": t, "payload": p} for t, p in events]
    (codex / f"rollout-{tid}.jsonl").write_text("\n".join(json.dumps(x) for x in lines) + "\n", encoding="utf8")
    titles.append(json.dumps({"id": tid, "thread_name": name, "updated_at": iso(ago)}))
    shown += not name.startswith("BAD")


start = ("event_msg", {"type": "task_started"})
end = ("event_msg", {"type": "task_complete"})
call = lambda i, name="exec", text="ls": ("response_item", {"type": "custom_tool_call", "call_id": i, "name": name, "input": text})
back = lambda i: ("response_item", {"type": "custom_tool_call_output", "call_id": i})
thread("codex want: running", start, call("a"))
thread("codex want: typing", start, call("a", text="tools.apply_patch(x)"))
thread("codex want: thinking", start, call("a"), back("a"))
thread("codex want: done", start, call("a"), back("a"), end, ago=20)
thread("codex want: napping", start, end, ago=3000)
thread("codex want: napping (killed)", start, call("a"), ago=4000)
thread("BAD codex helper", start, call("a"), source="subagent")
(home / ".codex" / "session_index.jsonl").write_text("\n".join(titles) + "\n", encoding="utf8")

# ---- Gemini
for name, kind, ago in (("gemini-want-thinking", "user", 5), ("gemini-want-done", "gemini", 30)):
    d = home / ".gemini" / "tmp" / name / "chats"
    d.mkdir(parents=True, exist_ok=True)
    rows = [{"sessionId": name, "kind": "main"}, {"id": "1", "timestamp": iso(ago), "type": kind, "content": []}, {"$set": {"lastUpdated": iso(ago)}}]
    (d / "session-x.jsonl").write_text("\n".join(map(json.dumps, rows)) + "\n", encoding="utf8")
    shown += 1

# ---- Antigravity: just written = thinking, five minutes ago = chilling
d = home / ".gemini" / "antigravity" / "conversations"
d.mkdir(parents=True, exist_ok=True)
for name, ago in (("a", 0), ("b", 300)):
    (d / f"{name}.db").write_bytes(b"x")
    os.utime(d / f"{name}.db", (time.time() - ago,) * 2)
    shown += 1

# ---- Grok Bot
d = home / "AppData" / "Roaming" / "Grok Bot" / "sand-client-persistence"
d.mkdir(parents=True, exist_ok=True)


def blob(key, value):
    (d / (base64.b32encode(key.encode()).decode().rstrip("=").lower() + ".blob")).write_text(json.dumps({"schemaVersion": 1, "value": value}), encoding="utf8")


bots = [("grok want: thinking", "message", {}, 20), ("grok want: needs you", "send-message", {"type": "widget", "widget": {"prompt": "Which photo do you like best?"}}, 60),
        ("grok want: chilling", "send-message", {"type": "text"}, 300), ("BAD grok last week", "send-message", {"type": "text"}, 600000)]
rows = []
for name, kind, message, ago in bots:
    bid = str(uuid.uuid5(uuid.NAMESPACE_DNS, name))
    rows.append({"id": bid, "name": name})
    blob(f"sand.client.slice.account.x.transcript.replicas.{bid}", {"entries": [{"kind": kind, "message": message, "timestampMs": now - ago * 1000}]})
    shown += not name.startswith("BAD")
blob("sand.client.slice.account.x.roster.last-roster", {"rows": rows})

# ---- Usage: the plugin's newer numbers win, a window that is over counts as 0, and the newest Codex log is the one used
def later(hours): return datetime.fromtimestamp(time.time() + hours * 3600, timezone.utc).isoformat()


old = [{"kind": "session", "group": "session", "percent": 5, "resets_at": later(1)}, {"kind": "weekly_all", "group": "weekly", "percent": 6, "resets_at": later(50)},
       {"kind": "weekly_scoped", "group": "weekly", "percent": 32, "resets_at": later(50), "scope": {"model": {"display_name": "Fable"}}}]
(home / ".claude.json").write_text(json.dumps({"cachedUsageUtilization": {"fetchedAtMs": now - 1_800_000, "utilization": {"limits": old}}}), encoding="utf8")
(home / ".critters").mkdir(exist_ok=True)
(home / ".critters" / "usage.json").write_text(json.dumps({"at": now, "limits": [{"kind": "five_hour", "percent": 16.4, "resets_at": later(4)}, {"kind": "seven_day", "percent": 78, "resets_at": later(100)}]}), encoding="utf8")
for name, ago, used in (("usage-old", 7000, 99), ("usage-new", 5000, 40)):
    limits = {"primary": {"used_percent": used, "window_minutes": 300, "resets_at": time.time() - 60}, "secondary": {"used_percent": 19.0, "window_minutes": 10080, "resets_at": time.time() + 9e4}}
    rows = [{"type": "session_meta", "payload": {"id": name, "thread_source": "subagent"}}, {"timestamp": iso(ago), "type": "event_msg", "payload": {"type": "token_count", "rate_limits": limits}}]
    (codex / f"rollout-{name}.jsonl").write_text("\n".join(map(json.dumps, rows)) + "\n", encoding="utf8")
shown += 1

# ---- Docker sandboxes: run.ps1 builds a stand-in sbx.exe that prints this list
d = home / "AppData" / "Local" / "DockerSandboxes" / "bin"
d.mkdir(parents=True, exist_ok=True)
(d / "ls.json").write_text(json.dumps({"sandboxes": [
    {"name": "sd-want-running", "agent": "claude", "status": "running", "created_at": iso(900)},
    {"name": "sd-want-chilling", "agent": "codex", "status": "running", "created_at": iso(800)},
    {"name": "BAD-stopped", "agent": "claude", "status": "stopped", "created_at": iso(700)}]}), encoding="utf8")
shown += 2
print(shown, "critters expected")
