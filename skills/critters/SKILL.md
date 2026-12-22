---
name: critters
description: Show the user's running AI agent sessions (Claude, Codex, Gemini, Antigravity, Grok Bot, Docker sandboxes) as cute always-on-top desktop critters on Windows, or change how they look and behave. Use when the user asks to start, show, stop or hide the critters, or wants their own version, such as a new animal, colour, hat, mood, sound, nickname or agent.
argument-hint: "[start | stop | status | what to change]"
---

# Critters

A small Windows app that shows every running agent session as a pixel critter. It only reads the agents' own local files and sends nothing anywhere. It is built from the source in this plugin, on the user's PC, with the C# compiler that comes with Windows.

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
| `test` | Builds the source in use and checks it against made-up sessions (needs Python 3) |

It works on Windows only. On anything else, say so and stop.

After the first start, tell the user in a line or two: drag a critter to move it, Shift+drag to move them all, click a Claude or Codex one to open its session, right-click for hiding names, sounds, size and quitting. They do not come back by themselves after a restart.

## Changing them

1. Run `customize`. Edit only the copy in `.critters/source`: the plugin's own folder is replaced on every update.
2. Make the change:

| To change | Look in |
|---|---|
| Looks: colours, faces, hats, what each mood does | `src/Sprite.cs`: `Coats` has one row of colours per agent, `DrawHat` the hats, `InFront` the props. Everything is blocks on a 26 x 24 grid, `P(x, y, width, height, colour)` |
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
