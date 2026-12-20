using System;

namespace ParaDesk.Core
{
    internal static partial class L
    {
        static partial void AddMainWindow(Action<string, string> Add)
        {
            Add("录制与截图", "Recording & screenshots");
            Add("系统 {0} (build {1})　子会话 {2}　监听器 {3}　架构 {4}",
                "{0} (build {1})　Child sessions {2}　Listener {3}　Architecture {4}");
            Add("{0}（在 {1} 上模拟运行，建议改用 arm64 版）", "{0} (emulated on {1}; the arm64 build runs natively)");
            Add("知道了", "Got it");
            Add("来自分身桌面的提醒", "Notice from the parallel desktop");
            Add("。热键 {0}", ". Hotkey: {0}");

            Add("分身桌面里", "Inside the parallel desktop");
            Add("登录后自动运行", "Run after sign-in");
            Add("工作目录（留空为用户主目录）", "Working folder (blank = your user folder)");
            Add("选择工作目录", "Choose working folder");
            Add("选择登录后自动运行的工作目录", "Choose the working folder for Run after sign-in");
            Add("工作目录不存在", "Working folder not found");
            Add("未能注册分身桌面里的守护程序", "Couldn't register the helper inside the parallel desktop");
            Add("登录后自动运行和保持唤醒都靠它执行，没注册时不会生效。详见日志。",
                "Run after sign-in and Keep awake both rely on it and won't work without it. See the log.");
            Add("保持唤醒", "Keep awake");
            Add("分身桌面的声音", "Parallel desktop sound");
            Add("下次启动或重新接入时生效", "Takes effect the next time you start or reattach");
            Add("在本机播放", "Play on this PC");
            Add("静音", "Mute");
            Add("留在分身桌面", "Keep in the parallel desktop");

            Add("截取分身桌面窗口；没开分身桌面时截取方案所在的显示器",
                "Captures the parallel desktop window; if it isn't open, captures the profile's monitor");
            Add("{0} FPS（延时）", "{0} FPS (time-lapse)");
            Add("随分身桌面自动录制", "Record along with the parallel desktop");
            Add("自动分段", "Split into segments");
            Add("不分段", "Don't split");
            Add("每 {0} 分钟", "Every {0} minutes");
            Add("正在截图…", "Taking screenshot…");
            Add("打开文件", "Open file");
            Add("打开所在文件夹", "Show in folder");
            Add("无法打开文件夹：", "Couldn't open the folder: ");
            Add("文件已不存在：", "The file no longer exists: ");
            Add("无法打开该文件：", "Couldn't open the file: ");
            Add("暂停 / 继续录制", "Pause / resume recording");
            Add("收起分身桌面", "Hide the parallel desktop");
            Add("把剪贴板发送到分身桌面", "Send clipboard to the parallel desktop");
            Add("从分身桌面取回剪贴板", "Fetch clipboard from the parallel desktop");
            Add("热键冲突，未保存", "Hotkey conflict — not saved");
            Add("{0} 与「{1}」冲突：两个动作不能共用一个组合。请换一个，或先清除那一项。",
                "{0} conflicts with \"{1}\": two actions can't share a combination. Pick another, or clear that one first.");
            Add("以下热键没注册上，组合可能已被其它程序占用，请换一个：{0}",
                "These hotkeys couldn't be registered — another program may be using the combination. Please pick another: {0}");
            Add("有热键占用了保留的组合键", "Some hotkeys use reserved combinations");
            Add("以下热键占用了系统或常用程序在用的组合键：{0}",
                "These hotkeys use combinations that Windows or common programs rely on: {0}");
            Add("启动", "Startup");
            Add("启动时最小化到托盘", "Start minimized to the tray");
            Add("程序启动后自动开启分身桌面", "Open the parallel desktop when the app starts");
            Add("软件更新", "Software update");
            Add("立即更新", "Update now");
            Add("稍后", "Later");
            Add("安装包暂不可用", "Installer unavailable");
            Add("下载进度", "Download progress");
            Add("正在下载更新… {0}%", "Downloading update… {0}%");
            Add("正在校验更新…", "Verifying update…");
            Add("正在安装更新…", "Installing update…");
            Add("更新完成，当前版本 {0}", "Update complete. You’re now on version {0}.");
            Add("下载完成，等待桌面、录制或其他任务结束…", "Downloaded. Waiting for desktop sessions, recordings or other tasks to finish…");
            Add("更新失败，请重试", "Update failed. Try again.");
            Add("画面意外断开时自动重新接入", "Reattach automatically if the view drops");
            Add("关闭桌面前确认", "Confirm before closing the desktop");
            Add("关机时自动注销分身桌面", "Sign out the parallel desktop at shutdown");

            Add("复制失败", "Copy failed");

            Add("重新检查", "Check again");
            Add("通常一两秒即可完成。", "This usually takes a second or two.");
            Add("环境检查失败", "Environment check failed");
            Add("详见日志。", "See the log.");
            Add("导出诊断包", "Export diagnostic bundle");
            Add("正在生成…", "Creating…");
            Add("正在生成诊断包…", "Creating the diagnostic bundle…");
            Add("正在收集日志与环境信息。", "Collecting logs and environment info.");
            Add("生成诊断包失败", "Couldn't create the diagnostic bundle");
            Add("已生成诊断包", "Diagnostic bundle created");
            Add("系统配置", "System setup");
            Add("撤销系统配置", "Undo system setup");
            Add("撤销配置…", "Undo setup…");
            Add("将撤销 ParaDesk 对系统所做的配置：", "This undoes the changes ParaDesk made to the system:");
            Add("关闭 Windows 的子会话功能", "Turn off Windows child sessions");
            Add("关闭 Windows 的子会话功能（第一次配置前就已开启的保持不变）",
                "Turn off Windows child sessions (left on if they were already on before the first setup)");
            Add("按第一次配置前记录的原值，恢复远程桌面监听器、防火墙规则、免密登录的凭据委派、「始终提示输入密码」和 TermService 启动类型",
                "Restore the Remote Desktop listener, firewall rules, credential delegation for password-free sign-in, “Always prompt for password” and the TermService startup type to the values recorded before the first setup");
            Add("如果没有第一次配置前的记录（例如由旧版本配置过），远程桌面监听器、防火墙规则、「始终提示输入密码」和 TermService 启动类型的原值无从得知，将保持不变，只删除 ParaDesk 写入的凭据委派条目；不需要远程桌面的话，可以在 Windows「设置 → 系统 → 远程桌面」里关闭。",
                "If there's no record from before the first setup (for example, an older version did the setup), the original Remote Desktop listener, firewall rules, “Always prompt for password” and TermService startup type are unknown and stay as they are; only the credential delegation entries ParaDesk wrote are removed. If you don't need Remote Desktop, turn it off in Windows Settings → System → Remote Desktop.");
            Add("移除分身桌面里的守护程序启动项", "Remove the startup entry of the helper inside the parallel desktop");
            Add("需要一次管理员授权。之后若还要使用分身桌面，需要重新配置并重启电脑。",
                "This needs administrator approval once. To use the parallel desktop again afterwards, you'll have to set it up again and restart the PC.");
            Add("分身桌面正在运行，建议先关闭它，里面的程序会随配置撤销而无法继续使用。",
                "The parallel desktop is running. Close it first — programs inside won't keep working once setup is undone.");
            Add("确定撤销吗？", "Undo now?");
            Add("正在撤销…", "Undoing…");
            Add("撤销配置未完成，详见日志：", "Undo didn't finish. See the log: ");
            Add("撤销配置完成", "Undo complete");
            Add("已撤销 ParaDesk 对系统所做的配置。", "ParaDesk's changes to the system have been undone.");
            Add("已撤销配置，重启电脑后完全生效。", "Setup has been undone; restart the PC for it to take full effect.");
            Add("系统配置或撤销正在进行中，请等它完成后再试。",
                "System setup or undo is already in progress. Wait for it to finish, then try again.");
            Add("打开日志查看器失败：", "Couldn't open the log viewer: ");
            Add("日志文件在：", "The log file is at:");

            Add("检查更新", "Check for updates");
            Add("打开下载页", "Open download page");
            Add("正在检查…", "Checking…");
            Add("检查更新失败", "Couldn't check for updates");
            Add("发现新版本 {0}", "Version {0} is available");
            Add("当前版本 {0}。点「打开下载页」前往 GitHub 下载。",
                "You have {0}. Click Open download page to get it from GitHub.");
            Add("已是最新版本", "You're up to date");
            Add("当前版本 {0}，GitHub 上最新发布为 {1}。", "You have {0}; the latest release on GitHub is {1}.");
            Add("无法打开浏览器，请手动访问：", "Couldn't open the browser. Please visit:");
            Add("不接收你的键鼠操作；程序注入不受影响", "Blocks your input; automated input still works");
            Add("收起后可修改，重新接入生效", "Detach to edit; applies when you reattach.");
            Add("为分身桌面创建独立的浏览器配置", "Create a separate browser profile for the parallel desktop.");
            Add("关闭会注销分身桌面并结束其中所有程序", "Closing signs out the parallel desktop and ends all apps inside.");
            Add("通常无需保存；登录失败时可手动设置", "Usually unnecessary; configure manually if sign-in fails.");
            Add("将日志与环境信息导出到桌面，不包含保存的凭据", "Exports logs and environment details to the desktop; excludes saved credentials.");
            Add("启动第二个独立Windows桌面，共享当前账户与文件。", "Start a second independent Windows desktop that shares your current account and files.");
            Add("账户不变时，密码留空可沿用；更改账户需重新输入。", "Leave the password blank to keep it only if the account is unchanged.");
            Add("使用 Windows 加密保存", "Encrypted by Windows");
            Add("仅本机当前账户可解密；同账户程序仍可访问。", "Only this Windows account on this PC can decrypt it; apps running as you can still access it.");
            Add("首次登录可能需要一两分钟。", "First sign-in may take a minute or two.");
            Add("正在恢复连接，桌面里的程序继续运行。", "Restoring the connection; apps inside keep running.");
            Add("桌面已就绪，主桌面键鼠不受影响。", "Ready to use; input on your main desktop is unaffected.");
            Add("程序仍在运行，点「重新接入」恢复画面。", "Apps are still running. Reattach to show the desktop.");
            Add("点「启动桌面」即可开始。", "Click Start desktop to begin.");
            Add("已创建方案「{0}」。", "Created profile “{0}”.");
            Add("系统声音包含本机全部播放；麦克风需允许桌面应用访问。", "System audio includes all playback on this PC; microphone access requires desktop-app permission.");
            Add("账户已更改，请重新输入密码。", "Account changed. Enter the password again.");
            Add("设置未保存", "Settings not saved");
            Add("当前更改仅本次有效，请重试保存。", "Changes apply to this session only. Retry saving.");
            Add("重试保存", "Retry saving");
            Add("程序位置", "Program location");
            Add("数据目录", "Data folder");
            Add("复制诊断摘要", "Copy diagnostic summary");
            Add("打开数据目录", "Open data folder");
            Add("正在登录…", "Signing in…");
            Add("登录中", "Signing in");
            Add("已连接，等待 Windows 完成登录。若出现凭据窗口，请使用账户密码。", "Connected. Waiting for Windows sign-in; use your account password if prompted.");
            Add("已建立（桌面运行中）", "Established (desktop running)");
            Add("正在准备录制…", "Preparing to record…");
            Add("正在保存录制…", "Saving recording…");
            Add("录制已暂停", "Recording paused");
            Add("跟随窗口大小", "Match window size");
            Add("复制方案", "Duplicate profile");
            Add("重命名方案", "Rename profile");
            Add("方案名称", "Profile name");
            Add("最多 60 个字符，名称不能重复。", "Up to 60 characters; names must be unique.");
            Add("请输入未使用的方案名称。", "Enter a unique profile name.");
            Add("子会话服务暂不可用。若刚完成配置，请保存工作后重启电脑。", "Child session service unavailable. If setup just completed, save your work and restart Windows.");
            Add("子会话通道不可用：", "Child session transport unavailable: ");
            Add("。请查看诊断日志。", ". See the diagnostic log.");
            Add("RPC 服务不可用", "RPC service unavailable");
            Add("通道已存在", "Transport already exists");
            Add("等待 100 秒仍未完成登录，请检查连接窗口或诊断日志。", "Sign-in did not complete within 100 seconds. Check the connection window or diagnostic log.");
            Add("在选定的显示器上打开第二个 Windows 桌面，键鼠操作与主桌面互不干扰。", "Opens a second Windows desktop on your chosen monitor, with input independent of your main desktop.");
            Add("共用账户和文件", "Shared account and files");
            Add("家庭版不支持。首次配置需管理员授权，日常使用无需提权。", "Home edition is not supported. Initial setup requires administrator approval; daily use does not.");
            Add("使用限制", "Limitations");
            Add("启动选项", "Startup options");
            Add("已保存凭据，使用 Windows 加密", "Credentials saved with Windows encryption");
            Add("临时隔离环境，关闭后内容会丢失。", "Temporary isolated environment; its contents are lost when closed.");
            Add("启用时需要管理员授权并重启电脑。", "Enabling requires administrator approval and a restart.");
            Add("录制帧率", "Recording frame rate");
            Add("录制码率", "Recording bitrate");
            Add("工作目录", "Working folder");
            Add("名称", "Name");
            Add("筛选日志", "Filter log");
            Add("当前仅一块屏幕；用热键或「收起桌面」切回主桌面。", "One monitor is connected. Use the hotkey or Hide desktop to return to your main desktop.");
            Add("点「启动桌面」自动配置，需要管理员授权。", "Start desktop applies setup with administrator approval.");
            Add("例如 wt -d C:\\repo", "e.g. wt -d C:\\repo");
            Add("系统配置内容", "System changes");
            Add("• 启用子会话、远程桌面监听器和服务自动启动\n• 必要时启用专用/域网络的远程桌面防火墙规则\n• 启用默认凭据委派，关闭「始终提示输入密码」\n• 关闭跨设备恢复，并抑制其在分身桌面中的错误提示", "• Enable child sessions, the Remote Desktop listener and automatic service startup\n• Enable Remote Desktop firewall rules on private/domain networks if required\n• Allow default credential delegation and disable “Always prompt for password”\n• Disable Cross Device Resume and suppress its errors in the parallel desktop");
            Add("• 同时仅支持一个分身桌面\n• 剪贴板默认共享；浏览器需独立配置，可在“输入与共享”创建快捷方式\n• 重启前请保存分身桌面中的工作", "• Only one parallel desktop at a time\n• Clipboard sharing is on by default; create a separate browser profile in Input & sharing\n• Save work in the parallel desktop before restarting Windows");
            Add("日志级别", "Log level");
            Add("关闭桌面超时，系统注销可能仍在进行。请查看日志。", "Closing the desktop timed out. Windows may still be signing it out. Check the log.");
            Add("打开文件夹失败，详见日志。", "Couldn't open the folder. See the log.");
            Add("当前方案：{0}", "Profile: {0}");
            Add("当前自动选择：{0}", "Chosen automatically: {0}");
            Add("每次登录执行一次", "Runs once per sign-in");
            Add("阻止睡眠和空闲锁屏", "Prevents sleep and idle lock");
            Add("收起或关闭时停止", "Stops when detached or closed");
            Add("意外退出可能损失最后一段", "An unexpected exit can lose the last segment");
            Add("未打开分身桌面时截取目标屏幕", "Captures the target monitor when the desktop isn't open");
            Add("里面的程序继续运行", "Programs inside keep running");
            Add("仅用于「手动同步」", "Manual sync only");
            Add("切换后会重启程序", "Changing this restarts ParaDesk");
            Add("需搭配 Ctrl / Alt / Shift / Win；Backspace 清除。", "Combine with Ctrl / Alt / Shift / Win. Backspace clears.");
            Add("分身桌面使用当前 Windows 账户，共用软件和文件，不提供安全隔离。", "The parallel desktop uses your Windows account and shares its apps and files. It is not a security boundary.");
            Add("留空恢复默认名称。", "Leave blank to restore the default.");
            Add("使用账户密码（非 PIN）。Microsoft 账户填写 MicrosoftAccount\\邮箱。", "Use your account password, not a PIN. For Microsoft accounts, use MicrosoftAccount\\email.");
        }
    }
}
