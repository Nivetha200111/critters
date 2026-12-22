# Critters

Your running AI agent sessions as tiny enchanted castle objects on your desktop: a candlestick, a teapot, a chipped teacup, a feather duster and friends. They write while your agent writes, nap when it is idle, and go "Hey!" when it finishes or needs you. A mantel clock shows how much of your usage is gone.

![Ten critters: writing, running, asking a question, thinking, showing usage, celebrating and napping](docs/demo.gif)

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
- "Add a grandfather clock"
- "Add a critter for the agent I use"

Claude makes your own copy of the source in `.critters\source` in your user folder, changes it there, tests it and swaps the critters. Plugin updates leave your copy alone. To go back to the original, rename or delete that `source` folder and start the critters again.

## Use them

- **Move:** drag one, or Shift+drag to move them all.
- **Open:** click a Claude or Codex critter to open its session in the desktop app.
- **Colour:** each agent has its own. Claude is gold, Codex violet, Gemini blue, Antigravity green, Grok Bot grey, and Docker is always the blue wardrobe.
- **Right-click:** hide names, hide nappers, sounds, which agents to show, size, line up again, quit.
- **Hide names:** swaps session names for nicknames that hint at the topic, such as Penny for pricing, and hides the questions too. Good for sharing your screen.

They do not start with Windows. To make them, put a shortcut to `.critters\Critters.exe` in the folder that `shell:startup` opens.

## The usage clock

The ring around its face fills up with whichever limit is closest to running out: green, then gold from 75%, then red from 90%. The two bars below are your weekly limits, Claude on top and Codex underneath. Point at the clock for every limit, when it resets and how old the reading is. It speaks up once when a limit passes 90%. To hide it, right-click and untick Usage.

Codex writes its limits into its own session files. For Claude, this plugin passes on the numbers Claude Code already has after each reply. If there are none, the clock runs Claude Code's own `/usage` command, at most once an hour and only if you have used Claude since. That uses no tokens. Limits show up only for subscription plans.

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

Critters reads the agents' own files on your PC and asks the local Docker, if you have it. It never writes to an agent's files and makes no internet connections itself. The one thing that goes online on its behalf is Claude Code, when the clock asks it for `/usage`. Its settings, the usage percentages and any error note stay in `.critters` in your user folder.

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
