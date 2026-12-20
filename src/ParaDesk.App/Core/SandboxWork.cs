using System;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace ParaDesk.Core
{
    /// <summary>
    /// 沙盒提权操作（启用 / 修复）的"正在进行"标记和结果。
    ///
    /// 修复要十几分钟到半小时，期间主程序可能被退出再打开。操作在提权子进程里，不会跟着停，
    /// 所以两件事都不能只靠主程序记着：
    ///   · 是否在进行——看提权进程持有的命名互斥体，进程无论怎么结束它都会消失；
    ///   · 做完没有——提权进程把结果写进日志目录，主程序下次看到时再记入设置。
    /// </summary>
    internal sealed class SandboxWork
    {
        public const string Enable = "enable";
        public const string Repair = "repair";

        private const string MutexName = @"Global\ParaDeskSandboxWork";
        private const string FileName = "sandbox-result.txt";

        public string Kind;
        public bool Ok;
        /// <summary>做完时那次开机的时刻。主程序可能重启之后才看到结果，不能用看到时的值。</summary>
        public long Boot;

        private static string FilePath { get { return Path.Combine(Log.Dir, FileName); } }

        public static bool IsRunning()
        {
            try
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(MutexName, MutexRights.Synchronize, out m)) return false;
                m.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; }   // 打不开也说明它存在
            catch (Exception ex)
            {
                Log.Debug("[沙盒] 查询进行中标记失败: " + ex.Message);
                return false;
            }
        }

        /// <summary>由提权进程调用：标记进行中，执行，再写下结果。</summary>
        public static int Run(string kind, Func<int> work, Func<int, bool> succeeded, int busyCode)
        {
            var acl = new MutexSecurity();
            acl.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
                MutexRights.Synchronize, AccessControlType.Allow));
            acl.AddAccessRule(new MutexAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
                MutexRights.FullControl, AccessControlType.Allow));

            bool created = false;
            Mutex mutex = null;
            try { mutex = new Mutex(false, MutexName, out created, acl); }
            catch (UnauthorizedAccessException) { }   // 别的进程已经建了，而且不许我们完全打开
            using (mutex)
            {
                if (!created)
                {
                    Log.Warn("[沙盒] 已有启用或修复在进行，不再重复启动");
                    return busyCode;
                }
                SandboxProgress.MarkStarted();
                int code = work();
                new SandboxWork { Kind = kind, Ok = succeeded(code), Boot = SandboxRepair.BootTime() }.Write();
                return code;
            }
        }

        public string Format()
        {
            return Kind + " " + (Ok ? "ok" : "failed") + " " + Boot.ToString(CultureInfo.InvariantCulture);
        }

        public static SandboxWork Parse(string text)
        {
            string[] f = (text ?? "").Trim().Split(' ');
            long boot;
            if (f.Length != 3 || (f[0] != Enable && f[0] != Repair) || (f[1] != "ok" && f[1] != "failed")
                || !long.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out boot)) return null;
            return new SandboxWork { Kind = f[0], Ok = f[1] == "ok", Boot = boot };
        }

        private void Write()
        {
            try { File.WriteAllText(FilePath, Format(), Encoding.ASCII); }
            catch (Exception ex) { Log.Warn("[沙盒] 写结果失败: " + ex.Message); }
        }

        /// <summary>取走结果：读到后即删除，保证只处理一次。没有则返回 null。</summary>
        public static SandboxWork Take()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                SandboxWork w = Parse(File.ReadAllText(FilePath, Encoding.ASCII));
                File.Delete(FilePath);
                return w;
            }
            catch (Exception ex)
            {
                Log.Warn("[沙盒] 读取结果失败: " + ex.Message);
                return null;
            }
        }

        /// <summary>把结果记入设置里的修复阶段。失败时阶段不变，用户可以再试。</summary>
        public void Apply(AppSettings s)
        {
            if (!Ok) return;
            SandboxRepair.SetStage(s, Kind == Repair
                ? SandboxRepair.StageRemoved
                : SandboxRepair.StageAfterEnable(s.SandboxRepairStage), Boot);
        }
    }
}
