using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ParaDesk.Core
{
    internal enum SandboxStep
    {
        /// <summary>没有进行中的修复。</summary>
        None,
        /// <summary>系统有待重启的更新，重启后再修复。</summary>
        RestartFirst,
        /// <summary>修复系统组件并移除沙盒功能。</summary>
        Repair,
        /// <summary>重启以完成移除。</summary>
        RestartToRemove,
        /// <summary>重新启用沙盒功能。</summary>
        Enable,
        /// <summary>重启以完成启用。</summary>
        RestartToFinish,
        /// <summary>启动一次沙盒，确认修复结果。</summary>
        Test,
        /// <summary>全部做完仍然失败，只能修复 Windows 本身。</summary>
        Unresolved,
    }

    /// <summary>
    /// 沙盒修复流程。中间要重启两三次，所以进度存在设置里，
    /// 每次启动程序时由"存下的阶段 + 是否真的重启过 + 功能是否装着"推出下一步。
    /// </summary>
    internal static class SandboxRepair
    {
        public const string StagePreRestart = "preRestart";
        public const string StageRemoved = "removed";
        /// <summary>平常的启用，没有经过修复。</summary>
        public const string StageInstalled = "installed";
        /// <summary>修复流程里的重新启用。</summary>
        public const string StageEnabled = "enabled";
        public const string StageUnresolved = "unresolved";

        private const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        private const string RunOnceValue = "ParaDeskSandboxRepair";

        private const int BootToleranceSeconds = 60;

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        public static SandboxStep Current(AppSettings s)
        {
            return Next(s.SandboxRepairStage, Rebooted(s.SandboxRepairBoot, BootTime()), FeatureInstalled());
        }

        internal static SandboxStep Next(string stage, bool rebooted, bool installed)
        {
            switch (stage)
            {
                // 只要求重启一次：有的电脑更新反复安装失败，"待重启"标记永远清不掉
                case StagePreRestart:
                    return rebooted ? SandboxStep.Repair : SandboxStep.RestartFirst;
                case StageRemoved:
                    if (!rebooted) return SandboxStep.RestartToRemove;
                    return installed ? SandboxStep.Test : SandboxStep.Enable;
                case StageInstalled:
                case StageEnabled:
                    if (!rebooted) return SandboxStep.RestartToFinish;
                    return installed ? SandboxStep.Test : SandboxStep.Enable;
                case StageUnresolved:
                    return SandboxStep.Unresolved;
                default:
                    return SandboxStep.None;
            }
        }

        /// <summary>启用成功后该进入的阶段：修复途中的启用要和首次启用区分开。</summary>
        internal static string StageAfterEnable(string stage)
        {
            return stage == StageRemoved || stage == StageEnabled ? StageEnabled : StageInstalled;
        }

        /// <summary>是否已完整修复过一轮；是的话再失败就不必重复修复。</summary>
        internal static bool AlreadyRepaired(string stage)
        {
            return stage == StageEnabled || stage == StageUnresolved;
        }

        public static void SetStage(AppSettings s, string stage)
        {
            SetStage(s, stage, BootTime());
        }

        /// <summary>boot 是该阶段完成时那次开机的时刻，用来判断之后有没有重启过。</summary>
        public static void SetStage(AppSettings s, string stage, long boot)
        {
            s.SandboxRepairStage = stage;
            s.SandboxRepairBoot = string.IsNullOrEmpty(stage) ? 0 : boot;
            SettingsStore.Save(s);
            Log.Info("[沙盒修复] 阶段 => " + (string.IsNullOrEmpty(stage) ? "(无)" : stage));
        }

        /// <summary>
        /// 本次开机的时刻（UTC 秒）。快速启动下的"关机再开机"不会重置系统计时，
        /// 而那种开机也确实不会完成组件安装，两者正好一致。
        /// </summary>
        internal static long BootTime()
        {
            var up = TimeSpan.FromMilliseconds(GetTickCount64());
            return (long)(DateTime.UtcNow - up - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        internal static bool Rebooted(long savedBoot, long currentBoot)
        {
            return currentBoot - savedBoot > BootToleranceSeconds;
        }

        private static bool FeatureInstalled()
        {
            return File.Exists(Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe"));
        }

        /// <summary>系统是否有等待重启才能完成的更新。</summary>
        public static bool RestartPending()
        {
            return KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") ||
                   KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");
        }

        private static bool KeyExists(string path)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(path)) return k != null;
            }
            catch (Exception ex)
            {
                Log.Warn("[沙盒修复] 读取待重启标记失败: " + ex.Message);
                return false;
            }
        }

        /// <summary>重启电脑，登录后自动打开一次 ParaDesk 以继续。返回错误说明，null 为成功。</summary>
        public static string Restart()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunOnceKey))
                {
                    if (k != null) k.SetValue(RunOnceValue, "\"" + AppInfo.ExecutablePath + "\"");
                }
            }
            catch (Exception ex)
            {
                // 只影响自动打开；用户手动打开程序一样能继续
                Log.Warn("[沙盒修复] 登记重启后自动打开失败: " + ex.Message);
            }

            try
            {
                // /t 0 不带强制关闭：有未保存的文档时，用户仍能取消重启
                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "shutdown.exe"),
                    Arguments = "/r /t 0",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (Process.Start(psi)) { }
                Log.Info("[沙盒修复] 用户确认重启电脑");
                return null;
            }
            catch (Exception ex)
            {
                Log.Error("[沙盒修复] 重启失败", ex);
                return ex.Message;
            }
        }
    }
}
