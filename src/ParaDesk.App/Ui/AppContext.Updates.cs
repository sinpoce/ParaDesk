using System;
using System.Windows;
using ParaDesk.Core;

namespace ParaDesk.Ui
{
    internal partial class AppContext
    {
        internal void NotifyUpdateResult(string[] args)
        {
            bool? installed = AutoUpdater.RestartResult(args);
            if (!installed.HasValue) return;
            string message = installed.Value
                ? string.Format(L.T("更新完成，当前版本 {0}"), AppInfo.Version)
                : L.T("更新失败，请重试");
            if (_main != null && _main.IsVisible)
                _main.ShowUpdateResult(installed.Value, message);
            else
                _tray.Notify(AppInfo.ProductName, message, installed.Value
                    ? System.Windows.Forms.ToolTipIcon.Info : System.Windows.Forms.ToolTipIcon.Warning);
        }

        internal bool TryInstallUpdate(string folder, UpdateInfo approved)
        {
            if (IsExiting || UpdateBusy() || AutoUpdater.OtherInstance(AppInfo.ExecutablePath)) return false;
            if (!SettingsStore.Save(_settings)) throw new InvalidOperationException("Settings save failed");
            bool hidden = _main == null || !_main.IsVisible || _main.WindowState == WindowState.Minimized;
            AutoUpdater.StartHelper(folder, hidden, approved);
            BeginExit();
            return true;
        }

        private bool UpdateBusy()
        {
            if (DesktopAttached || IsRecording || _rolloverTarget != null || SetupRunning || SandboxBusy ||
                _exitConfirming || _autoStartTimer != null || _reattachTimer != null || _pendingReplies.Count != 0 ||
                _saveTimer.Enabled || SystemStatus.HasChildSession()) return true;
            if (Application.Current != null)
                foreach (Window w in Application.Current.Windows)
                    if (w.IsVisible && (w != _main || !w.IsEnabled)) return true;
            return false;
        }
    }
}
