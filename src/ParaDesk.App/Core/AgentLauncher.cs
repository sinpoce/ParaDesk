using System;
using System.Diagnostics;
using System.Globalization;
using System.Security.Principal;
using System.Threading;

namespace ParaDesk.Core
{
    /// <summary>
    /// 分身桌面一登录完成，就把守护直接拉进那个会话。
    ///
    /// 为什么不能只靠 Run 键：子会话里 Windows 会把启动项压到登录后约一分钟才开始执行，
    /// 而 CrossDeviceResume.exe 的错误框登录后几秒内就弹出来了。
    ///
    /// 为什么用任务计划程序：普通权限的进程没法直接在别的会话里建进程
    /// （WTSQueryUserToken 要 SYSTEM），而 IRegisteredTask.RunEx 可以指定会话编号，
    /// 同一账户下不需要管理员权限。任务没有触发器，守护拉起后立即删除，不在系统里留东西。
    /// </summary>
    internal static class AgentLauncher
    {
        private const string TaskName = "ParaDeskChildAgentLaunch";

        private const int TaskCreateOrUpdate = 6;
        private const int LogonInteractiveToken = 3;
        private const int ActionExec = 0;
        private const int RunUseSessionId = 4;

        // 任务的运行结果码不可信：它变了不代表进程已经起来，刚登录时尤其如此，
        // 据此删任务会把启动一起取消。只认会话里真有守护进程，没有就重试
        private const int GiveUpMs = 60 * 1000;
        private const int StartTimeoutMs = 3000;
        private const int SettleMs = 1000;
        private const int RetryDelayMs = 500;
        private const int PollMs = 100;

        private static readonly object Gate = new object();

        public static string BuildArguments(uint sessionId)
        {
            return CrossDeviceSettings.AgentArgs + " " + sessionId.ToString(CultureInfo.InvariantCulture);
        }

        public static void LaunchAsync(uint sessionId)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (Gate) LaunchUntilAlive(sessionId);
            });
        }

        private static void LaunchUntilAlive(uint sessionId)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 1; ; i++)
            {
                if (SystemStatus.ChildSessionId() != sessionId)
                {
                    Log.Debug("会话 " + sessionId + " 已经不是当前的分身桌面，不再拉起守护");
                    return;
                }

                string why;
                try
                {
                    if (IsAlive(sessionId))
                    {
                        Log.Debug("会话 " + sessionId + " 里已有子会话守护");
                        return;
                    }
                    bool started = Launch(sessionId, out why);
                    if (started)
                    {
                        Thread.Sleep(SettleMs);
                        started = IsAlive(sessionId);
                        if (!started) why = "守护进程启动后很快退出了";
                    }
                    if (started)
                    {
                        Log.Info("已在分身桌面（会话 " + sessionId + "）里拉起守护，第 " + i + " 次，用时 " + clock.ElapsedMilliseconds + " 毫秒");
                        return;
                    }
                }
                catch (Exception ex) { why = ex.Message; }

                if (clock.ElapsedMilliseconds >= GiveUpMs)
                {
                    Log.Warn("未能直接拉起子会话守护，改由系统启动项拉起: " + why);
                    return;
                }
                Log.Debug("第 " + i + " 次拉起子会话守护没有成功，稍后重试: " + why);
                Thread.Sleep(RetryDelayMs);
            }
        }

        /// <summary>主程序不会在子会话里常驻，那里的同名进程就是守护。</summary>
        private static bool IsAlive(uint sessionId)
        {
            bool found = false;
            foreach (Process p in Process.GetProcessesByName(AppInfo.ProductName))
            {
                using (p)
                {
                    try { if (p.SessionId == sessionId) found = true; }
                    catch { }   // 刚好退出了
                }
            }
            return found;
        }

        private static bool Launch(uint sessionId, out string why)
        {
            Type type = Type.GetTypeFromProgID("Schedule.Service", true);
            dynamic service = Activator.CreateInstance(type);
            service.Connect();
            dynamic folder = service.GetFolder("\\");

            dynamic def = service.NewTask(0);
            using (var me = WindowsIdentity.GetCurrent()) def.Principal.UserId = me.Name;
            def.Principal.LogonType = LogonInteractiveToken;
            def.Settings.DisallowStartIfOnBatteries = false;
            def.Settings.StopIfGoingOnBatteries = false;
            def.Settings.ExecutionTimeLimit = "PT0S";   // 守护要一直运行到会话注销，不能被默认的 72 小时限制结束
            def.Settings.Priority = 5;
            def.Settings.Hidden = true;

            dynamic action = def.Actions.Create(ActionExec);
            action.Path = AppInfo.ExecutablePath;
            action.Arguments = BuildArguments(sessionId);

            dynamic task = folder.RegisterTaskDefinition(TaskName, def, TaskCreateOrUpdate, null, null, LogonInteractiveToken, null);
            try
            {
                task.RunEx(null, RunUseSessionId, (int)sessionId, null);
                // RunEx 只是排队。任务要等进程出现后才能删，删早了可能把还没起来的启动一起取消
                for (int waited = 0; waited < StartTimeoutMs; waited += PollMs)
                {
                    Thread.Sleep(PollMs);
                    if (IsAlive(sessionId)) { why = null; return true; }
                }
                why = string.Format("任务状态 {0}，结果 0x{1:X8}", (int)task.State, (int)task.LastTaskResult);
                return false;
            }
            finally
            {
                try { folder.DeleteTask(TaskName, 0); }
                catch (Exception ex) { Log.Debug("删除临时任务失败: " + ex.Message); }
            }
        }
    }
}
