using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Microsoft.Win32;
using ParaDesk.Core;

namespace ParaDesk.Providers
{
    /// <summary>
    /// Windows Sandbox 桌面后端。
    ///
    /// 为什么需要它：子会话全系统同时只允许一个（这是 Windows 的硬限制，
    /// 微软自家 Power Automate 与 UiPath 也一样）。想要"第二个、第三个桌面"，
    /// 只能换后端。Sandbox 是代价最小的一种：系统自带、免额外授权、秒级启动。
    ///
    /// 代价也要讲清楚：它是即抛环境，关闭即全部丢失；与主桌面**不共享文件**
    /// （只能靠映射文件夹），因此不适合需要接着主桌面工作继续的场景——
    /// 那仍应该用子会话。它适合的是一次性的隔离任务。
    /// </summary>
    internal static class SandboxProvider
    {
        // 24H2 起客户端进程改名，两个名字都要查
        private static readonly string[] ClientNames = { "WindowsSandboxClient", "WindowsSandboxRemoteSession" };

        private static readonly Regex ErrorCode =
            new Regex(@"0x[89A-F][0-9A-F]{7}(?![0-9A-F])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private const int WatchSeconds = 90;
        private const int WatchPollMs = 1000;

        /// <summary>沙盒窗口一直没有出现，没有错误码可给。</summary>
        public const string NoWindow = "no-window";

        /// <summary>已确认停在报错界面的客户端进程；它还活着，但不算"运行中"。</summary>
        private static volatile int _failedPid;

        /// <summary>
        /// 沙盒功能当前没装，但这台机器装得上（即：不是家庭版）。
        /// 家庭版压根没有这个可选组件，DISM 也装不了，只能如实告诉用户。
        /// </summary>
        public static bool CanEnable()
        {
            if (SystemStatus.IsHomeEdition()) return false;
            return !File.Exists(Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe"));
        }

        /// <summary>系统版本是否提供沙盒功能，不论当前是否启用。</summary>
        public static bool IsSupported()
        {
            return !SystemStatus.IsHomeEdition();
        }

        /// <summary>本机是否具备运行 Windows Sandbox 的条件。</summary>
        public static bool IsAvailable(out string reason)
        {
            reason = null;

            if (SystemStatus.IsHomeEdition())
            {
                reason = L.T("Windows 家庭版不含沙盒功能，需专业版及以上。");
                return false;
            }

            string exe = Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe");
            if (!File.Exists(exe))
            {
                reason = L.T("系统未启用「Windows 沙盒」功能，可在「启用或关闭 Windows 功能」中开启（需重启）。");
                return false;
            }

            // 刻意不再做"虚拟化是否开启"的预判：
            // 之前那段检查在所有路径上都返回 true，是死代码，反而让人以为已经校验过。
            // 可靠的判据只有 WindowsSandbox.exe 是否存在——启用沙盒功能本身就要求
            // 虚拟化可用，Windows 在启用阶段就会拦截。真正的失败留给启动时的报错。
            return true;
        }

        /// <summary>
        /// 生成 .wsb 配置并启动沙盒。
        /// mappedFolder 会以只读或可写方式映射进沙盒，是与主机交换文件的唯一通道。
        /// </summary>
        public static string Launch(string mappedFolder, bool writable, int memoryMb, out string configPath)
        {
            configPath = null;
            string reason;
            if (!IsAvailable(out reason)) return reason;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("<Configuration>");
                sb.AppendLine("  <VGpu>Enable</VGpu>");
                sb.AppendLine("  <Networking>Enable</Networking>");
                sb.AppendLine("  <ClipboardRedirection>Enable</ClipboardRedirection>");
                if (memoryMb >= 2048)
                    sb.AppendLine("  <MemoryInMB>" + memoryMb + "</MemoryInMB>");

                if (!string.IsNullOrEmpty(mappedFolder) && Directory.Exists(mappedFolder))
                {
                    sb.AppendLine("  <MappedFolders>");
                    sb.AppendLine("    <MappedFolder>");
                    sb.AppendLine("      <HostFolder>" + Escape(mappedFolder) + "</HostFolder>");
                    sb.AppendLine("      <ReadOnly>" + (writable ? "false" : "true") + "</ReadOnly>");
                    sb.AppendLine("    </MappedFolder>");
                    sb.AppendLine("  </MappedFolders>");
                }
                sb.AppendLine("</Configuration>");

                string dir = Path.Combine(AppInfo.DataDir, "Sandbox");
                Directory.CreateDirectory(dir);
                configPath = Path.Combine(dir, "paradesk.wsb");
                File.WriteAllText(configPath, sb.ToString(), new UTF8Encoding(false));

                // 直接调 WindowsSandbox.exe 并传配置，比靠 .wsb 的文件关联更可靠
                // （关联可能被其他程序抢占，或在精简版系统上缺失）
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe"),
                    Arguments = "\"" + configPath + "\"",
                    UseShellExecute = true,
                };
                _failedPid = 0;
                using (Process.Start(psi)) { }

                // 启动器把请求交出去就以 0 退出，此刻还不知道沙盒是否真的起得来，
                // 结果由 WaitForFailure 判定
                Log.Info("已请求启动 Windows 沙盒，配置: " + configPath);
                return null;
            }
            catch (Exception ex)
            {
                Log.Error("启动 Windows 沙盒失败", ex);
                return L.T("启动沙盒失败：") + ex.Message;
            }
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        /// <summary>沙盒客户端在运行，且没有停在已知的报错界面上。</summary>
        public static bool IsRunning()
        {
            try
            {
                int pid = FindClient();
                return pid != 0 && pid != _failedPid;
            }
            catch { return false; }
        }

        /// <summary>沙盒客户端进程是否存在，包括只剩报错窗口的情况。</summary>
        public static bool HasClient()
        {
            try { return FindClient() != 0; }
            catch { return false; }
        }

        /// <summary>
        /// 启动后观察沙盒窗口，阻塞调用，须在后台线程执行。
        /// 返回错误码或 <see cref="NoWindow"/>；null 表示没有发现失败（不等于确认成功）。
        /// </summary>
        public static string WaitForFailure()
        {
            bool seen = false;
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < WatchSeconds)
            {
                Thread.Sleep(WatchPollMs);

                if (HasClient()) seen = true;
                else if (seen) return null;   // 用户自己关掉了
                else continue;

                string code = ReadFailure();
                if (code != null)
                {
                    Log.Warn("Windows 沙盒启动失败，错误码 " + code);
                    return code;
                }
            }

            if (seen) return null;
            Log.Warn("Windows 沙盒启动失败：" + WatchSeconds + " 秒内没有出现沙盒窗口");
            return NoWindow;
        }

