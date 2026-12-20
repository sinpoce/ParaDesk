using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using ParaDesk.Core;

namespace ParaDesk.Shell
{
    internal partial class MainWindow
    {
        private UpdateInfo _offeredUpdate;
        private CancellationTokenSource _updateCancellation;

        internal void ShowUpdateResult(bool success, string message)
        {
            ShowBar(UpdateResultBar, success ? global::Wpf.Ui.Controls.InfoBarSeverity.Success
                : global::Wpf.Ui.Controls.InfoBarSeverity.Error, message, "");
            UpdateResultBar.IsOpen = true;
        }

        private void ShowDownloadProgress(int percent)
        {
            UpdateProgress.Value = percent;
            SetUpdateStatus(percent == 100 ? L.T("正在校验更新…") :
                string.Format(L.T("正在下载更新… {0}%"), percent));
        }

        private void SetUpdateStatus(string status)
        {
            UpdateStatus.Text = status;
            UpdateStatus.Visibility = string.IsNullOrEmpty(status) ? Visibility.Collapsed : Visibility.Visible;
            BtnInstallUpdate.Visibility = _offeredUpdate == null ? Visibility.Collapsed : Visibility.Visible;
            bool canCheck = _offeredUpdate == null && _updateCancellation == null;
            BtnCheckUpdate.Visibility = canCheck ? Visibility.Visible : Visibility.Collapsed;
            BtnSkipUpdate.Visibility = canCheck ? Visibility.Collapsed : Visibility.Visible;
            BtnSkipUpdate.Content = L.T(_updateCancellation == null ? "稍后" : "取消");
        }

        private async void OnCheckUpdate(object sender, RoutedEventArgs e)
        {
            if (!BtnCheckUpdate.IsEnabled || _offeredUpdate != null || _updateCancellation != null) return;
            UpdateResultBar.IsOpen = false;
            BtnCheckUpdate.IsEnabled = false;
            SetUpdateStatus(L.T("正在检查…"));
            try
            {
                var info = await Task.Run(() =>
                {
                    string error;
                    var found = UpdateChecker.FetchLatest(out error);
                    if (found == null) throw new InvalidOperationException(error);
                    return found;
                });
                if (_closed || _app.IsExiting) return;
                if (!info.IsNewer) SetUpdateStatus(L.T("已是最新版本"));
                else if (AutoUpdater.Select(info) == null) SetUpdateStatus(L.T("安装包暂不可用"));
                else
                {
                    _offeredUpdate = info;
                    SetUpdateStatus(string.Format(L.T("发现新版本 {0}"), info.LatestVersion));
                }
            }
            catch (Exception ex)
            {
                Log.Error("检查更新失败", ex);
                if (!_closed) SetUpdateStatus(L.T("检查更新失败"));
            }
            finally { if (!_closed) BtnCheckUpdate.IsEnabled = true; }
        }

        private void OnSkipUpdate(object sender, RoutedEventArgs e)
        {
            if (_updateCancellation != null) _updateCancellation.Cancel();
            else
            {
                _offeredUpdate = null;
                SetUpdateStatus("");
            }
        }

        private async void OnInstallUpdate(object sender, RoutedEventArgs e)
        {
            if (_offeredUpdate == null || _updateCancellation != null || _app.IsExiting) return;
            var approved = _offeredUpdate;
            _offeredUpdate = null;
            using (var source = new CancellationTokenSource())
            {
                _updateCancellation = source;
                UpdateProgress.Visibility = Visibility.Visible;
                ShowDownloadProgress(0);
                string folder = null;
                string status = "";
                try
                {
                    Action<int> report = percent => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_closed && _updateCancellation == source && folder == null && !source.IsCancellationRequested)
                            ShowDownloadProgress(percent);
                    }));
                    folder = await Task.Run(() => AutoUpdater.Prepare(approved, source.Token, report), source.Token);
                    UpdateProgress.Value = 100;
                    SetUpdateStatus(L.T("正在安装更新…"));
                    while (!_closed && !_app.IsExiting && !source.IsCancellationRequested)
                    {
                        if (_app.TryInstallUpdate(folder, approved))
                        {
                            folder = null; // the helper now owns the staged installer
                            return;
                        }
                        SetUpdateStatus(L.T("下载完成，等待桌面、录制或其他任务结束…"));
                        await Task.Delay(3000, source.Token);
                    }
                }
                catch (Exception) when (source.IsCancellationRequested) { }
                catch (Exception ex)
                {
                    Log.Error("更新失败", ex);
                    status = L.T("更新失败，请重试");
                }
                finally
                {
                    _updateCancellation = null;
                    UpdateProgress.Visibility = Visibility.Collapsed;
                    if (folder != null) AutoUpdater.Discard(folder);
                    if (!_closed && !_app.IsExiting) SetUpdateStatus(status);
                }
            }
        }
    }
}
