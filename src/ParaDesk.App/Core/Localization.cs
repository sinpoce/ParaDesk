using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

namespace ParaDesk.Core
{
    /// <summary>
    /// 轻量本地化。
    ///
    /// 使用简体中文原文作键，其他语言随程序内嵌。
    /// </summary>
    internal static partial class L
    {
        private static Dictionary<string, string> _map;
        private static string _lang = "zh";

        /// <summary>当前已解析的界面语言。</summary>
        public static string Current { get { return _lang; } }

        public static event EventHandler Changed;

        private static readonly CultureInfo SystemUiCulture = CultureInfo.CurrentUICulture;

        /// <summary>lang 传 "auto" 时跟随系统语言。</summary>
        public static void Apply(string lang)
        {
            Apply(lang, true);
        }

        internal sealed class Language
        {
            public string Code { get; }
            public string Culture { get; }
            public string Flag { get; }
            private readonly string _name;
            public string Name => Code == "auto" ? T(_name) : _name;

            internal Language(string code, string culture, string name, string flag)
            {
                Code = code;
                Culture = culture;
                _name = name;
                Flag = flag;
            }
        }

        internal static readonly Language[] Languages =
        {
            new Language("auto", null, "跟随系统 / Auto", "auto"),
            new Language("zh", "zh-CN", "简体中文", "cn"),
            new Language("zh-Hant", "zh-TW", "繁體中文", "cn"),
            new Language("en", "en-US", "English", "us"),
            new Language("ja", "ja-JP", "日本語", "jp"),
            new Language("ko", "ko-KR", "한국어", "kr"),
            new Language("es", "es-ES", "Español", "es"),
            new Language("fr", "fr-FR", "Français", "fr"),
            new Language("de", "de-DE", "Deutsch", "de"),
        };

        internal static string Resolve(string lang, CultureInfo system)
        {
            if (string.IsNullOrEmpty(lang) || lang == "auto")
            {
                switch (system.TwoLetterISOLanguageName)
                {
                    case "zh":
                        switch (system.Name.ToLowerInvariant())
                        {
                            case "zh-tw": case "zh-hk": case "zh-mo":
                            case "zh-hant": case "zh-cht": return "zh-Hant";
                            default: return system.Name.StartsWith("zh-Hant-", StringComparison.OrdinalIgnoreCase)
                                ? "zh-Hant" : "zh";
                        }
                    default:
                        string code = system.TwoLetterISOLanguageName;
                        return Array.Exists(Languages, l => l.Code == code) ? code : "en";
                }
            }
            return Array.Exists(Languages, l => l.Code == lang) ? lang : "zh";
        }

