using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ParaDesk.Core
{
    /// <summary>
    /// 沙盒启用 / 修复的进度。实际干活的是提权子进程，它和主窗口不在同一个进程，
    /// 也没法把标准输出接回来（runas 必须走 ShellExecute），所以经日志目录里的小文件传递。
    /// 进度只影响显示：读写失败一律忽略，不能耽误修复本身。
    /// </summary>
    internal sealed class SandboxProgress
    {
        public const double Unknown = -1;

        private const string FileName = "sandbox-progress.txt";

        // DISM 输出 "[=====  20.0%  ]"，sfc 输出 "Verification 4% complete."，有的语言用逗号作小数点
        private static readonly Regex PercentPattern =
            new Regex(@"(?<![\d.,])(\d{1,3}(?:[.,]\d+)?)\s*%", RegexOptions.Compiled);

        public int Step;
        public int Steps;
        public double Percent = Unknown;
        /// <summary>整个操作开始的时刻（UTC）。主程序中途重开时，已用时间要从这里算。</summary>
        public DateTime Started = DateTime.UtcNow;

        private static DateTime _jobStarted = DateTime.UtcNow;

        /// <summary>由提权进程在操作开始时调用。</summary>
        public static void MarkStarted() { _jobStarted = DateTime.UtcNow; }

        private static string FilePath { get { return Path.Combine(Log.Dir, FileName); } }

        public string Format()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2:0.0} {3}", Step, Steps, Percent, Started.Ticks);
        }

        public static SandboxProgress Parse(string text)
        {
            string[] f = (text ?? "").Trim().Split(' ');
            int step, steps;
            double percent;
            long ticks;
            if (f.Length != 4
                || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out step)
                || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out steps)
                || !double.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out percent)
                || !long.TryParse(f[3], NumberStyles.None, CultureInfo.InvariantCulture, out ticks)
                || ticks > DateTime.MaxValue.Ticks
                || step < 1 || step > steps || percent > 100) return null;
            return new SandboxProgress
            {
                Step = step, Steps = steps, Percent = percent < 0 ? Unknown : percent,
                Started = new DateTime(ticks, DateTimeKind.Utc),
            };
        }

        /// <summary>从工具的一行输出里取百分比，没有则返回 <see cref="Unknown"/>。</summary>
        public static double ParsePercent(string line)
        {
            if (string.IsNullOrEmpty(line)) return Unknown;
            // sfc 重定向后输出 UTF-16，按单字节读进来会夹着 \0
            Match m = PercentPattern.Match(line.Replace("\0", ""));
            double v;
            if (!m.Success || !double.TryParse(m.Groups[1].Value.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) return Unknown;
            return v <= 100 ? v : Unknown;
        }

        /// <summary>开始一个步骤，返回的委托用来逐行接收该步骤所用工具的输出。</summary>
        public static Action<string> Begin(int step, int steps)
        {
            var p = new SandboxProgress { Step = step, Steps = steps, Started = _jobStarted };
            p.Write();
            return delegate(string line)
            {
                double v = ParsePercent(line);
                if (v <= p.Percent) return;   // 同一步里只进不退
                p.Percent = v;
                p.Write();
            };
        }

        private void Write()
        {
            try
            {
                byte[] b = Encoding.ASCII.GetBytes(Format());
                using (var fs = new FileStream(FilePath, FileMode.Create, FileAccess.Write,
                    FileShare.ReadWrite | FileShare.Delete))
                    fs.Write(b, 0, b.Length);
            }
            catch (Exception ex) { Log.Debug("[沙盒] 写进度失败: " + ex.Message); }
        }

        /// <summary>读当前进度；还没有，或正好赶上写了一半时返回 null。</summary>
        public static SandboxProgress Read()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs, Encoding.ASCII))
                    return Parse(r.ReadToEnd());
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public static void Clear()
        {
            try { File.Delete(FilePath); }
            catch (Exception ex) { Log.Debug("[沙盒] 清除进度失败: " + ex.Message); }
        }
    }
}
