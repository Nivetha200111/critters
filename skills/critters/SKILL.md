---
name: critters
description: Show the user's running AI agent sessions (Claude, Codex, Gemini, Antigravity, Grok Bot, Docker sandboxes) as cute always-on-top desktop critters on Windows, with a clock that shows plan usage, or change how they look and behave. Use when the user asks to start, show, stop or hide the critters, or wants their own version, such as a new object or animal, colour, mood, sound, nickname or agent.
argument-hint: "[start | stop | status | autostart | what to change]"
---

# Critters

A small Windows app that shows every running agent session as an enchanted castle object in tiny pixels, and a mantel clock with the usage limits. It reads the agents' own local files and sends nothing anywhere; for fresh Claude limits it may run `claude -p /usage`, which uses no tokens. It is built from the source in this plugin, on the user's PC, with the C# compiler that comes with Windows.

The user asked: $ARGUMENTS

Run the control script with PowerShell. With nothing asked for, `start`:

```
powershell -NoProfile -ExecutionPolicy Bypass -File "${CLAUDE_PLUGIN_ROOT}/critters.ps1" start
```

| Word | What it does |
|---|---|
| `start` | Builds if the source changed, then shows the critters |
| `stop` | Closes them |
| `status` | Says whether they are out, and which source is in use |
| `customize` | Copies the source to `.critters/source` in the user's folder; `start` builds that copy from then on |
| `autostart` / `autostart-off` | Starts them at every sign-in to Windows, or undoes that. Only when the user asks for it |
| `test` | Builds the source in use and checks it against made-up sessions (needs Python 3) |

It works on Windows only. On anything else, say so and stop.

After the first start, tell the user in a line or two: drag a critter to move it, Shift+drag to move them all, click a Claude or Codex one to open its session, right-click for hiding names, sounds, size and quitting. They do not come back by themselves after a restart unless the user asks for `autostart`.

## Changing them

1. Run `customize`. Edit only the copy in `.critters/source`: the plugin's own folder is replaced on every update.
2. Make the change:

| To change | Look in |
|---|---|
| Looks | `src/Sprite.cs`. `Coats` has one row of colours per agent. `Character` picks the object: the agent decides the colour, the session the object (`Form`). Each object is a method such as `Teapot`, drawn with `Fill`, `Oval`, `Box` and `Tube` on a stage 104 wide and 96 high with the floor at 92; it ends with `FaceAt(x, y)`. To add one, write its method, add it to `Character` and raise `Forms`. `Strike` says how each mood moves, `InFront` holds the props, `Quirk` the little habits at rest, and `Dust` and `Glow` the magic |
| Eyes and mouths | `OpenEye`, `JoyEye`, `ShutEye`, `HappyEye` and `Mouth` in `src/Sprite.cs`, one letter per pixel |
| The usage clock | `src/Usage.cs` for the numbers, `Clock` in `src/Sprite.cs` for the looks, `hooks/register.ts` in the plugin for passing on Claude's limits |
| Words, speech bubbles, menu, windows | `src/App.cs` |
| Nicknames shown while names are hidden | `src/Nicknames.cs` |
| Sounds | `src/Chime.cs` |
| Which tool means which mood | `Moods.ForTool` in `src/Model.cs` |
| Another agent | Below |

3. Run `test`, then look at `test/out/all.png` in the copy: every critter in every mood, on three backgrounds.
4. Run `start`. It rebuilds and swaps the critters; if the build fails, the old ones stay out.

The compiler only knows C# 5: no `$"..."`, `?.`, `nameof`, `=>` members or `out var`. Warnings count as errors.

### Adding an agent

1. Find where the agent keeps its sessions, and look at the shape of the files (keys and event types) without printing the user's conversations. Never open key, token or credential files.
2. Add it to the end of `Kind` in `src/Model.cs`, and a row to `Coats` in `src/Sprite.cs` and `ByKind` in `src/Nicknames.cs`: both follow the order of `Kind`.
3. Write a class with `List<Session> Scan()` in `src/Sessions.cs`; `GeminiSource` is the shortest to copy. Give each session a steady `Id`, a `Name`, `StartedAt` and a `Mood`. `Scan` runs every second, so use `Listing` to find files and `Cache` to read them. Set `AskIsPrivate` when `Ask` holds the agent's own words.
4. Add it to `Watcher` in `src/Model.cs`, and made-up sessions named like `myagent want: thinking` to `test/make_fixtures.py`.

Keep it read-only and local: the critters must never write to an agent's files or send anything out.
