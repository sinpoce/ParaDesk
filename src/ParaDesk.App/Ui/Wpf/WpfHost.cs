using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ParaDesk.Core;

namespace ParaDesk.Shell
{
    /// <summary>
    /// 在 WinForms 的消息循环里启用 WPF。
    ///
    /// 为什么是混合模式：托盘（NotifyIcon）、全局热键（NativeWindow）和承载 RDP
    /// 控件的窗口都是 WinForms 资产，消息循环必须留在 ApplicationContext 手里；
    /// 而管理界面要 Fluent 观感和原生 Per-Monitor DPI，用 WPF 最省事。
    /// 做法是构造一个不调用 Run() 的 WPF Application 实例——它只用来提供
    /// Application.Current 供资源查找，窗口靠 WinForms 的循环泵消息。
    /// </summary>
    internal static class WpfHost
    {
        private static bool _ready;
        private static bool _hooksInstalled;

        private static string _appliedThemeKey;

        private static bool _themeCheckQueued;

        public static event EventHandler ThemeChanged;

        public static bool Initialize()
        {
            if (_ready) return true;
            try
            {
                if (Application.Current == null)
                {
                    // 关键：ShutdownMode 必须设为显式，否则最后一个 WPF 窗口关闭时
                    // WPF 会尝试结束整个应用，而我们的宿主还要继续在托盘里活着。
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                }

                InstallHooks();
                LoadThemeResources();
                _ready = true;
                Log.Info("WPF 宿主已就绪");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("初始化 WPF 宿主失败", ex);
                return false;
            }
        }

