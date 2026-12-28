# agent's hand

[English](README.en.md) · [Codex Skill](skills/skydive/SKILL.md) · [Antigravity Skill](antigravity/skydive/SKILL.md) · [源码](skills/skydive/scripts/src) · [MIT](LICENSE)

让 Windows 版 **Codex、Google Antigravity 桌面版和 agy CLI** 把桌面操作拆成短指令，交给 Skydive 逐步执行。每个助手根据上一步的回执核对实际结果，再决定下一步。遇到需要用户确认的操作时停下。

这是一个独立社区项目，使用本机已设置好的 Skydive。仓库只发布源码。默认构建仅允许 Codex 派发。**同时支持 Antigravity 请用 `.\Build.ps1 -WithAntigravity`。**

## 一句话试用

安装后，在新对话里用 Codex 的 `$skydive` 或 Antigravity 的 `/skydive` 试试这个任务。

> 用 $skydive 打开计算器，计算 123 × 456，收到结果后再关闭计算器。

| 步骤 | 发给 Skydive 的任务 | 调用方的检查 |
| --- | --- | --- |
| 1 · 打开 | 打开 Windows 计算器 | 核实窗口出现 |
| 2 · 读数 | 输入算式，返回显示值，保持窗口打开 | 收到 `完成+56,088` 后核算结果 |
| 3 · 关闭 | 只关闭刚刚使用的计算器 | 核实窗口消失 |

如果第三步的回执迟到，先按原编号查结果。重复提交同一个操作可能关掉别的窗口。

## 安装前

- Windows x64、64 位 PowerShell、.NET Framework 4.8 和 4.8 SDK。构建会用到 SDK 的 x64 `TlbImp.exe`。已在 Windows 11 上测试。
- 已安装官方 Windows 桌面应用，先由本人完成 [Skydive](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) 引导和权限设置。Antigravity 也要使用这份本地 Skydive。
- 当前 Windows 用户能以同一账户确认 UAC。任务只在该账户的交互式登录会话中运行。安装目录与任务名固定，每台机器只能安装一份。
- 离线测试额外需要 Python 3.9+，只用标准库。

> **权限说明**　安装会在 `%ProgramFiles%\CodexSkydive` 放置两个本地程序，并注册可见的高权限计划任务 `Codex Skydive On Demand`。它没有登录或定时触发器，只启动固定助手。该授权在重启后保留，直到卸载。请先阅读 [安装程序](skills/skydive/scripts/src/Setup.cs) 和 [会话助手](skills/skydive/scripts/src/Session.cs)，确认接受后再安装。

## 从源码构建

在普通权限的 PowerShell 中运行以下命令。构建和离线测试不会派发真实桌面任务。

```powershell
git clone https://github.com/SchallyHsu/agents-hand.git
Set-Location agents-hand
.\Build.ps1 -WithAntigravity
.\Test.ps1
```

仅使用 Codex 时，把上面的构建命令换为 `.\Build.ps1`。两种方式只选一种。构建会将当前账户的 Windows SID 嵌入本地安装程序。请勿发布 `dist`，也不要在其他账户复用这份安装程序。重建请用新目录。

先用 `-WhatIf` 查看安装位置。确认后运行安装命令，核对 UAC 窗口显示的是本地构建的 `SkydiveSetup.exe`。

```powershell
.\Install.ps1 -WhatIf
.\Install.ps1
```

安装脚本将 Codex Skill 放到 `$CODEX_HOME\skills\skydive`，未设置时使用 `~\.codex\skills\skydive`。双端版还将 Antigravity Skill 和启动器放到 `~\.gemini\config\skills\skydive`。两端共用一套受保护的客户端、按需助手、回执和派发锁。脚本不会改写全局偏好或覆盖同名 Skill。若取消安装，先检查目标目录中留下的本次构建副本。保留原始安装程序和配套校验文件，卸载需要它们。

### 从旧版升级

先在新目录完成构建和离线测试，等桌面任务结束后用旧项目的 `.\Uninstall.ps1` 移除旧版，再从新目录运行 `.\Install.ps1`。这两次变更分别需要 Windows 确认。只复制 Skill 无法更新受保护的客户端与配套助手。要撤销 Antigravity 的派发权限，请按同样流程换回仅含 Codex 的构建。