        /// <summary>
        /// 读沙盒窗口上的错误码，没有则返回 null。沙盒初始化失败既不写事件日志，
        /// 也不反映在退出码里，只显示在它自己的窗口上。跨进程查询，勿在界面线程调用。
        /// </summary>
        public static string ReadFailure()
        {
            try
            {
                int pid = FindClient();
                if (pid == 0) return null;

                var windows = AutomationElement.RootElement.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ProcessIdProperty, pid));
                foreach (AutomationElement w in windows)
                {
                    var texts = w.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text));
                    foreach (AutomationElement t in texts)
                    {
                        string code = ExtractErrorCode(t.Current.Name);
                        if (code == null) continue;
                        _failedPid = pid;
                        return code;
                    }
                }
            }
            catch (Exception ex)
            {
                // 窗口随时可能关闭或重建，读不到就等下一轮
                Log.Debug("读取沙盒窗口失败: " + ex.Message);
            }
            return null;
        }

        /// <summary>关掉停在报错界面的沙盒窗口；里面没有跑起来的系统，不会丢东西。</summary>
        public static bool CloseFailedWindow()
        {
            int pid = _failedPid;
            if (pid == 0 || FindClient() != pid) return !HasClient();
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    p.CloseMainWindow();
                    return p.WaitForExit(5000);
                }
            }
            catch (ArgumentException) { return true; }   // 已经退出
            catch (Exception ex)
            {
                Log.Warn("关闭沙盒报错窗口失败: " + ex.Message);
                return false;
            }
        }

        internal static string ExtractErrorCode(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match m = ErrorCode.Match(text);
            return m.Success ? "0x" + m.Value.Substring(2).ToUpperInvariant() : null;
        }

        /// <summary>重装沙盒功能是否可能解决这个错误。虚拟化没开、内存不足与组件无关。</summary>
        public static bool CanRepair(string code)
        {
            switch (code)
            {
                case "0x80370102":
                case "0x8007000E":
                case "0x800705AA":
                case "0x800705AF":
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>给用户看的失败说明；不能修复的附处理办法，能修复的由界面引导。</summary>
        public static string DescribeFailure(string code)
        {
            string head = code == NoWindow
                ? L.T("Windows 沙盒启动超时。")
                : string.Format(L.T("Windows 沙盒启动失败，错误代码 {0}。"), code);
            string advice = Advice(code);
            return advice == null ? head : head + "\r\n\r\n" + advice;
        }

        private static string Advice(string code)
        {
            switch (code)
            {
                case "0x80370102":   // HCS_E_HYPERV_NOT_INSTALLED
                    return L.T("请在 BIOS/UEFI 中开启 CPU 虚拟化。");
                case "0x8007000E":   // E_OUTOFMEMORY
                case "0x800705AA":   // ERROR_NO_SYSTEM_RESOURCES
                case "0x800705AF":   // ERROR_COMMITMENT_LIMIT
                    return L.T("内存不足，请关闭一些程序后重试。");
                default:
                    return null;
            }
        }

        private static int FindClient()
        {
            foreach (string name in ClientNames)
            {
                Process[] ps = Process.GetProcessesByName(name);
                try { if (ps.Length > 0) return ps[0].Id; }
                finally
                {
                    foreach (var p in ps) p.Dispose();
                }
            }
            return 0;
        }
    }
}
