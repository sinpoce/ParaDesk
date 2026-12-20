# ParaDesk · User guide / 使用指南

[简体中文](#简体中文) · [Home / 主页](../README.md)

## Requirements

- Windows 10 1903+ or Windows 11, Pro / Enterprise / Education. Home does not support parallel desktops.
- Setup automatically selects the compatible build for x64 or Windows on Arm. Native ARM64 requires .NET Framework 4.8.1.

## Quick start

1. Run the downloaded installer, then open `ParaDesk.exe`.
2. Select a monitor and click **Start desktop**. Initial setup requires administrator approval. Restart Windows only if Diagnostics requests it. The desktop opens in a resizable window; to fill a monitor instead, set **Window mode** to full screen before starting.
3. Use **Reattach** to restore a hidden desktop. Window mode, scale and clipboard changes apply after detaching and reattaching; resolution changes apply live.

| Hotkey | Action |
| --- | --- |
| `Ctrl+Alt+D` | Show / hide desktop |
| `Ctrl+Alt+V` | Toggle view only |
| `Ctrl+Alt+R` | Start / stop recording |

Hotkeys can be changed in the app. Recording, screenshots and desktop profiles are also available.

## Before use

- Only one parallel desktop is supported. It shares your account and files and **provides no security isolation**.
- Clipboard sharing is on by default. Use **Input & sharing → Browser isolation** to create a separate browser profile.
- **Hide desktop** keeps applications running. **Close desktop** and **Exit** from the tray sign out the parallel desktop and end its applications. Save your work first. The CLI command `--quit` keeps the session running.
- Setup enables child sessions, the Remote Desktop listener and credential delegation, and may enable Remote Desktop firewall rules on private/domain networks. Diagnostics can undo these changes.
- Choose **Settings → Check for updates**. Download and installation start only after you select **Update now**. ParaDesk uses Cloudflare first and falls back to GitHub. The same [Windows installer](https://paradesk-updates.sinpoces.workers.dev/ParaDesk-Setup.exe) is available there.

## Sign-in problems

Check **Diagnostics** first. If Windows requires credentials, save the account and password under **Settings → Credentials**.

For a Microsoft account, use `MicrosoftAccount\email` and the account password, **not a Windows Hello PIN**. Changing the saved account requires entering its password again. Saved credentials are encrypted by Windows; saving them does not verify sign-in.

If sign-in still fails, export a diagnostic bundle and [open an issue](https://github.com/sinpoce/ParaDesk/issues). The bundle excludes saved credentials; review it before sharing.

## Command line

PowerShell examples:

```powershell
.\ParaDesk.exe --start --wait --json | Out-String
.\ParaDesk.exe --status --json | Out-String
.\ParaDesk.exe --detach | Out-String
.\ParaDesk.exe --help | Out-String
```

`--wait` waits for Windows sign-in, up to 100 seconds. Recording, screenshots and notifications are also supported; see `--help`.

## MCP and console client

Run `paradesk-cli.exe status --json` in the application folder for synchronous output and an exit code. Use `profiles --json` to list names before `start --profile "name" --wait`. Keep both executables together. The original `ParaDesk.exe --status` syntax still works.

Choose **Settings → MCP / CLI → Copy configuration** or run `paradesk-cli.exe mcp-config` to copy JSON for an MCP client. Merge the `paradesk` entry into the client's existing `mcpServers` object. For clients that use separate fields, set the command to the absolute path of `ParaDesk.exe` and the arguments to `["--mcp"]`. The client starts a local stdio process. No network listener or background installation is required.

This configuration allows session controls, notifications, screenshots and recording. Start the GUI first for control operations. Allow at least 120 seconds for requests that wait for Windows sign-in.

## Agent skill

The English, self-contained [paradesk-cli skill](../skills/paradesk-cli/SKILL.md) teaches an agent to locate ParaDesk, inspect its JSON status, manage the child session, and capture or record its window. It does not install a desktop automation controller: clicking, typing, and launching apps inside the child session require a separately configured agent running there.

### Install in Codex

From a source checkout or a release package that includes `skills`, copy the skill folder into your Codex skills directory (use your custom `CODEX_HOME` instead of `.codex` if configured):

```powershell
$skillRoot = Join-Path $env:USERPROFILE '.codex\skills'
New-Item -ItemType Directory -Force $skillRoot | Out-Null
Copy-Item -Recurse '.\skills\paradesk-cli' $skillRoot
```

Alternatively, download the single [SKILL.md](https://raw.githubusercontent.com/sinpoce/ParaDesk/main/skills/paradesk-cli/SKILL.md); no other skill files are required:

```powershell
$skillDir = Join-Path $env:USERPROFILE '.codex\skills\paradesk-cli'
New-Item -ItemType Directory -Force $skillDir | Out-Null
Invoke-WebRequest 'https://raw.githubusercontent.com/sinpoce/ParaDesk/main/skills/paradesk-cli/SKILL.md' -OutFile (Join-Path $skillDir 'SKILL.md')
```

Review an existing installation before replacing its files. For another agent with `SKILL.md` support, copy the same folder to that agent's documented skills directory. Reopen or refresh the agent's skill list if needed, then use:

> Use $paradesk-cli with ParaDesk.exe at C:\Tools\ParaDesk\ParaDesk.exe to check the child session status and record its window while I work.

Replace the example executable path with your own. Complete ParaDesk's initial setup first. The installer includes the skill in `skills/paradesk-cli`.

---

## 简体中文

在同一台电脑上打开第二个 Windows 桌面，键鼠独立，共用当前账户、软件和文件。

[下载](https://github.com/sinpoce/ParaDesk/releases/latest) · [更新记录](../RELEASE_NOTES.md)

### 主要功能

- **分身桌面**：支持全屏、可缩放窗口和画中画，可选择显示器、保存多套方案。
- **输入与共享**：仅查看模式、剪贴板策略和独立浏览器配置。
- **录屏与截图**：捕获窗口或显示器，支持暂停录制和自动分段。
- **自动化**：全局热键、命令行控制和桌面通知。
- **诊断与恢复**：环境检查、日志、诊断包导出和系统配置撤销。

### 系统要求

- Windows 10 1903+ 或 Windows 11，专业版、企业版或教育版；家庭版不支持分身桌面。
- 安装程序自动识别 x64 和 ARM64。原生 ARM64 需要 .NET Framework 4.8.1。

### 开始使用

1. 运行下载的安装程序，安装后打开 `ParaDesk.exe`。
2. 选择显示器，点 **启动桌面**。首次配置需要管理员授权；仅在诊断页提示需要时重启电脑。分身桌面默认以可缩放窗口打开；想铺满整块屏，可在启动前把 **窗口模式** 改为全屏。
3. 收起后可点 **重新接入** 恢复画面。窗口模式、缩放和剪贴板设置需收起后修改、重新接入生效；分辨率可即时修改。

| 热键 | 操作 |
| --- | --- |
| `Ctrl+Alt+D` | 显示 / 收起桌面 |
| `Ctrl+Alt+V` | 切换仅查看 |
| `Ctrl+Alt+R` | 开始 / 停止录制 |

热键可在软件中修改，另有录屏、截图和多方案功能。

### 使用须知

- 同时仅支持一个分身桌面。它与主桌面共用账户和文件，**不提供安全隔离**。
- 剪贴板默认共享；可在 **输入与共享 → 浏览器隔离** 创建独立浏览器配置。
- **收起** 保留分身桌面中的应用。**关闭桌面**或从托盘选择**退出程序**会注销分身桌面并结束其中的应用，操作前请保存工作。命令行 `--quit` 保留分身桌面。
- 首次配置会启用子会话、远程桌面监听器和凭据委派，必要时启用专用/域网络的远程桌面防火墙规则；可在诊断页撤销。
- 在 **设置** 中点击 **检查更新**。选择 **立即更新** 才会下载并安装，选择 **稍后** 会取消本次更新。检查更新和下载优先使用 Cloudflare，失败时自动切换到 GitHub。也可以[从镜像下载安装包](https://paradesk-updates.sinpoces.workers.dev/ParaDesk-Setup.exe)。

### 登录失败

先检查 **诊断**。若 Windows 要求凭据，可在 **设置 → 登录凭据** 保存账户和密码。

Microsoft 账户填写 `MicrosoftAccount\邮箱`，使用账户密码，**不要填写 Windows Hello PIN**。修改账户后需重新输入密码。凭据由 Windows 加密保存，保存成功不代表已通过登录验证。

仍无法登录时，可导出诊断包并[提交问题](https://github.com/sinpoce/ParaDesk/issues)。诊断包不包含保存的凭据，分享前请检查内容。

### 命令行和 MCP

在程序目录打开 PowerShell，保留同目录的 `ParaDesk.exe` 和 `paradesk-cli.exe`。控制台入口会等待结果并设置 `$LASTEXITCODE`，原有 `ParaDesk.exe --status` 等命令继续可用。

```powershell
.\paradesk-cli.exe profiles --json
.\paradesk-cli.exe status --json
.\paradesk-cli.exe start --wait --json
.\paradesk-cli.exe detach
.\paradesk-cli.exe help
```

在 **设置 → MCP / CLI** 点击“复制配置”，或运行 `.\paradesk-cli.exe mcp-config`。把输出中的 `paradesk` 项合并到客户端的 `mcpServers`，保留原有服务器。也可以把命令设为 `ParaDesk.exe` 的绝对路径，参数设为 `["--mcp"]`。客户端按需启动本地标准输入输出服务，无需开放端口。移动程序后需更新路径。

| MCP 工具 | 用法 |
| --- | --- |
| `paradesk_status`、`paradesk_profiles`、`paradesk_probe` | 查询状态、方案名或系统环境 |
| `paradesk_start`、`paradesk_detach`、`paradesk_show` | 启动或重新接入、收起、显示主窗口。启动可传 `profile` 和 `wait` |
| `paradesk_view_only`、`paradesk_topmost` | `action` 可用 `on`、`off` 或 `toggle` |
| `paradesk_record`、`paradesk_screenshot` | 录制支持 `start/stop/pause/resume`，开始时可传 `target` 为 `desktop` 或 `monitor`。截图保存到本机并返回路径 |
| `paradesk_notify` | 传入 `title` 或 `body`，可选 `level` 和 `sound` |
| `paradesk_close`、`paradesk_quit` | 必须传 `confirm: true`。前者注销桌面并结束其中的程序，后者结束录制并退出 ParaDesk，保留子会话 |

确认参数由客户端传入，不会额外弹窗。控制前请先运行主程序并完成首次配置。使用 `wait` 时 Windows 登录最多等待 100 秒，建议客户端超时设为 120 秒以上。

## Build / 构建

Requires .NET SDK 8.0 / 需要 .NET SDK 8.0：

```powershell
dotnet build src/ParaDesk.App/ParaDesk.App.csproj -c Release
.\selftest.ps1 -Release
.\publish.ps1 -Version 2.0.1 -SelfTest
```

The release workflow uses Inno Setup 7.1.1 with all eight languages. / 发布流程使用包含八种语言的 Inno Setup 7.1.1。

The only release asset is `dist/release/ParaDesk-<version>-Setup.exe`. GitHub Actions verifies its SHA-256 digest before publishing.

更新版本号和 `RELEASE_NOTES.md` 后推送到 `main`，两种架构测试通过后仅发布 `ParaDesk-<版本号>-Setup.exe`。发布前核对 SHA-256，已发布版本不会覆盖。
