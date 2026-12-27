# agent's hand

[简体中文](README.md) · [Skill](skills/skydive/SKILL.md) · [Source](skills/skydive/scripts/src) · [MIT license](LICENSE)

A Windows skill that lets Codex send one short desktop task at a time to Skydive. Codex checks the receipt and the actual result before choosing the next step.

> Use $skydive to open Calculator, multiply 123 by 456, report the display value, and only then close Calculator.

The expected value is **56,088**. A lost receipt can leave the action's outcome uncertain. The skill checks the original ticket before taking further action.

## Requirements

- Windows x64, 64-bit PowerShell, .NET Framework 4.8 and its SDK with x64 `TlbImp.exe`. Tested on Windows 11.
- The official desktop app with Codex and [Skydive](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) already configured. Dispatch requires the packaged Codex desktop process. The skill and its short receipt instructions are in Chinese.
- An interactive Windows account that can approve UAC under the same identity. The installation uses one fixed task and directory per machine.
- Python 3.9+ for the optional offline tests, with no external dependencies.

## Review and build

**Installation grants persistent permission to launch an elevated helper on demand.** Review [Setup.cs](skills/skydive/scripts/src/Setup.cs) and [Session.cs](skills/skydive/scripts/src/Session.cs) before approving it. The visible Windows task `Codex Skydive On Demand` has no automatic triggers. Its single action launches a fixed executable under `%ProgramFiles%\CodexSkydive` for the current signed-in account.

Run in a non-elevated PowerShell window. Building and testing do not submit desktop tasks.

```powershell
git clone https://github.com/SchallyHsu/agents-hand.git
Set-Location agents-hand
.\Build.ps1
.\Test.ps1
```

Keep `dist` private. Setup embeds the building user's Windows SID. Rebuild from a fresh checkout if needed. Keep the original installer for removal.

## Install

```powershell
.\Install.ps1 -WhatIf
.\Install.ps1
```

Verify the UAC prompt for the locally built `SkydiveSetup.exe`. The installer copies the skill to `$CODEX_HOME\skills\skydive` or `~\.codex\skills\skydive` and refuses to overwrite an existing installation. Canceling UAC leaves a local copy of the skill. Global preferences in `AGENTS.md` are unchanged.

Start a new Codex desktop conversation and try the Calculator example. To make Skydive your default, add a preference to your global instructions to use it for Windows GUI actions, verify each receipt and let Computer Use take over only unfinished work once Skydive has stopped.

## Feedback and limits

| Command | Behavior |
| --- | --- |
| `status` | Check readiness. An offline helper with `on_demand=true` is normal |
| `step` | Request one action with a completion or blocked report |
| `observe` | Request a brief, non-sensitive answer |
| `result ID` / `wait ID` | Look up or wait for an existing receipt |
| `stop` | Exit the helper until its next invocation |

The client uses Windows UI Automation to submit a prompt. It checks a new local task record in read-only mode against the request digest, time and submission identity. A matching `done` record with `feedback=reported_done` still needs an independent check. An empty title, missing answer or ambiguous receipt calls for inspection. Never blindly retry a consequential action.

The integration depends on desktop control names, task store schema 4 and title formatting. App updates may break it. Skydive can view and operate the desktop and uses account quota. Keep secrets out of prompts, titles, command lines and bug reports. Receipt metadata is protected for the current Windows account in `%LOCALAPPDATA%\CodexSkydive\receipts-v1`. Skydive keeps its own task history.

The helper exits after about 15 idle minutes. A session lasts at most eight hours. Exit from the tray to stop accepting work. To interrupt an action already in progress, use Skydive's own Stop control.

## Remove

After any active task finishes, run from this checkout under the same user.

```powershell
.\Uninstall.ps1 -WhatIf
.\Uninstall.ps1
```

The original setup requests UAC, verifies the installation, then removes the scheduled task and two protected programs. The script moves the skill outside the discovery directory and preserves local receipts and Skydive history.

## Credits

Adapted from [Wangnov/skydive-cli v0.3.1 for Windows](https://github.com/Wangnov/skydive-cli/tree/v0.3.1/windows). The upstream [MIT notice](LICENSE) is included. This community project is independent of OpenAI.
