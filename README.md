<div align="center">

<img src="docs/icon.png" width="96" alt="">

# Lights Out

**Go to bed. Your PC turns itself off when Claude Code and Codex are done.**

[![build](https://github.com/kuchydev/lights-out/actions/workflows/build.yml/badge.svg)](https://github.com/kuchydev/lights-out/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/kuchydev/lights-out)](https://github.com/kuchydev/lights-out/releases/latest)
[![license](https://img.shields.io/github/license/kuchydev/lights-out)](LICENSE)

[Download](https://github.com/kuchydev/lights-out/releases/latest/download/LightsOut.exe) · [На русском](README.ru.md)

<img src="docs/main-en.png" width="420" alt="The Lights Out window: two agents at work, one finished">

</div>

You send a huge prompt late at night and set `shutdown` for two hours, hoping that is enough. Lights Out replaces the guess: it knows when the agents have really finished.

## Features

- **Watches every session.** The PC stays on until the last one is done, background tasks included.
- **Shut down, hibernate or sleep.** Your choice.
- **Hard to trigger by accident.** A pause after the last reply, then a one-minute countdown you can cancel. If an agent goes back to work, the countdown stops by itself.
- **Time limit.** If an agent gets stuck, the PC still turns off, after 6 hours by default.
- **Test run.** Goes through everything except the shutdown.
- **One small file.** Nothing to install, no admin rights, no network access.

## Getting started

You need Windows 10 (version 1903 or later) or Windows 11.

1. Download [LightsOut.exe](https://github.com/kuchydev/lights-out/releases/latest/download/LightsOut.exe) and open it. The file is not signed, so Windows may warn you: choose **More info**, then **Run anyway**.
2. Press **Connect** next to the agents you use, then restart them.
3. Using Codex? Allow the new hooks, because Codex skips them until you do:
   - **Codex app:** open **Settings → Hooks** and trust every `lights-out-hook` entry.
   - **Terminal:** run `codex`, then type `/hooks`. This command does nothing useful in the app or in a chat.
4. Give the agent a short task. The line under its name should turn green: **connected and working**.

Every night after that: send your prompt, press **Good night**, go to sleep.

Try it once in the daytime with **Test run** ticked.

### No signals?

- **"allow hooks: Codex, Settings > Hooks"** means step 3 is not done yet.
- **"connected, waiting for the first task"** means no agent has reported anything yet. Start a task in Codex or Claude Code on this PC: an ordinary ChatGPT or Claude chat and cloud tasks send nothing.
- Still nothing after a task? Restart the agent, then [open an issue](https://github.com/kuchydev/lights-out/issues). Until the line is green, only the time limit will turn the PC off.

## Good to know

- **Let the agent work without asking.** If it stops for an approval, it waits until morning or until the time limit. Lights Out shows this in red.
- **Unsaved documents are lost** while "Close programs without asking to save" is on. With it off, a program with unsaved work can keep the PC running.
- **A dev server left running by Claude Code** counts as a background task. Press **skip** next to that session if you don't want to wait for it.
- **Only agents on this PC are seen.** Cloud sessions and ordinary chats are not, and they don't need your PC to be on.

## How it works

Claude Code and Codex can run a command when something happens in a session; both call this [hooks](https://code.claude.com/docs/en/hooks). **Connect** adds a tiny program to them, which writes the session's status to a text file. The app reads those files once a second.

| Event | Status |
| --- | --- |
| Prompt sent, tool finished | working |
| Approval requested | needs approval |
| Reply finished, background work left (Claude Code) | background task |
| Reply finished, interrupted, failed, session closed | finished |

| What | Where |
| --- | --- |
| Statuses and settings | `%LOCALAPPDATA%\LightsOut` |
| Claude Code hooks | `%USERPROFILE%\.claude\settings.json` |
| Codex hooks | `%USERPROFILE%\.codex\hooks.json` |

Only the status and the project folder path are saved, never your prompts or the replies. Before the first change, the original settings file is copied next to itself as `.lights-out.bak`.

## Uninstall

Press **Disconnect** for each agent, then delete `LightsOut.exe` and `%LOCALAPPDATA%\LightsOut`.

## Building

With the [.NET SDK](https://dotnet.microsoft.com/download) on Windows:

```powershell
dotnet build src/App/App.csproj -c Release
dotnet build tests/Tests.csproj -c Release
tests/bin/Release/net48/tests.exe src/Hook/bin/Release/net48/lights-out-hook.exe
```

The app is in `src/App/bin/Release/net48/LightsOut.exe`.

```
src/Core   session statuses, the decision to power off, editing the agents' settings
src/Hook   the program the agents call
src/App    the window
tests      tests without dependencies
```

## License

[MIT](LICENSE). Not affiliated with Anthropic or OpenAI.
