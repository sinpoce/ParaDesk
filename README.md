# ParaDesk

A second Windows desktop with independent mouse and keyboard input, sharing your existing account, applications and files.

Give your agent a dedicated workspace. Let it operate browsers, interact with applications and complete tasks on a separate desktop while you continue working without interruption.

**[Download for Windows](https://github.com/sinpoce/ParaDesk/releases/latest)** · [简体中文](#简体中文) · [User guide](docs/guide.md) · [Releases](https://github.com/sinpoce/ParaDesk/releases)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/desktop.png">
  <img src="docs/images/desktop-light.png" alt="ParaDesk showing the main desktop on Monitor 1 and a second desktop running on Monitor 2" width="100%">
</picture>

## Features

- **Independent Desktop** — Run a second Windows desktop with its own mouse and keyboard input. Supports fullscreen, resizable windows and picture-in-picture.
- **Dedicated Agent Workspace** — Run desktop agents in a separate workspace without interfering with your mouse, keyboard or active windows.
- **[CLI](docs/guide.md#command-line)** — Manage desktop sessions, capture screenshots and control recordings directly from the command line.
- **[MCP](docs/guide.md#mcp-and-console-client)** — Connect compatible clients to manage desktops, switch profiles, take screenshots and control recordings.
- **Recording & Screenshots** — Capture windows or monitors with configurable quality, frame rate and audio.
- **Multi-language Support** — Eight languages with automatic system language detection.

## Get started

ParaDesk supports Windows 10 (1903+) and Windows 11 in Pro, Enterprise and Education editions. Windows Home lacks the child session feature that ParaDesk uses.

1. Run the downloaded installer. It selects the right build for x64 or ARM64.
2. Choose a monitor and click **Start desktop**. Approve the one-time system setup when Windows prompts you.
3. To change the language, start ParaDesk at sign-in or check for updates, open **Settings**.

ParaDesk supports one parallel desktop at a time. Both desktops share your account permissions, so use the second desktop only for apps you trust.

---

## 简体中文

启动第二个独立的 Windows 桌面，拥有独立的鼠标和键盘输入，共享当前账户、应用与文件。

为智能体提供独立的工作空间。让智能体在分身桌面中操作浏览器、使用应用程序、执行自动化任务，而你可以继续在主桌面工作，互不干扰。

**[下载 Windows 安装包](https://github.com/sinpoce/ParaDesk/releases/latest)** · [使用指南](docs/guide.md#简体中文) · [更新记录](https://github.com/sinpoce/ParaDesk/releases)

### 主要功能

- **独立桌面** — 独立的鼠标与键盘输入，支持全屏、可缩放窗口和画中画模式。
- **智能体工作空间** — 让桌面智能体在独立空间中运行，无需占用你的鼠标、键盘或当前操作窗口。
- **[CLI 命令行](docs/guide.md#命令行和-mcp)** — 通过命令行管理桌面会话、截图与录制，方便集成自动化脚本。
- **[MCP 支持](docs/guide.md#命令行和-mcp)** — 连接兼容的客户端，管理桌面、切换方案、截图及控制录制。
- **录屏与截图** — 支持捕获窗口或显示器，自定义画质、帧率和音频。
- **多语言支持** — 支持八种语言，自动识别系统语言。

### 快速开始

支持 Windows 10（1903 及以上）和 Windows 11 的专业版、企业版、教育版。家庭版缺少分身桌面所需的子会话功能。

1. 运行下载的安装程序，它会自动识别 x64 或 ARM64。
2. 选择显示器，点击 **启动桌面**，按 Windows 提示授权完成首次配置。
3. 在 **设置** 中切换语言、开启开机自启或检查更新。

同一时间只能运行一个分身桌面。两个桌面共用账户权限，请只运行你信任的应用。

Free for personal and other noncommercial use. Commercial use, modification and redistribution are not permitted.

个人及其他非商业用途可免费使用，禁止商用、修改和再分发。

[PolyForm Strict License 1.0.0](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.txt) · [Flag icons](src/ParaDesk.App/Assets/Flags/LICENSE.txt)
