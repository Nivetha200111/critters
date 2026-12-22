"""Compares what Critters made of the made-up sessions with what their names say it should be.

usage: python check.py <list from Critters.exe --list> <number of critters expected>
"""
import re
import sys

MOODS = {"thinking": "Thinking", "typing": "Typing", "running": "Running", "reading": "Reading", "web": "Web", "helpers": "Team",
         "tinkering": "Tool", "talking": "Talking", "needs": "Waiting", "may": "Waiting", "done": "Done", "chilling": "Idle", "napping": "Sleeping"}
ASKS = {"want: needs you": "I need you!", "want: needs you (question)": "Should the button be blue or green?", "want: may I run": "Can I run a command?",
        "want: needs you (closing ask)": "Want me to send it?", "want: needs you (last line)": "Shall I deploy it?", "grok want: needs you": "Which photo do you like best?"}

rows = [line.rstrip("\n").split("\t") for line in open(sys.argv[1], encoding="utf-8-sig")]
problems = []


def check(ok, text):
    if not ok:
        problems.append(text)


check(len(rows) == int(sys.argv[2]), f"{len(rows)} critters, expected {sys.argv[2]}")
for mood, kind, name, nickname, ask, status, levels in rows:
    check(not name.startswith("BAD"), f"{name!r} should not be shown")
    wanted = re.search(r"want[:-] ?(\w+)", name)
    if wanted:
        check(mood == MOODS[wanted[1]], f"{name!r} is {mood}, expected {MOODS[wanted[1]]}")
    if name in ASKS:
        check(ask == ASKS[name], f"{name!r} asks {ask!r}, expected {ASKS[name]!r}")
    check(nickname and nickname.lower() not in name.lower(), f"{name!r} has the nickname {nickname!r}")
check(set(ASKS) <= {r[2] for r in rows}, "a session with a question is missing")
check(sorted(r[0] for r in rows if r[1] == "Antigravity") == ["Idle", "Thinking"], "Antigravity should have one thinking and one idle chat")
clock = [r for r in rows if r[1] == "Usage"]
check([c[2] for c in clock] == ["Claude 16% · wk 78%"], f"the clock says {[c[2] for c in clock]}")
check([c[5] for c in clock] == ["Codex 0% · wk 19%"], f"the clock's second line says {[c[5] for c in clock]}")
check([c[6] for c in clock] == ["78,78,19"], f"the clock's dial shows {[c[6] for c in clock]}")
nicknames = [r[3] for r in rows]
check(len(set(nicknames)) == len(nicknames), "two critters share a nickname: " + ", ".join(sorted({n for n in nicknames if nicknames.count(n) > 1})))

for p in problems:
    print("FAIL:", p)
print(f"{len(rows)} critters checked, {len(problems)} problems")
sys.exit(bool(problems))