        private static void InstallHooks()
        {
            if (_hooksInstalled) return;
            var app = Application.Current;
            if (app == null) return;

            app.DispatcherUnhandledException += OnDispatcherUnhandledException;

            try
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            }
            catch (Exception ex)
            {
                Log.Warn("订阅系统主题变化失败（主题将不会自动跟随）: " + ex.Message);
            }
            _hooksInstalled = true;
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try { Program.ReportUnhandled(e.Exception, "WPF"); }
            catch (Exception ex) { Log.Debug("汇报 WPF 未处理异常时又出错: " + ex.Message); }
            e.Handled = true;
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;
            try
            {
                var app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(QueueThemeCheck));
            }
            catch (Exception ex) { Log.Debug("封送主题变化通知失败: " + ex.Message); }
        }

        private static void QueueThemeCheck()
        {
            if (_themeCheckQueued) return;
            _themeCheckQueued = true;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += delegate
            {
                timer.Stop();
                _themeCheckQueued = false;
                if (!_ready) return;
                if (string.Equals(CurrentThemeKey(), _appliedThemeKey, StringComparison.Ordinal)) return;
                Log.Info("系统主题已变化，重新套用界面主题");
                ApplyTheme();
            };
            timer.Start();
        }

        private static void LoadThemeResources()
        {
            var res = Application.Current.Resources;

            // WPF-UI 需要两个字典，缺一不可：
            //   ThemesDictionary  —— 配色（深/浅），决定所有 *Brush 的实际颜色
            //   ControlsDictionary —— 控件样式模板
            // 之前只合并了打包好的 Wpf.Ui.xaml，控件样式生效但配色没生效，
            // 表现为"控件是 Fluent 的、颜色却是默认浅色"，且 ApplicationThemeManager.Apply
            // 找不到可替换的 ThemesDictionary 因而静默失效。
            bool light = SystemUsesLightTheme();
            try
            {
                res.MergedDictionaries.Add(new Wpf.Ui.Markup.ThemesDictionary
                {
                    Theme = light ? Wpf.Ui.Appearance.ApplicationTheme.Light
                                  : Wpf.Ui.Appearance.ApplicationTheme.Dark,
                });
                res.MergedDictionaries.Add(new Wpf.Ui.Markup.ControlsDictionary());
                Log.Debug("已合并 WPF-UI 主题字典，light=" + light);
            }
            catch (Exception ex)
            {
                Log.Error("合并 WPF-UI 字典失败，回退到打包资源", ex);
                AddDictionary(res, "pack://application:,,,/Wpf.Ui;component/Resources/Wpf.Ui.xaml");
            }

            // 自定义样式必须最后合并，才能覆盖库的隐式样式并引用其主题画刷
            AddDictionary(res, ThemeUri(SystemUsesLightTheme()));
            AddDictionary(res, "pack://application:,,,/ParaDesk;component/Ui/Wpf/Icons.xaml");
            AddDictionary(res, "pack://application:,,,/ParaDesk;component/Ui/Wpf/NavStyles.xaml");
            // 优先使用当前语言的字形，避免日文和繁体汉字落到简体中文字体。
            string font = L.Current == "ja" ? "Yu Gothic UI, Meiryo UI" :
                          L.Current == "ko" ? "Malgun Gothic" :
                          L.Current == "zh-Hant" ? "Microsoft JhengHei UI" : null;
            if (font != null)
                res["PdFont"] = new FontFamily("Segoe UI Variable Text, Segoe UI, " + font + ", Microsoft YaHei UI");

            ApplyTheme();
        }

        private static readonly Color BrandAccent = Color.FromRgb(0x0B, 0x66, 0xE4);
        private static readonly Color BrandAccentDark = Color.FromRgb(0x1A, 0x70, 0xE8);

        /// <summary>
        /// 控件库在深色主题下默认往强调色上放黑字，品牌蓝偏深，黑字看不清，统一用白字
        /// （对两档品牌蓝的对比度约为 5.2 和 4.5）。
        /// </summary>
        private static void UseWhiteOnAccent()
        {
            var res = Application.Current != null ? Application.Current.Resources : null;
            if (res == null) return;
            foreach (string key in new[] { "TextOnAccentFillColorPrimary", "TextOnAccentFillColorSecondary" })
            {
                res[key] = Colors.White;
                res[key + "Brush"] = Brushes.White;
            }

            // 这些控件不经过上面的键，各有自己的画刷
            foreach (string key in new[]
            {
                "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed",
                "CheckBoxCheckGlyphForeground",
            })
                res[key] = Brushes.White;
        }

        private static string ThemeUri(bool light)
        {
            return "pack://application:,,,/ParaDesk;component/Ui/Wpf/" + (light ? "ThemeLight.xaml" : "ThemeDark.xaml");
        }

        /// <summary>原位替换品牌配色字典；用到它的地方都是 DynamicResource，会自动跟着变。</summary>
        private static void SwapThemeDictionary(bool light)
        {
            var res = Application.Current != null ? Application.Current.Resources : null;
            if (res == null) return;
            string want = ThemeUri(light), old = ThemeUri(!light);
            for (int i = 0; i < res.MergedDictionaries.Count; i++)
            {
                Uri src = res.MergedDictionaries[i].Source;
                if (src == null || !string.Equals(src.OriginalString, old, StringComparison.OrdinalIgnoreCase)) continue;
                res.MergedDictionaries[i] = new ResourceDictionary { Source = new Uri(want, UriKind.Absolute) };
                return;
            }
        }

        private static void AddDictionary(ResourceDictionary target, string uri)
        {
            try
            {
                target.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(uri, UriKind.Absolute) });
            }
            catch (Exception ex)
            {
                Log.Warn("加载资源字典失败 " + uri + ": " + ex.Message);
            }
        }

        public static void ApplyTheme()
        {
            try
            {
                // 命名空间刻意叫 ParaDesk.Shell 而非 ParaDesk.Ui.Wpf：
                // 后者会与库的 Wpf.Ui 命名空间相对解析冲突，且 XAML 生成的代码
                // 无法用 global:: 限定绕开。
                string key = CurrentThemeKey();
                var theme = SystemUsesLightTheme()
                    ? Wpf.Ui.Appearance.ApplicationTheme.Light
                    : Wpf.Ui.Appearance.ApplicationTheme.Dark;
                bool light = theme == Wpf.Ui.Appearance.ApplicationTheme.Light;
                Wpf.Ui.Appearance.ApplicationThemeManager.Apply(
                    theme, Wpf.Ui.Controls.WindowBackdropType.None, false);
                SwapThemeDictionary(light);
                // 强调色用品牌蓝而不是系统强调色，才能和配图、图标保持一致
                Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(BrandAccent, BrandAccent,
                    light ? BrandAccent : BrandAccentDark, light ? BrandAccent : BrandAccentDark);
                UseWhiteOnAccent();
                MakeFlyoutsOpaque(theme == Wpf.Ui.Appearance.ApplicationTheme.Light);
                _appliedThemeKey = key;
                Log.Debug("已应用主题: " + theme);
            }
            catch (Exception ex)
            {
                Log.Warn("应用 Fluent 主题失败（沿用默认外观）: " + ex.Message);
                return;
            }

            var h = ThemeChanged;
            if (h != null)
            {
                try { h(null, EventArgs.Empty); }
                catch (Exception ex) { Log.Error("主题变化通知的处理方出错", ex); }
            }
        }

        /// <summary>
        /// 把下拉框/弹出菜单的背景改成不透明。
        /// Fluent 默认给这些浮层用亚克力（半透明）画刷，叠在正文之上时
        /// 会透出下方文字，选项读不清楚。菜单是要看清内容的，不该炫材质。
        /// </summary>
        private static void MakeFlyoutsOpaque(bool light)
        {
            var res = Application.Current != null ? Application.Current.Resources : null;
            if (res == null) return;

            Color solid = light ? Color.FromRgb(0xF9, 0xF9, 0xF9) : Color.FromRgb(0x2C, 0x2C, 0x2C);

            // 优先沿用主题自己的不透明底色，保证与实际渲染出来的配色一致。
            // 依次尝试几个候选键——不同版本的 WPF-UI 命名不完全一样。
            string[] candidates =
            {
                "SolidBackgroundFillColorSecondary",
                "SolidBackgroundFillColorTertiary",
                "SolidBackgroundFillColorBase",
                "ApplicationBackgroundColor",
            };
            foreach (string key in candidates)
            {
                object v = null;
                try { v = Application.Current.TryFindResource(key); }
                catch (Exception ex) { Log.Debug("查找主题底色 " + key + " 失败: " + ex.Message); }
                if (v is Color) { solid = (Color)v; break; }
                var b = v as SolidColorBrush;
                if (b != null) { solid = b.Color; break; }
            }

            // 键名取自运行时资源字典里的实际内容
            string[] flyoutKeys =
            {
                "ComboBoxDropDownBackgroundBrush",   // 下拉列表背景
                "MenuPopupBrush",                    // 弹出菜单背景（默认是渐变，含透明度）
                "MenuFlyoutPresenterBackground",
                "FlyoutBackgroundBrush",
                "AcrylicBackgroundFillColorDefaultBrush",
                "AcrylicBackgroundFillColorBaseBrush",
                "AcrylicInAppFillColorDefaultBrush",
                "AcrylicInAppFillColorBaseBrush",
            };

            var opaque = new SolidColorBrush(solid);
            opaque.Freeze();

            // 自有键：ComboBox 模板用它作弹层底色，完全由我们掌控，不受库的实现变化影响
            res["ParaDeskFlyoutBackground"] = opaque;

            int ok = 0;
            foreach (string key in flyoutKeys)
            {
                try
                {
                    res[key] = opaque;
                    // 回读确认覆盖真的生效——之前就是设了却没生效，白改一轮
                    var check = Application.Current.TryFindResource(key) as SolidColorBrush;
                    if (check != null && check.Color == solid) ok++;
                    else Log.Warn("浮层画刷未生效: " + key);
                }
                catch (Exception ex) { Log.Debug("覆盖浮层画刷 " + key + " 失败: " + ex.Message); }
            }
            Log.Debug("浮层画刷已置为不透明 " + ok + "/" + flyoutKeys.Length + "，色值 " + solid);
        }

        private static string CurrentThemeKey()
        {
            return (SystemUsesLightTheme() ? "light" : "dark") + "/" + ReadAccentColor();
        }

        private static string ReadAccentColor()
        {
            try
            {
                object v = Registry.GetValue(@"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\DWM", "AccentColor", null);
                return v == null ? "" : Convert.ToString(v);
            }
            catch (Exception ex)
            {
                Log.Debug("读取系统强调色失败: " + ex.Message);
                return "";
            }
        }

        private static bool SystemUsesLightTheme()
        {
            try
            {
                object v = Registry.GetValue(
                    @"HKEY_CURRENT_USER\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                return v == null || Convert.ToInt32(v) != 0;
            }
            catch (Exception ex)
            {
                Log.Debug("读取系统深浅色设置失败，按浅色处理: " + ex.Message);
                return true;
            }
        }
    }
}
