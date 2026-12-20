using System;
using System.Runtime.Serialization;
using System.ServiceProcess;
using System.Text;
using Microsoft.Win32;
using ParaDesk.Native;

namespace ParaDesk.Core
{
    [DataContract]
    internal class EnvironmentReport
    {
        [DataMember(Name = "editionId", Order = 1)] public string EditionId;
        [DataMember(Name = "buildNumber", Order = 2)] public string BuildNumber;
        [DataMember(Name = "isHomeEdition", Order = 3)] public bool IsHomeEdition;
        [DataMember(Name = "childSessionsEnabled", Order = 4)] public bool ChildSessionsEnabled;
        [DataMember(Name = "termServiceRunning", Order = 5)] public bool TermServiceRunning;
        [DataMember(Name = "rdpListenerEnabled", Order = 6)] public bool RdpListenerEnabled;
        [DataMember(Name = "rdpControlRegistered", Order = 7)] public bool RdpControlRegistered;
        [DataMember(Name = "insideChildSession", Order = 8)] public bool InsideChildSession;
        [DataMember(Name = "childSessionId", Order = 9)] public uint ChildSessionId;
        [DataMember(Name = "transportStatus", Order = 10)] public int TransportStatus;
        [DataMember(Name = "transportPipe", Order = 11)] public string TransportPipe;

        [DataMember(Name = "transportReady", Order = 12)]
        public bool TransportReady { get { return HasExistingSession || TransportStatus == 0; } private set { } }

        [DataMember(Name = "hasExistingSession", Order = 17)]
        public bool HasExistingSession
        {
            get { return ChildSessionId != 0 && ChildSessionId != NativeMethods.NoChildSession; }
            private set { }
        }

        [DataMember(Name = "transportProbed", Order = 18)] public bool TransportProbed;

        [DataMember(Name = "readyToStart", Order = 13)]
        public bool ReadyToStart
        {
            get
            {
                return !IsHomeEdition && !InsideChildSession && RdpControlRegistered
                       && !SetupIncomplete && TransportReady;
            }
            private set { }
        }

        /// <summary>
        /// 这台机器根本跑不了，配置也救不回来（版本不支持、缺系统组件、人在分身桌面里）。
        /// 与 ReadyToStart 之间还夹着"能配好、只是还没配"这一档，
        /// 两者不能混为一谈——后者不该把「启动桌面」按钮变灰。
        /// </summary>
        [DataMember(Name = "blocked", Order = 14)]
        public bool Blocked
        {
            get { return IsHomeEdition || !RdpControlRegistered || InsideChildSession; }
            private set { }
        }

        [DataMember(Name = "needsSetup", Order = 15)]
        public bool NeedsSetup
        {
            get { return !Blocked && SetupIncomplete; }
            private set { }
        }

        private bool SetupIncomplete
        {
            get { return !ChildSessionsEnabled || !RdpListenerEnabled || !TermServiceRunning; }
        }

        [DataMember(Name = "nextAction", Order = 16)]
        public string NextAction
        {
            get
            {
                if (IsHomeEdition) return L.T("Windows 家庭版不支持子会话，请使用专业版及以上，或改用虚拟机桌面。");
                if (InsideChildSession) return L.T("请在主桌面上运行本程序（当前似乎在分身桌面内）。");
                if (!RdpControlRegistered) return L.T("系统缺少远程桌面客户端控件，无法运行。");
                if (SetupIncomplete)
                    return L.T("点「启动桌面」即可自动完成配置（需要一次管理员授权）。");
                if (!TransportReady)
                {
                    if (unchecked((uint)TransportStatus) == 0x800706BA)
                        return L.T("子会话服务暂不可用。若刚完成配置，请保存工作后重启电脑。");
                    return L.T("子会话通道不可用：") + SystemStatus.DescribeTransportError(TransportStatus) + L.T("。请查看诊断日志。");
                }
                return null;
            }
            private set { }
        }
    }

    internal static class SystemStatus
    {
        public static bool ChildSessionsEnabled()
        {
            bool e;
            return NativeMethods.WTSIsChildSessionsEnabled(out e) && e;
        }

        public static uint ChildSessionId()
        {
            uint id;
            if (!NativeMethods.WTSGetChildSessionId(out id)) return NativeMethods.NoChildSession;
            return id;
        }

        public static bool HasChildSession()
        {
            uint id = ChildSessionId();
            return id != NativeMethods.NoChildSession && id != 0;
        }

        /// <summary>
        /// 判断自身是否运行在子会话中（SM_REMOTESESSION 在部分配置下会漏报）。
        ///
        /// WTSGetChildSessionId 查的是"调用者所在会话的子会话"，在子会话内部调用得到的是"没有"，
        /// 不能只靠它。主程序在主会话里查到的编号会写进 state.json，这里拿它来对：
        /// 要求写它的主程序还活着、而且在另一个会话里，免得重启后会话编号被复用时误判。
        /// </summary>
        public static bool InsideChildSession()
        {
            uint mySession;
            if (!NativeMethods.ProcessIdToSessionId(NativeMethods.GetCurrentProcessId(), out mySession))
                return false;
            uint childId = ChildSessionId();
            if (childId != NativeMethods.NoChildSession && childId != 0 && childId == mySession) return true;
            if (mySession == NativeMethods.WTSGetActiveConsoleSessionId()) return false;   // 子会话不会是控制台会话

            DesktopStateSnapshot s = StateFile.TryRead();
            return s != null && StateMatchesChild(mySession, s, SessionOfParaDesk(s.Pid));
        }

        internal static bool StateMatchesChild(uint mySession, DesktopStateSnapshot s, int ownerSession)
        {
            return s.Running && s.ChildSessionExists && s.ChildSessionId == mySession
                && ownerSession >= 0 && ownerSession != mySession;
        }

