using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace ParaDesk.Core
{
    internal enum UpdateKind { Unregistered, User, Machine }

    internal static class AutoUpdater
    {
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{8F3A2C51-6E4D-4B7A-9C15-2D8E7F0A5B34}_is1";
        private const string Helper = "ParaDesk.Update.exe";
        private const int MaxBytes = 128 * 1024 * 1024;
        // 镜像上的固定文件名，也是下载到本地后的文件名。
        internal const string Installer = "ParaDesk-Setup.exe";
        // GitHub Release 上的文件名带版本号。
        internal static string ReleaseFile(string version) => "ParaDesk-" + version + "-Setup.exe";
        private static string Cache => Path.Combine(AppInfo.DataDir, "Updates");

        internal static UpdateKind Detect(string directory)
        {
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            {
                using (var root = RegistryKey.OpenBaseKey(hive, view))
                using (var key = root.OpenSubKey(UninstallKey))
                {
                    if (key != null && RunKeyStore.SamePath(directory, key.GetValue("InstallLocation") as string))
                        return hive == RegistryHive.LocalMachine ? UpdateKind.Machine : UpdateKind.User;
                }
            }

            return UpdateKind.Unregistered;
        }

        internal static ReleaseAsset Select(UpdateInfo info)
        {
            return info != null && info.IsNewer ? FindInstaller(info) : null;
        }

        internal static ReleaseAsset FindInstaller(UpdateInfo info)
        {
            if (info == null || info.Assets == null) return null;
            Version version;
            if (!Version.TryParse(info.LatestVersion, out version) || version.Build < 0 || version.Revision >= 0 ||
                info.Tag != "v" + version.ToString(3)) return null;
            string name = ReleaseFile(version.ToString(3));
            if (!Array.Exists(info.Assets, a => a != null && a.Name == name)) name = Installer;
            ReleaseAsset selected = null;
            foreach (var asset in info.Assets)
            {
                if (asset == null || asset.Name != name) continue;
                if (selected != null || asset.State != "uploaded" || asset.Size <= 0 || asset.Size > MaxBytes ||
                    !Regex.IsMatch(asset.Digest ?? "", @"\Asha256:[0-9a-fA-F]{64}\z")) return null;
                selected = asset;
            }
            return selected;
        }

        internal static bool MatchesApproval(UpdateInfo info, string tag, string digest)
        {
            var asset = Select(info);
            return asset != null && info.Tag == tag && string.Equals(asset.Digest, digest, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool TrustedDownload(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort &&
                uri.UserInfo.Length == 0 && (uri.Host == "github.com" || uri.Host == "release-assets.githubusercontent.com"
                || uri.Host == "objects.githubusercontent.com");
        }

        private static void Download(string tag, ReleaseAsset asset, string path, CancellationToken cancel, Action<int> report)
        {
            // Both attempts must match the exact size and SHA-256 approved by the user.
            var primary = new Uri(UpdateChecker.MirrorInstaller);
            var secondary = new Uri(UpdateChecker.ReleasesPage + "/download/" + tag + "/" + ReleaseFile(tag.Substring(1)));
            using (var budget = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                budget.CancelAfter(TimeSpan.FromSeconds(20));
                try
                {
                    DownloadFrom(primary, asset, path, budget.Token, report);
                    return;
                }
                catch (Exception ex) when (!cancel.IsCancellationRequested &&
                    (ex is WebException || ex is IOException || ex is InvalidDataException ||
                     ex is OperationCanceledException || ex is TimeoutException))
                {
                    (ex as WebException)?.Response?.Close();
                    Log.Warn("Cloudflare 下载失败，改用 GitHub：" + ex.Message);
                }
            }
            cancel.ThrowIfCancellationRequested();
            // The first attempt may have written an incomplete file in our private stage.
            File.Delete(path);
            report?.Invoke(0);
            DownloadFrom(secondary, asset, path, cancel, report);
        }

        private static void DownloadFrom(Uri uri, ReleaseAsset asset, string path, CancellationToken cancel, Action<int> report)
        {
            bool mirror = uri.AbsoluteUri == UpdateChecker.MirrorInstaller;
            for (int hop = 0; hop < 5 && (mirror || TrustedDownload(uri)); hop++)
            {
                cancel.ThrowIfCancellationRequested();
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.AllowAutoRedirect = false;
                request.UserAgent = "ParaDesk/" + AppInfo.Version;
                request.Timeout = request.ReadWriteTimeout = mirror ? 6000 : 30000;
                using (cancel.Register(request.Abort))
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    int status = (int)response.StatusCode;
                    if (status == 301 || status == 302 || status == 303 || status == 307 || status == 308)
                    {
                        Uri next;
                        if (mirror || !Uri.TryCreate(uri, response.Headers["Location"], out next))
                            throw new InvalidDataException("Unexpected release redirect");
                        uri = next;
                        continue;
                    }
                    if (status != 200 || response.ContentLength >= 0 && response.ContentLength != asset.Size)
                        throw new InvalidDataException("Unexpected update response");
                    using (var input = response.GetResponseStream())
                    using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                    {
                        CopyExact(input, file, asset.Size, cancel, report);
                        Verify(file, asset);
                    }
                    return;
                }
            }
            throw new InvalidDataException("Untrusted release redirect");
        }

        internal static void CopyExact(Stream input, Stream output, long expected, CancellationToken cancel, Action<int> report)
        {
            if (expected <= 0 || expected > MaxBytes) throw new InvalidDataException("Invalid size");
            var buffer = new byte[65536];
            long written = 0;
            int last = 0;
            while (true)
            {
                cancel.ThrowIfCancellationRequested();
                int count = input.Read(buffer, 0, buffer.Length);
                if (count == 0) break;
                if (written + count > expected) throw new InvalidDataException("Update exceeds declared size");
                output.Write(buffer, 0, count);
                written += count;
                int percent = (int)(written * 100 / expected);
                if (percent > last && percent < 100)
                {
                    last = percent;
                    report?.Invoke(percent);
                }
            }
            if (written != expected) throw new EndOfStreamException();
            report?.Invoke(100);
        }

        private static string Digest(Stream stream)
        {
            stream.Position = 0;
            using (var sha = SHA256.Create())
                return "sha256:" + BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        internal static void Verify(Stream stream, ReleaseAsset asset)
        {
            if (stream.Length != asset.Size || !string.Equals(Digest(stream), asset.Digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Update digest mismatch");
            stream.Position = 0;
        }

        internal static string Prepare(UpdateInfo info, CancellationToken token, Action<int> report)
        {
            CleanOldDownloads();
            var asset = Select(info);
            if (asset == null) throw new InvalidDataException("Missing or invalid release asset");
            token.ThrowIfCancellationRequested();
            string folder = Path.Combine(Cache, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Download(info.Tag, asset, Path.Combine(folder, Installer), token, report);
                token.ThrowIfCancellationRequested();
                File.Copy(AppInfo.ExecutablePath, Path.Combine(folder, Helper));
                Log.Info("更新包已校验 " + info.LatestVersion);
                return folder;
            }
            catch { Discard(folder); throw; }
        }

        private static void CleanOldDownloads()
        {
            if (!Directory.Exists(Cache)) return;
            foreach (string folder in Directory.GetDirectories(Cache))
                if (Directory.GetLastWriteTimeUtc(folder) < DateTime.UtcNow.AddDays(-1)) Discard(folder);
        }

        private static bool IsStage(string folder)
        {
            Guid id;
            return !string.IsNullOrEmpty(folder) && Guid.TryParseExact(Path.GetFileName(folder), "N", out id) &&
                RunKeyStore.SamePath(Path.GetDirectoryName(folder), Cache) &&
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0;
        }

        internal static void Discard(string folder)
        {
            try
            {
                if (!IsStage(folder)) return;
                foreach (string path in Directory.GetFiles(folder))
                    if (Path.GetFileName(path) == Helper || Path.GetFileName(path).StartsWith("ParaDesk-", StringComparison.Ordinal))
                        File.Delete(path);
                Directory.Delete(folder, false);
            }
            catch (Exception ex) { Log.Debug("清理更新缓存: " + ex.Message); }
        }

        internal static bool OtherInstance(string exe)
        {
            using (var self = Process.GetCurrentProcess())
            foreach (var process in Process.GetProcessesByName("ParaDesk"))
            using (process)
            {
                if (process.Id == self.Id) continue;
                try { if (RunKeyStore.SamePath(process.MainModule.FileName, exe)) return true; }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
            return false;
        }

        [DataContract]
        private sealed class Job
        {
            [DataMember] public int Parent;
            [DataMember] public string Target;
            [DataMember] public bool Minimized;
            [DataMember] public string Tag;
            [DataMember] public string Digest;
        }

        internal static void StartHelper(string folder, bool minimized, UpdateInfo approved)
        {
            if (!IsStage(folder)) throw new InvalidDataException();
            string helper = Path.Combine(folder, Helper);
            using (var source = File.OpenRead(AppInfo.ExecutablePath))
            using (var copy = File.OpenRead(helper))
            using (var self = Process.GetCurrentProcess())
            {
                if (Digest(source) != Digest(copy)) throw new InvalidDataException("Update helper changed");
                var job = new Job { Parent = self.Id, Target = AppInfo.ExecutablePath, Minimized = minimized,
                    Tag = approved.Tag, Digest = Select(approved).Digest };
                using (var child = Process.Start(new ProcessStartInfo(helper, "--apply-update")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder, RedirectStandardInput = true
                }))
                using (var input = child.StandardInput)
                    input.WriteLine(ControlProtocol.ToJson(job));
            }
        }

        // Older helpers only sent the flag, with no confirmed installation result.
        internal static bool? RestartResult(string[] args)
        {
            int index = Array.FindIndex(args, a => string.Equals(a, "--after-update", StringComparison.OrdinalIgnoreCase));
            if (index < 0 || index + 1 >= args.Length) return null;
            string result = args[index + 1];
            if (result == "failed") return false;
            if (string.IsNullOrEmpty(result) || !result.StartsWith("v", StringComparison.Ordinal)) return null;
            return result == "v" + AppInfo.Version;
        }

        // This is a private copy of the current executable, outside the directory being updated.
        // Recheck both sources as needed and require the version and digest the user approved.
        internal static int RunHelper()
        {
            Log.ProcessTag = "update";
            string folder = Path.GetDirectoryName(AppInfo.ExecutablePath);
            string target = null;
            bool minimized = false;
            string result = "failed";
            try
            {
                if (Path.GetFileName(AppInfo.ExecutablePath) != Helper || !IsStage(folder)) return ExitCodes.Usage;
                Job job;
                using (var input = new StreamReader(Console.OpenStandardInput(), System.Text.Encoding.UTF8))
                    job = ControlProtocol.FromJson<Job>(input.ReadLine());
                if (job == null || !Path.IsPathRooted(job.Target) || Path.GetFileName(job.Target) != "ParaDesk.exe")
                    return ExitCodes.Usage;
                string directory = Path.GetDirectoryName(job.Target);
                using (var original = File.OpenRead(job.Target))
                using (var helper = File.OpenRead(AppInfo.ExecutablePath))
                    if (Digest(original) != Digest(helper)) return ExitCodes.Failed;
                try
                {
                    using (var parent = Process.GetProcessById(job.Parent))
                        if (!parent.WaitForExit(60000)) return ExitCodes.Failed;
                }
                catch (ArgumentException) { } // parent already exited
                if (OtherInstance(job.Target)) return ExitCodes.Failed;
                target = job.Target;
                minimized = job.Minimized;
                var kind = Detect(directory);
                string error;
                var info = UpdateChecker.FetchLatest(out error);
                var asset = Select(info);
                if (!MatchesApproval(info, job.Tag, job.Digest)) throw new InvalidDataException(error ?? "Approved update changed");
                string package = Path.Combine(folder, Installer);
                using (var input = File.OpenRead(package))
                {
                    Verify(input, asset);
                    if (OtherInstance(target) || SystemStatus.HasChildSession()) return ExitCodes.Failed;
                    UpdateSignature.Check(target, package);
                    string scope = kind == UpdateKind.Machine ? "/ALLUSERS" : "/CURRENTUSER";
                    // Only an existing registered install may be updated unattended.
                    string options = kind == UpdateKind.Unregistered ? "" :
                        scope + " /SP- /SILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS /DIR=\"" + directory + "\"";
                    using (var setup = Process.Start(new ProcessStartInfo(package, options) { UseShellExecute = true, WorkingDirectory = folder }))
                    {
                        setup.WaitForExit();
                        if (setup.ExitCode != 0) throw new IOException("Setup exit " + setup.ExitCode);
                    }
                    if (kind == UpdateKind.Unregistered) target = null;
                }
                if (target != null && System.Reflection.AssemblyName.GetAssemblyName(target).Version.ToString(3) != info.LatestVersion)
                    throw new InvalidDataException("Installed version does not match the approved update");
                result = info.Tag;
                Log.Info("已更新到 " + info.LatestVersion);
                return ExitCodes.Ok;
            }
            catch (Exception ex) { Log.Error("安装更新失败", ex); return ExitCodes.Failed; }
            finally
            {
                if (target != null)
                {
                    try
                    {
                        if (!OtherInstance(target) && File.Exists(target))
                            Process.Start(new ProcessStartInfo(target, "--after-update " + result + (minimized ? " --minimized" : ""))
                            { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(target) });
                    }
                    catch (Exception ex) { Log.Error("更新后重启失败", ex); }
                }
            }
        }

    }
}
