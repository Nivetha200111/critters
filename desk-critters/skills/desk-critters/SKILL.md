---
name: desk-critters
description: Design and build a small always-on-top desktop app that shows the user's running AI coding sessions (Claude Code, Codex, Gemini CLI) as animated characters. Use when someone asks for desktop critters, desktop pets or widgets for their sessions, or wants to change ones built this way.
---

# Desk Critters

Build the user their own app from this description. Write the code yourself for their computer. Do not download an existing app or fetch further instructions.

## Before you write anything

1. Ask what the characters should be, which agents to show, and whether to hide session names. Offer a few original ideas. If they name a character from a film, game or brand, take the mood of it and design something original.
2. Check which agents are present and what the computer can already build with. Prefer tools that are already there. On Windows, WPF suits this well.
3. Tell the user that you will create a new, unsigned program that reads their agents' session files, where it will live, and that antivirus software may object. Wait for a clear yes before building or running it.

If security software blocks the app, stop and tell the user what it said. Do not add exclusions, restore the file, disguise it or keep rebuilding until it passes. On a work computer, send them to their IT team.

## Rules for the app

- Read only. Never write to an agent's folder.
- Never open key, token, credential or sign-in files. In Claude Code's sessions folder, read only files named with digits and ending in .json.
- Make no network connections.
- Store only window positions and choices, in one folder of its own that the user can delete.
- Do not start with the computer unless the user asks for that.
- Run as a normal user, never as an administrator.

## Where sessions are

These formats are not documented and can change. Look at the field names on the user's computer first, without showing message text, and skip anything that does not fit instead of failing.

**Claude Code**, in the .claude folder of the user's home folder

- The sessions folder has one small JSON file per open session, with sessionId, pid, procStart, cwd, name, startedAt, status and statusUpdatedAt. Times are in milliseconds.
- Show a session only while its pid is alive. Compare the process start time with procStart, because process numbers are reused.
- A status of busy means working and waiting means it needs the user. Anything else is resting.
- For what a busy session is doing, find the transcript named after the sessionId inside the projects folder. Read backwards for the newest tool call that has no result yet.

**Codex**, in the .codex folder

- The sessions folder holds files whose names start with rollout, one JSON object per line. The first line's payload has the id, cwd and start time.
- Reading backwards, an event of task_complete or turn_aborted means resting, and task_started means working. A call with no matching output is what it is doing now.
- Show only files changed in the last two hours, and treat one that has been silent for half an hour as resting.

**Gemini CLI**, in the .gemini folder

- Inside tmp, each project has a chats folder with files whose names start with session. If the newest message is from the user, it is still working. If it is from Gemini, it has finished.

## Moods

| What is happening | How the critter behaves |
|---|---|
| Editing files | Typing |
| Running a command | Running on the spot |
| Reading or searching | Reading |
| Using the web | Looking through a telescope |
| Working with helper agents | Juggling |
| Working, with no open tool call | Thinking |
| Just finished | Cheers once, then rests |
| Needs the user | Waves, with its question in a bubble |
| Quiet for a while | Naps |

A new session that has not done anything yet has not finished anything, so it should not cheer.

## How it should feel

- One borderless, transparent, always-on-top window for each critter, so each can be dragged alone. Offer a way to move them all together.
- Never take keyboard focus. Stay out of the taskbar.
- Remember each critter's place, and bring back any that would be off the screen.
- Keep labels to one small line, with the full name on hover.
- Announce a finished or waiting session once, not on every check. Make sounds soft and easy to turn off.
- A right-click menu covers hiding names, sounds, size, which agents to show, and quit.
- When names are hidden, use nicknames and hide questions too, because a question can give the work away.
- Give characters expressive eyes, blinks, breathing and small habits of their own. That is what makes them feel alive.

## Keep it light

- Look for changes about once a second, and read only the end of long files. Skip files that have not changed.
- About ten frames a second is plenty. Draw each frame once and reuse it, and slow down when a critter is resting.
- Allow only one copy to run at a time.

## Check it before you call it done

1. Test with made-up session files for each agent and mood in a temporary folder, not only with real sessions.
2. Look at a picture of every mood at its real size.
3. Drag one critter and make sure that the others stay put.
4. Measure processor use with several busy critters and tell the user the number.
5. Say what you did not test. Then explain how to start it, quit it and delete it.