## 在 Antigravity 中验证

在 Antigravity 桌面版或 `agy` 的新会话里，让助手从它的普通权限终端检查状态。

```powershell
$sd = Join-Path $env:USERPROFILE '.gemini\config\skills\skydive\scripts\sd.exe'
& $sd status
```

| 字段 | 双端版的预期值 |
| --- | --- |
| `antigravity_enabled` | `true`，代表安装的程序支持 Antigravity |
| `caller` | `antigravity-desktop` 或 `antigravity-cli` |
| `caller_allowed` | `true`。此时 `codex=false` 属正常情况 |
| `state` | `ready`，或 `offline` 且 `on_demand=true` |

独立 PowerShell 可以查询状态，但没有派发权限。双端版检查同一 Windows 用户、会话、程序路径与 Google 签名。桌面版还检查产品名称。支持 `%LOCALAPPDATA%\Programs\antigravity\Antigravity.exe` 和 `%LOCALAPPDATA%\agy\bin\agy.exe`。独立语言服务器和旧版 Antigravity IDE 不作为可信入口。详见 [Caller.cs](skills/skydive/scripts/src/Caller.cs)。

首次试用可以要求 `/skydive 不操作桌面，心算 37 加 48，返回数字`。收到的 `detail` 应为 85，`dispatch_caller` 标明发起任务的宿主。实际调用会消耗 Skydive 额度。此集成不会改变 Google 的账号、地区或服务可用性。

## 运行与反馈

如果希望 Codex 默认使用 Skydive，可以把这段偏好加入自己的 Codex 全局指令。

> Windows 图形界面操作优先用 $skydive。每次只发一个短目标，等待反馈并核对结果后再继续。若任务已停止且未完成，可用 Computer Use 接手剩余步骤。如遇确认提示、用户叫停或提交结果不明，先停下核实。

| 命令 | 用途 |
| --- | --- |
| `status` | 只查状态。`offline` 且 `on_demand=true` 表示待命 |
| `step` | 一个动作，要求回报完成或受阻 |
| `observe` | 返回下一步需要的非敏感短答案 |
| `result ID` / `wait ID` | 复查或等待原任务，不重复发送 |
| `stop` | 退出助手。下一次主动调用可再次启动 |

客户端通过 Windows UI Automation 提交指令，只读查询 Skydive 的本地任务记录。发出后按新记录、指令摘要、时间和提交编号核对。只有 `done`、`request_matched=true`、`feedback=reported_done` 同时成立，才有匹配的完成反馈。实际效果仍需独立检查。标题为空、数值缺失或回执含糊时，请保留编号并核对现场。

## 隐私与限制

- Skydive 可以看到和操作桌面，实际任务消耗账户额度。请勿把凭据、验证码或私人数据放进指令、回执标题或问题报告。完整命令行可能对本机其他进程可见。
- 匹配凭据保存在 `%LOCALAPPDATA%\CodexSkydive\receipts-v1`，由 Windows 当前用户数据保护机制保护。Skydive 另有自己的任务历史。
- 依赖官方客户端的控件名称、本地任务库结构版本 4 和中文标题反馈格式。客户端更新可能使集成失效。若有草稿、用户暂停、锁屏或控件状态不明，优先保留现场。
- 助手空闲约 15 分钟后退出，单次进程上限 8 小时。可右键托盘退出助手。要中止已提交的操作，请用 Skydive 自己的停止按钮。

## 卸载

等当前任务结束，在原项目目录中使用普通权限 PowerShell 运行卸载脚本。

```powershell
.\Uninstall.ps1 -WhatIf
.\Uninstall.ps1
```

卸载会请求一次 UAC，核验并移除这份安装对应的计划任务和两个受保护的程序。Codex Skill 和安装标记匹配的 Antigravity Skill 会移出发现目录并留作备份。个人回执和 Skydive 历史保留。

## 致谢

基于 [Wangnov/skydive-cli v0.3.1](https://github.com/Wangnov/skydive-cli/tree/v0.3.1/windows) 的 Windows 源码改造，保留上游 [MIT 许可及版权声明](LICENSE)。本项目增加了两套 Skill、按需会话、逐步反馈与离线测试。与 OpenAI、Google 无官方隶属关系。
