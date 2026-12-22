# Critters

Your running AI agent sessions as little pixel critters on your desktop. They type while your agent types, nap when it is idle, and go "Hey!" when it finishes or needs you.

![Ten critters: typing, running, asking a question, thinking, reading, celebrating and napping](docs/demo.gif)

For Windows 10 and 11.

## Install it in Claude Code

```
/plugin install critters --marketplace Nivetha200111/critters
```

On an older Claude Code, use these two lines instead:

```
/plugin marketplace add Nivetha200111/critters
/plugin install critters@critters
```

Type them in a terminal session. The plugin then works in the desktop app's Code tab too.

Then ask Claude to "start the critters", or type `/critters:critters`. The first start builds the app on your own PC with the C# compiler that comes with Windows, so there is no program to download and nothing else to install.

## Make them yours

Ask Claude, for example:

- "Make my Codex critter a frog"
- "Give the critters a wizard hat"
- "Add a critter for the agent I use"

Claude makes your own copy of the source in `.critters\source` in your user folder, changes it there, tests it and swaps the critters. Plugin updates leave your copy alone. To go back to the original, rename or delete that `source` folder and start the critters again.

## Use them

- **Move:** drag one, or Shift+drag to move them all.
- **Open:** click a Claude or Codex critter to open its session in the desktop app.
- **Right-click:** hide names, hide nappers, sounds, which agents to show, size, line up again, quit.
- **Hide names:** swaps session names for nicknames that hint at the topic, such as Penny for pricing, and hides the questions too. Good for sharing your screen.

They do not start with Windows. To make them, put a shortcut to `.critters\Critters.exe` in the folder that `shell:startup` opens.

## Who shows up

| Agent | What it can tell |
|---|---|
| Claude Code, in the terminal or the desktop app | What it is doing, when it is done, when it needs you |
| Codex, also inside T3 Code | What it is doing, when it is done |
| Gemini CLI | Working or done |
| Antigravity, also inside T3 Code | Active or not |
| Grok Bot | Working, done, when it asks something |
| Docker Sandboxes (`sbx`), Harbor task boxes, and containers with "sandbox" in their name | Busy or not |

None of these agents promise to keep their files the way they are, so an update to one can make its critter vanish or guess wrong until this is updated too.

## Privacy

Critters reads the agents' own files on your PC and asks the local Docker, if you have it. It makes no internet connections and never writes to an agent's files. Its own settings and any error note stay in `.critters` in your user folder.

## Without Claude

```powershell
powershell -ExecutionPolicy Bypass -File .\critters.ps1 start
```

The other words are `stop`, `status`, `customize` and `test`. `test` needs Python 3: it shows the app made-up sessions from every agent and checks each mood, question and nickname.

To remove everything, run `stop`, uninstall the plugin and delete the `.critters` folder.

## Similar projects

[AgentPet](https://github.com/ntd4996/agentpet), [PawPause](https://github.com/angziii/PawPause), [claude-buddy](https://github.com/stdAri/claude-buddy) and [Claude Pet](https://github.com/IMMINJU/claude-pet).

## Licence

[MIT](LICENSE). This is an unofficial hobby project, not made or endorsed by Anthropic, OpenAI, Google, xAI or Docker. Their product names belong to them.