        private static int SessionOfParaDesk(int pid)
        {
            try
            {
                using (var p = System.Diagnostics.Process.GetProcessById(pid))
                    return string.Equals(p.ProcessName, AppInfo.ProductName, StringComparison.OrdinalIgnoreCase) ? p.SessionId : -1;
            }
            catch { return -1; }   // 进程已经不在了
        }

        private static string _editionId;
        private static string _buildNumber;

        private const string CurrentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

        public static string EditionId()
        {
            string v = _editionId;
            if (v != null) return v;
            v = ReadHklm(CurrentVersionKey, "EditionID");
            if (v.Length > 0) _editionId = v;
            return v;
        }

        public static string BuildNumber()
        {
            string v = _buildNumber;
            if (v != null) return v;
            v = ReadHklm(CurrentVersionKey, "CurrentBuild");
            if (v.Length > 0) _buildNumber = v;
            return v;
        }

        /// <summary>家庭版 EditionID 以 Core 开头。不可用 ProductName——Win11 上它仍写 "Windows 10"。</summary>
        public static bool IsHomeEdition()
        {
            string e = EditionId();
            return e != null && e.StartsWith("Core", StringComparison.OrdinalIgnoreCase);
        }

        public static bool RdpListenerEnabled()
        {
            try
            {
                object v = Registry.GetValue(
                    @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server",
                    "fDenyTSConnections", 1);
                return v != null && Convert.ToInt32(v) == 0;
            }
            catch { return false; }
        }

        public static bool TermServiceRunning()
        {
            try
            {
                using (var sc = new ServiceController("TermService"))
                    return sc.Status == ServiceControllerStatus.Running;
            }
            catch { return false; }
        }

        public static bool RdpControlRegistered()
        {
            try
            {
                using (var k = Registry.ClassesRoot.OpenSubKey(
                    @"CLSID\{A0C63C30-F08D-4AB4-907C-34905D770C7D}"))
                    return k != null;
            }
            catch { return false; }
        }

        /// <summary>自检子会话通道。0=可用。这是启动前最可靠的就绪判据。</summary>
        public static int ProbeTransport(out string pipePath)
        {
            pipePath = "";
            try
            {
                var sb = new StringBuilder(0x80);
                int status = NativeMethods.WinStationCreateChildSessionTransport(sb, 0x80);
                if (status == 0) pipePath = sb.ToString();
                return status;
            }
            catch (Exception ex)
            {
                Log.Error("通道自检异常", ex);
                return -1;
            }
        }

        public static string DescribeTransportError(int status)
        {
            switch (unchecked((uint)status))
            {
                case 0: return L.T("通道可用");
                case 0x800706BA: return L.T("RPC 服务不可用");
                case 0x800700B7: return L.T("通道已存在");
                case 0x80070005: return L.T("拒绝访问");
                default: return L.T("错误码 0x") + status.ToString("X8");
            }
        }

        private static readonly object CacheSync = new object();
        private static EnvironmentReport _cached;
        private static DateTime _cachedAt;

        /// <summary>
        /// 带缓存的环境检查，供界面高频刷新使用。
        ///
        /// 必须有这一层：Check() 内部会调 ProbeTransport，而它**真的会创建一个
        /// 子会话传输通道**——那是有副作用的调用，绝不能由每秒一次的界面刷新触发。
        /// 状态改变时（配置完成、桌面启停）调 Invalidate() 立即失效。
        /// </summary>
        public static EnvironmentReport CheckCached(int ttlSeconds = 10)
        {
            lock (CacheSync)
            {
                if (_cached != null && (DateTime.UtcNow - _cachedAt).TotalSeconds < ttlSeconds)
                    return _cached;
            }

            var fresh = Check();
            lock (CacheSync)
            {
                _cached = fresh;
                _cachedAt = DateTime.UtcNow;
            }
            return fresh;
        }

        /// <summary>状态可能已变，下次读取重新探测。</summary>
        public static void Invalidate()
        {
            lock (CacheSync) { _cached = null; }
        }

        /// <summary>只读环境信息。未创建传输通道，不能用来判定连接是否一定成功。</summary>
        internal static EnvironmentReport Inspect()
        {
            var r = new EnvironmentReport();
            r.EditionId = EditionId();
            r.BuildNumber = BuildNumber();
            r.IsHomeEdition = IsHomeEdition();
            r.ChildSessionsEnabled = ChildSessionsEnabled();
            r.TermServiceRunning = TermServiceRunning();
            r.RdpListenerEnabled = RdpListenerEnabled();
            r.RdpControlRegistered = RdpControlRegistered();
            r.InsideChildSession = InsideChildSession();
            r.ChildSessionId = ChildSessionId();
            r.TransportPipe = "";
            r.TransportStatus = r.HasExistingSession ? 0 : -1;
            return r;
        }

        /// <summary>完整检查（含有副作用的通道探测）。高频路径请用 CheckCached。</summary>
        public static EnvironmentReport Check()
        {
            var r = Inspect();
            // A live child already proves service availability; creating another
            // transport can return ERROR_ALREADY_EXISTS.
            if (!r.HasExistingSession && !r.Blocked && !r.NeedsSetup)
            {
                string pipe;
                r.TransportStatus = ProbeTransport(out pipe);
                r.TransportPipe = pipe;
                r.TransportProbed = true;
            }
            return r;
        }

        private static string ReadHklm(string subKey, string name)
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_LOCAL_MACHINE\" + subKey, name, "");
                return v == null ? "" : v.ToString();
            }
            catch { return ""; }
        }
    }
}
