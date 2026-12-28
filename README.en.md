# agent's hand

[简体中文](README.md) · [Codex skill](skills/skydive/SKILL.md) · [Antigravity skill](antigravity/skydive/SKILL.md) · [Source](skills/skydive/scripts/src) · [MIT license](LICENSE)

Send one short desktop task at a time to Skydive from **Codex, Google Antigravity Desktop or the agy CLI** on Windows. Each agent checks the receipt and the actual result before choosing the next step. Codex is enabled by default. Build with `-WithAntigravity` to allow both hosts.

> Use $skydive to open Calculator, multiply 123 by 456, report the display value, and only then close Calculator.

The expected value is **56,088**. A lost receipt can leave the action's outcome uncertain. The skill checks the original ticket before taking further action.

## Requirements

- Windows x64, 64-bit PowerShell, .NET Framework 4.8 and its SDK with x64 `TlbImp.exe`. Tested on Windows 11.
- Set up [Skydive](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) in the official Windows desktop app first. Both hosts use the same local Skydive installation. The skills and receipt instructions are in Chinese.
- An interactive Windows account that can approve UAC under the same identity. The installation uses one fixed task and directory per machine.
- Python 3.9+ for the optional offline tests, with no external dependencies.

## Review and build

**Installation grants persistent permission to launch an elevated helper on demand.** Review [Setup.cs](skills/skydive/scripts/src/Setup.cs) and [Session.cs](skills/skydive/scripts/src/Session.cs) before approving it. The visible Windows task `Codex Skydive On Demand` has no automatic triggers. Its single action launches a fixed executable under `%ProgramFiles%\CodexSkydive` for the current signed-in account.

Run in a non-elevated PowerShell window. Building and testing do not submit desktop tasks.

```powershell
git clone https://github.com/SchallyHsu/agents-hand.git
Set-Location agents-hand
.\Build.ps1 -WithAntigravity
.\Test.ps1
```

For Codex alone, use `.\Build.ps1` in place of the build command above. Choose one build per checkout. Keep `dist` private. Setup embeds the building user's Windows SID. Keep the original installer for removal.

## Install

```powershell
.\Install.ps1 -WhatIf
.\Install.ps1
```

Verify the UAC prompt for the locally built `SkydiveSetup.exe`. The installer copies the Codex skill to `$CODEX_HOME\skills\skydive` or `~\.codex\skills\skydive`. The dual build also installs the Antigravity skill and launcher in `~\.gemini\config\skills\skydive`. Both use one protected client, helper, receipt store and dispatch lock. Existing skills and global preferences are left intact. Canceling UAC leaves a local copy of the Codex skill.

Start a new Codex desktop conversation and try the Calculator example. To make Skydive your default, add a preference to your global instructions to use it for Windows GUI actions, verify each receipt and let Computer Use take over only unfinished work once Skydive has stopped.

### Upgrade an existing installation

Build and test in a fresh checkout first. Finish any active tasks, run the original checkout's `.\Uninstall.ps1`, then run `.\Install.ps1` in the new checkout. Each change requires Windows approval. The protected client and helper must be updated together. Follow the same process with a Codex-only build to revoke Antigravity dispatch.

## Verify Antigravity

In a new Antigravity Desktop or `agy` conversation, ask the agent to run this check from its normal terminal.

```powershell
$sd = Join-Path $env:USERPROFILE '.gemini\config\skills\skydive\scripts\sd.exe'
& $sd status
```

Expect `antigravity_enabled=true`, `caller_allowed=true`, and a `caller` of `antigravity-desktop` or `antigravity-cli`. The field `codex=false` is normal here. A standalone shell can query status but cannot dispatch.

The [host check](skills/skydive/scripts/src/Caller.cs) requires the same Windows user and session, a Google signature and a supported executable path. The desktop product name is checked too. Supported locations are `%LOCALAPPDATA%\Programs\antigravity\Antigravity.exe` and `%LOCALAPPDATA%\agy\bin\agy.exe`. A standalone language server or the legacy Antigravity IDE does not qualify.

Try `/skydive Return 37 plus 48 as a number without operating the desktop`. Check for 85 in `detail` and the originating host in `dispatch_caller`. Live requests consume Skydive quota. Google service and account availability remain separate requirements.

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

The original setup requests UAC, verifies the installation, then removes the scheduled task and two protected programs. The script backs up the Codex skill and any Antigravity skill with a matching installation marker. Local receipts and Skydive history are preserved.

## Credits

Adapted from [Wangnov/skydive-cli v0.3.1 for Windows](https://github.com/Wangnov/skydive-cli/tree/v0.3.1/windows). The upstream [MIT notice](LICENSE) is included. This community project is independent of OpenAI and Google.