        internal static Dictionary<string, string> LoadTranslations(string lang)
        {
            if (lang == "zh") return null;
            if (lang == "en") return BuildEnglish();
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var stream = typeof(L).Assembly.GetManifestResourceStream("ParaDesk.Locales." + lang + ".tsv"))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split('\t');
                    if (fields.Length != 2) throw new InvalidDataException(lang + ": " + line);
                    result.Add(fields[0].Replace(@"\n", "\n"), fields[1].Replace(@"\n", "\n"));
                }
            }
            return result;
        }

        public static void Apply(string lang, bool writeLog)
        {
            string resolved = Resolve(lang, SystemUiCulture);
            _map = LoadTranslations(resolved);
            _lang = resolved;

            try
            {
                var ci = CultureInfo.GetCultureInfo(Array.Find(Languages, l => l.Code == resolved).Culture);
                Thread.CurrentThread.CurrentUICulture = ci;
            }
            catch { }

            if (writeLog) Log.Info("界面语言 => " + resolved);
            var h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        /// <summary>
        /// 取译文。键就是中文原文——这样未翻译的地方会自然回退到中文，
        /// 而不是显示一个开发者才看得懂的键名。
        /// </summary>
        public static string T(string zh)
        {
            if (_map == null || zh == null) return zh;
            string v;
            return _map.TryGetValue(zh, out v) ? v : zh;
        }

        /// <summary>
        /// 同一个中文键被赋了两种不同译文的记录（"键 -> A | B"）。
        /// 后写覆盖先写，界面上就会莫名其妙显示另一处的译法——
        /// 这种冲突只在英文界面下暴露，中文测试永远发现不了，所以要能查。
        /// </summary>
        public static List<string> FindConflicts()
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            var conflicts = new List<string>();
            BuildEnglish(delegate(string zh, string en)
            {
                string prev;
                if (seen.TryGetValue(zh, out prev) && !string.Equals(prev, en, StringComparison.Ordinal))
                    conflicts.Add(zh + " -> " + prev + " | " + en);
                seen[zh] = en;
            });
            return conflicts;
        }

        /// <summary>取字典快照，供占位符一致性等静态校验使用。</summary>
        public static Dictionary<string, string> Snapshot()
        {
            return BuildEnglish();
        }

        internal static void EnumerateEntries(Action<string, string> visitor)
        {
            if (visitor != null) BuildEnglish(visitor);
        }

        private static Dictionary<string, string> BuildEnglish()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            BuildEnglish(delegate(string zh, string en) { d[zh] = en; });
            return d;
        }

        static partial void AddCli(Action<string, string> Add);
        static partial void AddAppContext(Action<string, string> Add);
        static partial void AddRdp(Action<string, string> Add);
        static partial void AddTray(Action<string, string> Add);
        static partial void AddRecording(Action<string, string> Add);
        static partial void AddMainWindow(Action<string, string> Add);
        static partial void AddWpfMisc(Action<string, string> Add);
        static partial void AddDiag(Action<string, string> Add);
        static partial void AddCore(Action<string, string> Add);
        static partial void AddSetup(Action<string, string> Add);

        private static void BuildEnglish(Action<string, string> Add)
        {
            AddCli(Add);
            AddAppContext(Add);
            AddRdp(Add);
            AddTray(Add);
            AddRecording(Add);
            AddMainWindow(Add);
            AddWpfMisc(Add);
            AddDiag(Add);
            AddCore(Add);
            AddSetup(Add);
            BuildEnglishBase(Add);
        }

        private static void BuildEnglishBase(Action<string, string> Add)
        {
                // 导航
                Add("桌面", "Desktop");
                Add("画面", "Display");
                Add("输入与共享", "Input & sharing");
                Add("录制", "Record");
                Add("热键", "Hotkeys");
                Add("设置", "Settings");
                Add("诊断", "Diagnostics");
                Add("关于", "About");

                // 分区标题与页面副标题
                Add("其他桌面", "Other desktops");
                Add("录制设置", "Recording settings");
                Add("环境检查", "Environment check");
                Add("日志与反馈", "Logs & feedback");
                Add("运行日志", "Activity log");
                Add("使用引导", "Guided setup");
                Add("环境正常", "Environment OK");
                Add("有未通过项", "Some checks failed");

                // 状态
                Add("分身桌面运行中", "Desktop running");
                Add("已收起（后台运行中）", "Hidden (running in background)");
                Add("尚未就绪", "Not ready");
                Add("未启动", "Not started");
                Add("正在连接…", "Connecting…");
                Add("正在重连…", "Reconnecting…");
                Add("运行中", "Running");
                Add("连接中", "Connecting");
                Add("重连中", "Reconnecting");
                Add("后台", "Background");
                Add("需配置", "Setup needed");
                Add("就绪", "Ready");
                Add("运行时长", "Uptime");
                Add("分辨率", "Resolution");
                Add("显示位置", "Location");
                Add("会话 ID", "Session ID");

                // 主操作
                Add("首次配置", "First-time setup");
                Add("启动桌面", "Start desktop");
                Add("收起桌面", "Hide desktop");
                Add("重新接入", "Reattach");
                Add("关闭桌面", "Close desktop");
                Add("识别屏幕", "Identify");
                Add("方案", "Profile");

                // 显示设置
                Add("窗口模式", "Window mode");
                Add("缩放", "Scale");
                Add("仅查看", "View only");
                Add("窗口置顶", "Always on top");
                Add("剪贴板", "Clipboard");
                Add("浏览器隔离", "Browser isolation");
                Add("沙盒桌面", "Sandbox desktop");

                // 录制
                Add("屏幕录制", "Screen recording");
                Add("录制目标", "Capture target");
                Add("音频来源", "Audio source");
                Add("画质", "Quality");
                Add("录制鼠标指针", "Capture cursor");
                Add("保存位置", "Save location");
                Add("开始录制", "Start recording");
                Add("停止录制", "Stop recording");
                Add("正在录制", "Recording");
                Add("未在录制", "Not recording");
                Add("不录音频", "No audio");
                Add("系统声音", "System audio");
                Add("麦克风", "Microphone");
                Add("系统声音 + 麦克风", "System audio + microphone");

                // 性能与设置
                Add("帧率上限", "Frame rate cap");
                Add("全局热键", "Global hotkeys");
                Add("开机自动启动", "Run at startup");
                Add("登录 Windows 后自动运行 ParaDesk。", "Run ParaDesk when you sign in to Windows.");
                Add("关闭主窗口时最小化到托盘", "Minimize to tray on close");
                Add("登录凭据", "Credentials");
                Add("打开文件夹", "Open folder");
                Add("更改…", "Change…");
                Add("管理…", "Manage…");
                Add("语言", "Language");

                // 主界面按钮与标签
                Add("正在配置…", "Setting up…");
                Add("重新配置", "Run setup again");
                Add("启动桌面", "Start desktop");
                Add("暂停", "Pause");
                Add("继续", "Resume");
                Add("截图", "Screenshot");
                Add("刷新目标列表", "Refresh target list");
                Add("另存为新方案", "Save as new profile");
                Add("删除当前方案", "Delete this profile");
                Add("查看日志", "View logs");
                Add("打开日志文件夹", "Open log folder");
                Add("重新查看引导", "Show the guide again");
                Add("创建快捷方式…", "Create shortcut…");
                Add("启动沙盒桌面", "Start sandbox desktop");
                Add("沙盒运行中", "Sandbox running");
                Add("发送到分身桌面", "Send to desktop");
                Add("从分身桌面取回", "Get from desktop");
                Add("上一步", "Back");
                Add("下一步", "Next");
                Add("跳过", "Skip");
                Add("开始使用", "Get started");
                Add("确定", "OK");
                Add("取消", "Cancel");
                Add("关闭", "Close");
                Add("复制全部", "Copy all");
                Add("清空日志", "Clear log");
                Add("自动滚动", "Auto-scroll");
                Add("筛选关键字…", "Filter…");
                Add("全部级别", "All levels");
                Add("仅 ERROR", "Errors only");
                Add("共享（默认）", "Shared (default)");
                Add("手动同步", "Manual sync");
                Add("不共享", "Not shared");
                Add("跟随显示器", "Match monitor");
                Add("全屏钉在该显示器", "Full screen on that monitor");
                Add("可缩放窗口", "Resizable window");
                Add("悬浮小窗（画中画）", "Floating window (PiP)");
                Add("自动（跟随显示器）", "Auto (match monitor)");
                Add("跟随系统 / Auto", "System default / Auto");
                Add("简体中文", "简体中文");
                Add("English", "English");

                // 托盘
                Add("打开主界面(&O)", "&Open");
                Add("启动桌面(&S)", "&Start desktop");
                Add("重新接入桌面(&S)", "Re&attach desktop");
                Add("收起（后台保持运行）(&H)", "&Hide (keep running)");
                Add("关闭桌面(&C)", "&Close desktop");
                Add("仅查看（不响应我的键鼠）(&V)", "&View only");
                Add("窗口置顶(&T)", "Always on &top");
                Add("开始录制(&R)", "Start &recording");
                Add("停止录制(&R)", "Stop &recording");
                Add("识别屏幕(&I)", "&Identify screens");
                Add("退出(&X)", "E&xit");

                // ---- 正文与说明文字 ----
                // 只翻标题不翻正文，比不翻还糟：界面会变成中英夹杂。
                // 下面按页面顺序收全部长句，新增文案时也应同步补在这里。

                Add("ParaDesk 分身桌面", "ParaDesk");
                Add("正在检查环境…", "Checking environment…");

                // 桌面
                Add("临时隔离环境，关闭后内容会丢失。", "Temporary isolated environment; its contents are lost when closed.");

                // 画面

                // 输入与共享

                // 录制
                Add("按窗口录制才能拍到分身桌面",
                    "Only window capture can record the parallel desktop");

                // 热键
                Add("显示 / 收起分身桌面", "Show / hide the parallel desktop");
                Add("切换「仅查看」", "Toggle view only");
                Add("开始 / 停止录制", "Start / stop recording");
                Add("点击输入框后直接按组合键", "Click a field, then press the combination");

                // 设置

                // 诊断
                Add("INFO 以上", "INFO and above");
                Add("WARN 以上", "WARN and above");

                // 关于

                // 首次运行向导
                Add("欢迎使用 ParaDesk", "Welcome to ParaDesk");
                Add("给你的电脑开一个分身", "Give your PC a second self");
                Add("需要 Windows 专业版及以上", "Requires Windows Pro or higher");
                Add("选择显示位置", "Choose where it appears");
                Add("准备就绪", "Ready to go");
                Add("常用操作", "Everyday use");

                // ---- 运行中由代码写入的提示（调用处已包 L.T）----

                Add("版本 ", "Version ");
                Add("跟随", "Match");
                Add("所有前置条件均已满足。", "Every prerequisite is met.");
                Add("无法开始录制", "Couldn't start recording");
                Add("录制已开始", "Recording started");
                Add("文件将保存到 ", "The file will be saved to ");
                Add("截图失败", "Screenshot failed");
                Add("已截图", "Screenshot saved");
                Add("录制完成", "Recording finished");
                Add("录制未成功", "Recording did not finish");
                Add("有热键注册失败", "A hotkey failed to register");
                Add("热键已生效", "Hotkeys are active");

                // 向导
                Add("第 {0} / {1} 步", "Step {0} of {1}");
                Add("这台电脑无法使用分身桌面", "This PC can't run a parallel desktop");
                Add("全部就绪", "All set");
                Add("有几项需要配置", "A few things need configuring");
                Add("配置完成", "Setup complete");
                Add("需要重启电脑", "A restart is required");

                // 日志窗口
                Add("（暂无日志）", "(no log yet)");
                Add("读取日志失败：", "Couldn't read the log: ");
                Add("已复制到剪贴板", "Copied to clipboard");

                // 热键录制框
                Add("未设置", "Not set");
                Add("请至少配合 Ctrl / Alt / Shift / Win",
                    "Add at least Ctrl / Alt / Shift / Win");
                Add("点击后按下组合键；按 Backspace 或 Delete 清除",
                    "Click, then press the combination; Backspace or Delete clears it");

                // 凭据对话框
                Add("账户", "Account");
                Add("密码", "Password");
                Add("清除已保存", "Clear saved");

                // ---- 状态、错误与提示 ----
                // 带 {0} 的是 string.Format 模板；译文里的占位符必须一个不少，
                // 顺序可以调（英文语序常和中文不同），但个数错了会在运行时抛异常。

                // 显示器与浏览器
                Add("显示器", "Monitor");
                Add("窗口", "Window");
                Add("主屏", "primary");
                Add("（主屏）", " (primary)");
                Add("显示器 {0}", "Monitor {0}");
                Add("显示器 {0}: {1}  {2}×{3}{4}", "Monitor {0}: {1}  {2}×{3}{4}");
                Add("未知显示器", "Unknown monitor");
                Add("未检测到显示器", "No monitors detected");
                Add("未检测到可用显示器。", "No usable monitor was found.");
                Add("（分身桌面）", " (parallel desktop)");
                Add("系统不支持创建快捷方式。", "This system can't create shortcuts.");
                Add("在分身桌面里使用的独立浏览器配置，可与主桌面同时运行",
                    "A separate browser profile for the parallel desktop, able to run alongside the main one");

                // 环境状态
                Add("Windows 家庭版不支持子会话，请使用专业版及以上，或改用虚拟机桌面。",
                    "Windows Home doesn't support child sessions. Use Pro or higher, or a virtual machine instead.");
                Add("请在主桌面上运行本程序（当前似乎在分身桌面内）。",
                    "Run this program on the main desktop — it looks like you're inside the parallel desktop.");
                Add("系统缺少远程桌面客户端控件，无法运行。",
                    "The Remote Desktop client control is missing, so this can't run.");
                Add("环境尚未就绪。", "The environment isn't ready yet.");
                Add("环境检查未通过。", "The environment check didn't pass.");
                Add("通道可用", "Channel available");
                Add("拒绝访问", "Access denied");
                Add("错误码 0x", "Error code 0x");
                Add("Windows 版本", "Windows edition");
                Add("家庭版不支持子会话功能", "Home edition has no child sessions");
                Add("远程桌面客户端控件", "Remote Desktop client control");
                Add("已就绪", "Ready");
                Add("系统组件缺失，无法运行", "System component missing — can't run");
                Add("子会话功能", "Child sessions");
                Add("远程桌面监听器", "Remote Desktop listener");
                Add("远程桌面服务", "Remote Desktop service");
                Add("未运行", "Not running");
                Add("子会话通道", "Child-session channel");
                Add("可用", "Available");
                Add("屏幕捕获（录制）", "Screen capture (recording)");
                Add("支持", "Supported");
                Add("需要 Windows 10 1903 或更高版本", "Requires Windows 10 1903 or later");
                Add("详见上方列表。", "See the list above.");
                Add("已启用", "Enabled");
                Add("未启用", "Disabled");
                Add("Windows 家庭版不含子会话功能，需要专业版及以上。分身桌面与沙盒桌面都用不了，录制和截图仍可正常使用。",
                    "Windows Home has no child sessions — Pro or higher is required. Neither the parallel desktop nor the sandbox desktop is available; recording and screenshots still work.");

                // 沙盒
                Add("Windows 家庭版不含沙盒功能，需专业版及以上。",
                    "Windows Home has no Sandbox — Pro or higher is required.");
                Add("系统未启用「Windows 沙盒」功能，可在「启用或关闭 Windows 功能」中开启（需重启）。",
                    "Windows Sandbox isn't enabled. Turn it on in “Turn Windows features on or off” (needs a restart).");
                Add("启动沙盒失败：", "Couldn't start the sandbox: ");
                Add("沙盒桌面已在运行。", "The sandbox desktop is already running.");
                Add("关闭沙盒后，其中的内容会全部丢失。", "Everything in the sandbox is lost when it closes.");
                Add("共享文件夹（可读写）：", "Shared folder (read/write):");
                Add("确定启动吗？", "Start it?");
                Add("首次启动需要一点时间。", "The first launch takes a moment.");
                Add("正在启动沙盒…", "Starting sandbox…");
                Add("请先关闭沙盒报错窗口，再重试。", "Close the sandbox error window, then try again.");
                Add("Windows 沙盒启动超时。", "Windows Sandbox timed out while starting.");
                Add("Windows 沙盒启动失败，错误代码 {0}。", "Windows Sandbox failed to start, error code {0}.");
                Add("请在 BIOS/UEFI 中开启 CPU 虚拟化。", "Turn on CPU virtualization in BIOS/UEFI.");
                Add("内存不足，请关闭一些程序后重试。", "Not enough memory. Close some apps and try again.");

                // 连接
                Add("正在连接分身桌面……", "Connecting to the parallel desktop…");
                Add("启动失败：", "Couldn't start: ");
                Add("连接失败", "Connection failed");
                Add("连接中断，正在自动重连…（第 {0}/{1} 次）",
                    "Connection lost, reconnecting… (attempt {0} of {1})");
                Add("分身桌面被另一个连接接管了。系统同一时间只允许一个子会话。",
                    "Another connection took over the parallel desktop. Windows allows only one child session at a time.");
                Add("分身桌面已注销。", "The parallel desktop was signed out.");
                Add("本地主动断开。", "Disconnected locally.");
                Add("已在分身桌面内注销。", "Signed out from inside the parallel desktop.");
                Add("会话被系统结束。", "The session was ended by the system.");
                Add("连接超时。", "The connection timed out.");
                Add("安全数据无效。", "Invalid security data.");
                Add("本地回环的证书校验失败，子会话无法建立。",
                    "Loopback certificate validation failed, so the child session can't be created.");
                Add("登录失败：账户凭据被拒绝。", "Sign-in failed: the account credentials were rejected.");
                Add("连接被关闭。", "The connection was closed.");
                Add("凭据委派被组策略禁止，无法自动登录分身桌面。",
                    "Group Policy blocks credential delegation, so the parallel desktop can't sign in automatically.");
                Add("未能连接到分身桌面。常见原因：",
                    "Couldn't connect to the parallel desktop. Common causes:");
                Add("2. 账户无密码或仅用 Windows Hello —— 请为账户设置密码；",
                    "2. The account has no password, or uses Windows Hello only — set a password;");
                Add("3. 企业策略禁用了凭据委派；", "3. Enterprise policy disables credential delegation;");
                Add("4. 「手机连接」等组件与子会话冲突。",
                    "4. Components such as Phone Link conflict with child sessions.");
                Add("分身桌面仍在运行", "The parallel desktop is still running");
                Add("正在关闭分身桌面，请稍候…", "Closing the parallel desktop, please wait…");
                Add("关闭后，分身桌面里的所有程序都会结束。", "Closing ends every program in the parallel desktop.");
                Add("如需保留程序运行，请使用「收起」。", "To keep programs running, use Hide instead.");
                Add("确定关闭吗？", "Close it?");
                Add("关闭桌面失败，详见日志。", "Couldn't close the desktop — see the log.");
                Add("确定退出吗？", "Quit anyway?");
                Add("分身桌面", "Parallel desktop");
                Add("已开启仅查看：你的键鼠不会作用到分身桌面。",
                    "View only is on: your keyboard and mouse won't reach the parallel desktop.");
                Add("已关闭仅查看。", "View only is off.");
                Add("显示器已变化，自动套用方案「{0}」。",
                    "The monitor layout changed — profile “{0}” was applied automatically.");
                Add("分身桌面已移动到 {0}。", "The parallel desktop moved to {0}.");
                Add("界面初始化失败，详见日志：", "The interface failed to start — see the log: ");
                Add("日志：", "Log: ");

                // 录制与截图
                Add("已经在录制中。", "Already recording.");
                Add("未选择录制目标。", "No capture target selected.");
                Add("未选择截图目标。", "No screenshot target selected.");
                Add("当前系统不支持屏幕捕获（需要 Windows 10 1903 或更高版本）。",
                    "This system doesn't support screen capture (Windows 10 1903 or later is required).");
                Add("无法捕获该目标（窗口可能已关闭）。",
                    "Can't capture that target — the window may have closed.");
                Add("显卡设备初始化失败，无法录制。",
                    "The graphics device failed to initialize, so recording can't start.");
                Add("显卡设备初始化失败。", "The graphics device failed to initialize.");
                Add("目标尺寸无效。", "The target size is invalid.");
                Add("等待画面超时，请稍后重试。", "Timed out waiting for a frame — try again.");
                Add("启动录制失败：", "Couldn't start recording: ");
                Add("编码器不接受该配置：", "The encoder rejected this configuration: ");
                Add("录制失败：", "Recording failed: ");
                Add("未命名录制", "Untitled recording");
                Add("未命名截图", "Untitled screenshot");
                Add("录制中", "Recording");
                Add("录制中的目标：", "Recording: ");
                Add("请先选择录制目标。", "Pick a capture target first.");
                Add("选择录制文件的保存位置", "Choose where recordings are saved");
                Add("无法使用该文件夹：", "That folder can't be used: ");
                Add("没有可录制的目标。", "There's nothing available to record.");
                Add("开始录制：", "Recording started: ");
                Add("录制完成（{0}）", "Recording finished ({0})");
                Add("录制未成功：", "Recording didn't finish: ");
                Add("录制已暂停（暂停时长不计入视频）",
                    "Recording paused — paused time isn't included in the video");
                Add("录制已恢复", "Recording resumed");
                Add("正在结束录制…", "Finishing the recording…");
                Add("正在完成录制文件，请稍候…", "Finalizing the video file, please wait…");
                Add("正在录制中。退出前需要先结束录制并完成文件收尾，否则视频将无法播放。",
                    "A recording is in progress. It has to be stopped and finalized before quitting, or the video won't play.");
                Add("确定现在结束录制并退出吗？", "Stop recording and quit now?");
                Add("音频不可用，本次为无声录制：", "Audio is unavailable; recording without sound: ");

                // 音频采集
                Add("找不到默认播放设备。", "No default playback device found.");
                Add("找不到麦克风设备。", "No microphone found.");
                Add("无法打开音频设备（0x{0}）。", "Couldn't open the audio device (0x{0}).");
                Add("系统拒绝访问麦克风，请在隐私设置中允许桌面应用使用麦克风。",
                    "Microphone access was denied. Allow desktop apps to use the microphone in Privacy settings.");
                Add("音频设备不支持所需格式（0x{0}）。",
                    "The audio device doesn't support the required format (0x{0}).");
                Add("无法获取音频采集接口。", "Couldn't obtain the audio capture interface.");
                Add("音频流无法启动（0x{0}）。", "The audio stream couldn't start (0x{0}).");
                Add("启动音频采集失败：", "Couldn't start audio capture: ");
                Add("{0}采集中断：", "{0} capture stopped: ");
                Add("{0}设备已失效（可能被拔出或切换了默认设备）",
                    "The {0} device became invalid (unplugged, or the default device changed)");
                Add("{0}设备未初始化", "The {0} device isn't initialized");
                Add("{0}设备已被独占占用", "The {0} device is held exclusively by another app");
                Add("{0}采集失败（{1} 0x{2}）", "{0} capture failed ({1} 0x{2})");

                // 主界面杂项
                Add("跟随显示器（{0}）", "Match monitor ({0})");
                Add("原生", "native");
                Add("（该屏未报告支持）", "(not reported as supported)");
                Add("（系统默认）", " (system default)");
                Add("帧率上限已设为 {0} FPS。{1}。", "Frame rate cap set to {0} FPS. {1}.");
                Add("设置帧率失败（可能未获得管理员授权）。",
                    "Couldn't set the frame rate — administrator approval may not have been granted.");
                Add("修改后需重启电脑生效", "takes effect after a restart");
                Add("设置开机自启失败，详见日志。", "Couldn't change the run-at-startup setting — see the log.");
                Add("确定删除方案「{0}」吗？", "Delete profile “{0}”?");
                Add("配置完成，现在可以启动桌面了。", "Setup complete — you can start the desktop now.");
                Add("配置已写入，请重启电脑后再启动桌面。",
                    "The settings are written; restart the PC before starting the desktop.");
                Add("已取消（未获得管理员授权）。", "Cancelled — administrator approval wasn't granted.");
                Add("配置未完成，详见日志。", "Setup didn't finish — see the log.");
                Add("配置未完成，详见日志：", "Setup didn't finish. See the log: ");
                Add("推送剪贴板失败，详见日志。", "Couldn't send the clipboard — see the log.");
                Add("取回剪贴板失败，详见日志。", "Couldn't fetch the clipboard — see the log.");
                Add("未检测到 Edge 或 Chrome。", "Neither Edge nor Chrome was found.");
                Add("未能创建任何快捷方式：", "No shortcuts could be created:");
                Add("已在桌面创建以下快捷方式：", "These shortcuts were created on the desktop:");
                Add("使用独立配置，可与主桌面的浏览器同时运行。", "Uses its own profile and can run alongside the main desktop's browser.");
                Add("请在分身桌面中打开。", "Open it inside the parallel desktop.");
                Add("以下未能创建：", "These couldn't be created:");
                Add("点击选择分身桌面显示的位置", "Click to choose where the parallel desktop appears");

                // 托盘与日志窗口
                Add("已收起（后台运行）", "Hidden (running in background)");
                Add("（无匹配内容）", "(nothing matches)");
                Add("{0} / {1} 行", "{0} of {1} lines");
                Add("清空失败：", "Couldn't clear it: ");

                // ---- 「画面」页：目标显示器与作用域 ----

                Add("目标显示器", "Target monitor");
                Add("自动", "Automatic");
                // 显示器重命名
                // 精简后的说明文案
                Add("默认 30 FPS。需要管理员授权，重启电脑后生效。",
                    "30 FPS by default. Needs administrator approval and a restart.");

                Add("修复", "Fix");
                Add("系统组件缺失，无法修复", "System component missing — can't be fixed");
                Add("重命名", "Rename");
                Add("重命名显示器", "Rename monitor");
                Add("例如：左侧竖屏", "e.g. Left portrait");
                Add("{0}　{1}×{2}{3}", "{0}　{1}×{2}{3}");
                Add("　主屏", "　primary");
                Add("这块显示器已断开，插回后才能改名。",
                    "That monitor is disconnected — plug it back in to rename it.");
                Add("自动（现在是 {0}）", "Automatic (currently {0})");
                Add("{0}（{1}×{2}）", "{0} ({1}×{2})");
                Add("{0}（{1}×{2}，主屏）", "{0} ({1}×{2}, primary)");
                Add("{0} 已断开，画面暂时放在 {1}；插回后会自动回到原屏。",
                    "{0} is disconnected, so the view sits on {1} for now; it returns automatically when you plug it back in.");

                // 目标屏被拔掉：只提示，绝不改写 MonitorDevice
                Add("{0}（已断开）", "{0} (disconnected)");
                Add("{0} 已断开。", "{0} is disconnected.");

                // ---- 「画面」页：全局设置分节 ----

                Add("全局设置", "System-wide");
                Add("（超出目标屏的 {0}Hz）", " (beyond the target screen's {0}Hz)");
                Add("目标屏刷新率", "target screen's refresh rate");
                Add("{0} FPS（当前整机设置）", "{0} FPS (current system-wide setting)");
                Add("应用", "Apply");

                // ---- 按需配置：不再有独立的「首次配置」步骤 ----

                Add("首次使用需要配置 Windows 子会话，需要一次管理员授权。", "First use requires setting up Windows child sessions, with one administrator approval.");
                Add("现在配置吗？", "Set it up now?");

                // 首次运行时就地生成的默认数据——必须跟着系统语言走，
                // 否则英文用户一上来就看到一个中文方案名
                Add("默认桌面", "Default desktop");
                Add("新建方案", "New profile");

                // 提权配置进程（独立进程，自己加载语言）
                Add("启用子会话", "Enable child sessions");
                Add("启用远程桌面监听器", "Enable the Remote Desktop listener");
                Add("允许委派默认凭据（免除重复输入密码）",
                    "Allow delegating default credentials (no repeated password prompts)");
                Add("TermService 设为自动启动", "Set TermService to start automatically");
                Add("重启 TermService", "Restart TermService");
                Add("清理无效的映像劫持项", "Remove the ineffective image-hijack entry");
                Add("成功", "OK");
                Add("失败: ", "failed: ");
                Add("异常: ", "exception: ");
                Add("配置失败", "Setup failed");
                Add("设置已全部写入，但子会话监听器需要重启电脑后才会启动。",
                    "Everything was written, but the child-session listener only starts after a restart.");
                Add("请重启电脑，然后直接启动桌面（无需再次配置）。",
                    "Restart the PC, then just start the desktop — no need to run setup again.");
                Add("详细信息：", "Details:");

                // 沙盒处理进度
                Add("沙盒仍在处理中，退出后会在后台继续，请勿关机。重新打开 ParaDesk 可查看进度。", "Sandbox work is still running. It continues in the background after you exit, so don't turn off the PC. Reopen ParaDesk to see its progress.");
                Add("沙盒处理进度", "Sandbox progress");
                Add("正在等待沙盒窗口出现…", "Waiting for the Sandbox window…");
                Add("等待管理员授权…", "Waiting for administrator approval…");
                Add("已用时 {0}", "{0} elapsed");
                Add("第 {0} 项，共 {1} 项：{2}", "Task {0} of {1}: {2}");
                Add("修复系统组件", "Repairing system components");
                Add("检查系统文件", "Checking system files");
                Add("移除沙盒功能", "Removing the Sandbox feature");

                // 沙盒修复引导
                Add("正在处理…",
                    "Working…");
                Add("重启电脑",
                    "Restart PC");
                Add("继续修复",
                    "Continue repair");
                Add("正在启用沙盒功能，请勿关机。",
                    "Enabling Sandbox. Don't turn off the PC.");
                Add("正在修复系统组件，可能需要 10–30 分钟，请勿关机。",
                    "Repairing system components. This can take 10–30 minutes. Don't turn off the PC.");
                Add("沙盒修复：请先重启电脑，完成系统更新。",
                    "Sandbox repair: restart the PC first to finish system updates.");
                Add("沙盒修复 1/3：修复系统组件。",
                    "Sandbox repair 1/3: repair system components.");
                Add("沙盒修复 1/3 已完成，请重启电脑。",
                    "Sandbox repair 1/3 is done. Restart the PC.");
                Add("沙盒修复 2/3：重新启用沙盒功能。",
                    "Sandbox repair 2/3: turn Sandbox back on.");
                Add("沙盒功能已就绪，请启动一次确认。",
                    "Sandbox is ready. Start it once to check.");
                Add("需要先重启电脑，完成系统更新。",
                    "The PC needs a restart first to finish system updates.");
                Add("系统组件已修复，需要重启电脑后继续。",
                    "System components are repaired. Restart the PC to continue.");
                Add("请先保存工作。重启并登录后会自动打开 ParaDesk。",
                    "Save your work first. ParaDesk opens automatically after you restart and sign in.");
                Add("现在重启吗？",
                    "Restart now?");
                Add("无法重启，请手动重启电脑：",
                    "Couldn't restart. Please restart the PC yourself:");
                Add("ParaDesk 可以引导你修复：",
                    "ParaDesk can guide you through a repair:");
                Add("1. 修复系统组件（10–30 分钟，需要联网）",
                    "1. Repair system components (10–30 minutes, needs internet)");
                Add("2. 重启后重新启用沙盒功能",
                    "2. Restart, then turn Sandbox back on");
                Add("3. 再次重启后启动沙盒确认",
                    "3. Restart again, then start the sandbox to check");
                Add("现在开始吗？",
                    "Start now?");
                Add("将修复系统组件，需要管理员授权和联网，可能需要 10–30 分钟。",
                    "This repairs system components. It needs administrator approval and internet, and can take 10–30 minutes.");
                Add("系统组件修复失败。请检查网络并安装 Windows 更新后重试。",
                    "Couldn't repair system components. Check your connection, install Windows updates, and try again.");
                Add("如果仍无法解决，需要重新安装 Windows 系统文件。Windows 11 可在「设置 → 系统 → 恢复」的「使用 Windows 更新修复问题」中操作，会保留应用和文件；没有该选项时，请使用 Windows 安装介质。",
                    "If that doesn't help, Windows system files need reinstalling. On Windows 11, use “Fix problems using Windows Update” in Settings → System → Recovery, which keeps your apps and files. If you don't see that option, use Windows installation media.");
                Add("现在打开恢复设置吗？",
                    "Open Recovery settings now?");
                Add("沙盒组件已修复，请重启电脑后继续。",
                    "Sandbox components are repaired. Restart the PC to continue.");
                Add("沙盒修复失败，详见日志。",
                    "Sandbox repair failed — see the log.");

                // 沙盒功能启用
                Add("启用沙盒功能", "Enable Sandbox");
                Add("启用 Windows 沙盒需要管理员授权，完成后需重启电脑。", "Enabling Windows Sandbox needs administrator approval and a restart.");
                Add("现在启用吗？", "Enable it now?");
                Add("沙盒功能已启用，重启电脑后即可使用。",
                    "Sandbox is enabled. Restart the PC to start using it.");
                Add("启用沙盒功能失败，详见日志。", "Couldn't enable Sandbox — see the log.");
                Add("同时会关闭「跨设备恢复」，并拦截它在分身桌面中的错误框。", "It also turns off Cross Device Resume and blocks its error dialog in the parallel desktop.");
                Add("启动桌面时自动启用", "Enabled when you start the desktop");
                Add("启动桌面时自动启动", "Started when you start the desktop");
                Add("重新配置系统", "Reconfigure the system");

                // ---- 跨设备功能冲突 ----
                Add("打开凭据对话框失败，详见日志。", "Couldn't open the credentials dialog — see the log.");
                Add("请填写账户名。", "Enter an account name.");
                Add("保存失败，详见日志。", "Save failed — see the log.");
                Add("登录凭据", "Credentials");
                Add("保存登录凭据", "Save sign-in credentials");
                Add("点「启动桌面」即可自动完成配置（需要一次管理员授权）。",
                    "Press Start desktop and it configures itself (one administrator approval).");
                Add("无法建立连接：远程桌面监听器未启用。请重启电脑后再试。",
                    "Can't connect: the Remote Desktop listener isn't enabled. Restart the PC and try again.");
                Add("1. 系统配置尚未完成，或配置后尚未重启电脑；",
                    "1. System setup hasn't finished, or the PC hasn't been restarted since;");
        }
    }
}
