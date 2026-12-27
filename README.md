# agent's hand

[English](README.en.md) · [Skill 定义](skills/skydive/SKILL.md) · [源码](skills/skydive/scripts/src) · [MIT](LICENSE)

让 Windows 版 Codex 把桌面操作拆成短指令，交给 Skydive 逐步执行。每做完一步，Codex 读取回执、核对结果，再决定下一步。需要用户确认时停下，Skydive 无法完成时可以由 Computer Use 接手。

这是一个独立社区项目，使用本机已设置好的 Skydive。仓库只发布源码。

## 一句话试用

安装后，在 Codex 桌面版新对话里试试这个任务。

> 用 $skydive 打开计算器，计算 123 × 456，收到结果后再关闭计算器。

| 步骤 | 发给 Skydive 的任务 | Codex 的检查 |
| --- | --- | --- |
| 1 · 打开 | 打开 Windows 计算器 | 核实窗口出现 |
| 2 · 读数 | 输入算式，返回显示值，保持窗口打开 | 收到 `完成+56,088` 后核算结果 |
| 3 · 关闭 | 只关闭刚刚使用的计算器 | 核实窗口消失 |

如果第三步的回执迟到，Codex 会先按原编号查结果。重复提交同一个操作可能关掉别的窗口。

## 安装前

- Windows x64、64 位 PowerShell、.NET Framework 4.8 和 4.8 SDK。构建会用到 SDK 的 x64 `TlbImp.exe`。已在 Windows 11 上测试。
- 已安装官方 Windows 桌面应用，能在同一账户下使用 Codex 和 [Skydive](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows)。先由本人完成 Skydive 引导和权限设置。派发会检查官方桌面版 Codex 的进程来源。
- 当前 Windows 用户能以同一账户确认 UAC。任务只在该账户的交互式登录会话中运行。安装目录与任务名固定，每台机器只能安装一份。
- 离线测试额外需要 Python 3.9+，只用标准库。

> **权限说明**　安装会在 `%ProgramFiles%\CodexSkydive` 放置两个本地程序，并注册可见的高权限计划任务 `Codex Skydive On Demand`。它没有登录或定时触发器，只启动固定助手。该授权在重启后保留，直到卸载。请先阅读 [安装程序](skills/skydive/scripts/src/Setup.cs) 和 [会话助手](skills/skydive/scripts/src/Session.cs)，确认接受后再安装。

## 从源码构建

在普通权限的 PowerShell 中运行以下命令。构建和离线测试不会派发真实桌面任务。

```powershell
git clone https://github.com/SchallyHsu/agents-hand.git
Set-Location agents-hand
.\Build.ps1
.\Test.ps1
```

构建会将当前账户的 Windows SID 嵌入本地安装程序。请勿发布 `dist`，也不要在其他账户复用这份安装程序。构建会拒绝覆盖旧产物，重建请用新目录。

先用 `-WhatIf` 查看安装位置。确认后运行安装命令，核对 UAC 窗口显示的是本地构建的 `SkydiveSetup.exe`。

```powershell
.\Install.ps1 -WhatIf
.\Install.ps1
```

安装脚本将 Skill 放到 `$CODEX_HOME\skills\skydive`，未设置时使用 `~\.codex\skills\skydive`。不会改写全局 `AGENTS.md` 或覆盖同名 Skill。若取消安装，先检查目标目录中留下的本次构建副本。保留原始安装程序和配套校验文件，卸载需要它们。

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

卸载会请求一次 UAC，核验并移除这份安装对应的计划任务和两个受保护的程序。Skill 会移出发现目录并留作备份。个人回执和 Skydive 历史保留。

## 致谢

基于 [Wangnov/skydive-cli v0.3.1](https://github.com/Wangnov/skydive-cli/tree/v0.3.1/windows) 的 Windows 源码改造，保留上游 [MIT 许可及版权声明](LICENSE)。本项目增加了 Codex Skill、按需会话、逐步反馈与离线测试。与 OpenAI 无官方隶属关系。
