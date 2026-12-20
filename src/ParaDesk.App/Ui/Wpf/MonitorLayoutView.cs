using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ParaDesk.Core;

namespace ParaDesk.Shell
{
    /// <summary>
    /// 按真实排布画出各块显示器，并在选中的那块上画出分身桌面将占据的位置。
    /// 显示器本身的配色固定；屏幕外的提示文字跟随主题。
    /// </summary>
    internal class MonitorLayoutView : FrameworkElement
    {
        private sealed class Tile
        {
            public string Device;
            public System.Drawing.Rectangle Bounds;
            public string Number;
            public string CustomName;
            public string Caption;
        }

        private static readonly Brush Fg = Solid(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly Brush FgDim = Solid(0xD9, 0xFF, 0xFF, 0xFF);
        private static readonly Brush Bezel = Solid(0xFF, 0x0A, 0x0B, 0x0E);
        private static readonly Brush LiveDot = Solid(0xFF, 0x4C, 0xD9, 0x7B);
        private static readonly Pen Edge = Line(Vertical(0xFF, 0xC9CED8, 0x8E95A3), 1.5);
        private static readonly Pen HoverRing = Line(Solid(0x66, 0x0B, 0x66, 0xE4), 3);
        private static readonly Pen SelectedRing = Line(Solid(0xFF, 0x0B, 0x66, 0xE4), 3);
        private static readonly Pen WindowEdge = Line(Solid(0x66, 0xFF, 0xFF, 0xFF), 1);
        private static readonly Brush Scrim = MakeScrim();
        private static readonly Brush Neck = Vertical(0xFF, 0x9AA1AE, 0xD5D9E0);
        private static readonly Brush Foot = Vertical(0xFF, 0xE6E9EE, 0xA9AFBB);
        private static readonly Brush FloorShadow = MakeShadow();

        private static ImageSource _artMain, _artParallel, _artNight;

        private List<Tile> _tiles = new List<Tile>();
        private readonly Dictionary<string, Rect> _hit = new Dictionary<string, Rect>();
        private string _selected;
        private string _hover;
        private string _active;

        private FontFamily _fontFamily;
        private Typeface _typeNormal, _typeBold;

        public event EventHandler SelectionChanged;

        public MonitorLayoutView()
        {
            Focusable = false;
            SnapsToDevicePixels = true;

            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Loaded += delegate
            {
                WpfHost.ThemeChanged -= OnThemeChanged;
                WpfHost.ThemeChanged += OnThemeChanged;
            };
            Unloaded += delegate { WpfHost.ThemeChanged -= OnThemeChanged; };
        }

        private WindowMode _mode;

        /// <summary>分身桌面的窗口模式，决定它在屏幕上画成整屏、窗口还是小窗。</summary>
        public WindowMode Mode
        {
            get { return _mode; }
            set { if (_mode != value) { _mode = value; InvalidateVisual(); } }
        }

        public string SelectedDevice
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; InvalidateVisual(); } }
        }

        /// <summary>桌面当前实际所在的屏。画面是日出并带绿点；为空时是同一幅画的夜景。</summary>
        public string ActiveDevice
        {
            get { return _active; }
            set { if (_active != value) { _active = value; InvalidateVisual(); } }
        }

        public void SetMonitors(List<MonitorInfo> monitors)
        {
            var tiles = new List<Tile>();
            if (monitors != null)
            {
                foreach (var m in monitors)
                {
                    if (m == null) continue;
                    tiles.Add(new Tile
                    {
                        Device = m.DeviceName,
                        Bounds = m.Bounds,
                        Number = IdentifyOverlay.DisplayNumber(m).ToString(CultureInfo.InvariantCulture),
                        CustomName = MonitorNaming.CustomName(m.DeviceName),
                        Caption = m.Bounds.Width + "×" + m.Bounds.Height + (m.IsPrimary ? "  " + L.T("主屏") : ""),
                    });
                }
            }
            _tiles = tiles;
            InvalidateVisual();
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            InvalidateVisual();
        }

        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == TextElement.FontFamilyProperty)
            {
                _fontFamily = null;
                InvalidateVisual();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            string h = HitTest(e.GetPosition(this));
            if (h != _hover)
            {
                _hover = h;
                Cursor = h == null ? Cursors.Arrow : Cursors.Hand;
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != null) { _hover = null; InvalidateVisual(); }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            string h = HitTest(e.GetPosition(this));
            if (h == null || h == _selected) return;
            _selected = h;
            InvalidateVisual();
            var ev = SelectionChanged;
            if (ev != null) ev(this, EventArgs.Empty);
        }

        private string HitTest(Point p)
        {
            foreach (var kv in _hit)
                if (kv.Value.Contains(p)) return kv.Key;
            return null;
        }

        private static Brush Solid(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        private static Pen Line(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness);
            pen.Freeze();
            return pen;
        }

        private static Brush Vertical(byte a, int top, int bottom)
        {
            var b = new LinearGradientBrush(
                Color.FromArgb(a, (byte)(top >> 16), (byte)(top >> 8), (byte)top),
                Color.FromArgb(a, (byte)(bottom >> 16), (byte)(bottom >> 8), (byte)bottom), 90);
            b.Freeze();
            return b;
        }

        private static Brush MakeScrim()
        {
            var b = new LinearGradientBrush(Color.FromArgb(0, 6, 10, 24), Color.FromArgb(0x8C, 6, 10, 24), 90);
            b.Freeze();
            return b;
        }

        private static Brush MakeShadow()
        {
            var b = new RadialGradientBrush(Color.FromArgb(0x52, 10, 18, 40), Color.FromArgb(0, 10, 18, 40));
            b.Freeze();
            return b;
        }

        private static ImageSource Art(ref ImageSource cache, string file)
        {
            if (cache != null) return cache;
            try
            {
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.UriSource = new Uri("pack://application:,,,/ParaDesk;component/Assets/" + file, UriKind.Absolute);
                img.EndInit();
                img.Freeze();
                cache = img;
            }
            catch (Exception ex) { Log.Warn("加载配图 " + file + " 失败: " + ex.Message); }
            return cache;
        }

        private void EnsureTypefaces()
        {
            var family = TextElement.GetFontFamily(this);
            if (_fontFamily != null && ReferenceEquals(family, _fontFamily)) return;
            _fontFamily = family ?? SystemFonts.MessageFontFamily;
            _typeNormal = new Typeface(_fontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            _typeBold = new Typeface(_fontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            _hit.Clear();

            double W = ActualWidth, H = ActualHeight;
            if (W <= 4 || H <= 4) return;

            EnsureTypefaces();
            Brush outside = TryFindResource("PdTextMuted") as Brush ?? Brushes.Gray;

            if (_tiles.Count == 0)
            {
                DrawText(dc, L.T("未检测到显示器"), 13, outside, new Point(W / 2, H / 2), true, W);
                return;
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var m in _tiles)
            {
                minX = Math.Min(minX, m.Bounds.Left);
                minY = Math.Min(minY, m.Bounds.Top);
                maxX = Math.Max(maxX, m.Bounds.Right);
                maxY = Math.Max(maxY, m.Bounds.Bottom);
            }
            double vw = Math.Max(1, maxX - minX), vh = Math.Max(1, maxY - minY);

            // 只有一块屏时没得选，不显示提示，把高度让给画面
            bool choice = _tiles.Count > 1;
            bool stands = SideBySide();
            const double pad = 6;
            double gap = choice ? 14 : 0;
            double hintRoom = choice ? 24 : 0;
            double availW = W - pad * 2, availH = H - pad * 2 - hintRoom;
            if (stands) availH -= availH * StandShare;
            double scale = Math.Min(availW / vw, availH / vh);
            double offX = pad + (availW - vw * scale) / 2.0;
            double offY = pad + (availH - vh * scale) / 2.0;

            foreach (var m in _tiles)
            {
                var r = new Rect(
                    offX + (m.Bounds.Left - minX) * scale + gap / 2,
                    offY + (m.Bounds.Top - minY) * scale + gap / 2,
                    Math.Max(40, m.Bounds.Width * scale - gap),
                    Math.Max(30, m.Bounds.Height * scale - gap));
                _hit[m.Device] = r;
                if (stands) DrawStand(dc, r, availH * StandShare / (1 - StandShare) * 0.82);
                DrawMonitor(dc, m, r, choice);
            }

            if (choice)
                DrawText(dc, L.T("点击选择分身桌面显示的位置"), 12, outside, new Point(W / 2, H - 11), true, W);
        }

        private const double StandShare = 0.17;

        /// <summary>显示器都并排摆放时才画支架；上下叠放的话，支架会穿过下面那块屏。</summary>
        private bool SideBySide()
        {
            for (int i = 0; i < _tiles.Count; i++)
                for (int j = i + 1; j < _tiles.Count; j++)
                {
                    var a = _tiles[i].Bounds;
                    var b = _tiles[j].Bounds;
                    if (a.Left < b.Right && b.Left < a.Right) return false;
                }
            return true;
        }

        private static void DrawStand(DrawingContext dc, Rect r, double height)
        {
            double cx = r.Left + r.Width / 2, top = r.Bottom - 2, bottom = r.Bottom + height;
            double neck = Math.Min(r.Width * 0.16, height * 1.5), foot = Math.Min(r.Width * 0.34, height * 3.4);
            dc.DrawEllipse(FloorShadow, null, new Point(cx, bottom + 1), foot * 0.85, height * 0.16);

            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(cx - neck / 2, top), true, true);
                c.LineTo(new Point(cx + neck / 2, top), true, false);
                c.LineTo(new Point(cx + neck * 0.56, bottom - 3), true, false);
                c.LineTo(new Point(cx - neck * 0.56, bottom - 3), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(Neck, null, g);
            dc.DrawRoundedRectangle(Foot, null, new Rect(cx - foot / 2, bottom - 5, foot, 5), 2.5, 2.5);
        }

        private void DrawMonitor(DrawingContext dc, Tile m, Rect r, bool choice)
        {
            bool sel = m.Device == _selected, live = m.Device == _active;
            bool parallel = live || (sel && string.IsNullOrEmpty(_active));

            if (choice && sel) dc.DrawRoundedRectangle(null, SelectedRing, Rect.Inflate(r, 4, 4), 14, 14);
            else if (choice && m.Device == _hover) dc.DrawRoundedRectangle(null, HoverRing, Rect.Inflate(r, 4, 4), 14, 14);

            dc.DrawRoundedRectangle(Bezel, Edge, r, 11, 11);
            var screen = Rect.Inflate(r, -6, -6);

            dc.PushClip(new RectangleGeometry(screen, 6, 6));
            DrawArt(dc, Art(ref _artMain, "main.jpg"), screen);
            if (parallel && _mode == WindowMode.Fullscreen) DrawParallel(dc, screen, live);
            else if (parallel && _mode == WindowMode.Windowed) DrawInset(dc, screen, live);

            double band = Math.Min(64, screen.Height * 0.4);
            dc.DrawRectangle(Scrim, null, new Rect(screen.Left, screen.Bottom - band, screen.Width, band));
            bool pip = parallel && _mode == WindowMode.Pip;
            if (pip) DrawInset(dc, screen, live);

            double room = (pip ? screen.Width * 0.6 : screen.Width) - 24;
            string title = string.IsNullOrEmpty(m.CustomName) ? string.Format(L.T("显示器 {0}"), m.Number) : m.CustomName;
            DrawText(dc, title, 13, Fg, new Point(screen.Left + 12, screen.Bottom - 41), false, room);
            DrawText(dc, m.Caption, 11, FgDim, new Point(screen.Left + 12, screen.Bottom - 22), false, room);
            dc.Pop();
        }

        private void DrawInset(DrawingContext dc, Rect screen, bool live)
        {
            var win = InsetWindow(screen);
            dc.PushClip(new RectangleGeometry(win, 4, 4));
            DrawParallel(dc, win, live);
            dc.Pop();
            dc.DrawRoundedRectangle(null, WindowEdge, win, 4, 4);
        }

        /// <summary>窗口模式画在中间；画中画在右下角占三分之一，与 DesktopSurface 的默认位置一致。</summary>
        private Rect InsetWindow(Rect screen)
        {
            bool pip = _mode == WindowMode.Pip;
            double k = pip ? 1 / 3.0 : 0.66;
            double w = screen.Width * k, h = screen.Height * k;
            return pip
                ? new Rect(screen.Right - w - 8, screen.Bottom - h - 10, w, h)
                : new Rect(screen.Left + (screen.Width - w) / 2, screen.Top + (screen.Height - h) * 0.3, w, h);
        }

        private void DrawParallel(DrawingContext dc, Rect area, bool live)
        {
            DrawArt(dc, live ? Art(ref _artParallel, "parallel.jpg") : Art(ref _artNight, "parallel-night.jpg"), area);
            if (area.Width < 90) return;

            string label = L.T("分身桌面");
            double cy = area.Top + Math.Min(26, area.Height * 0.2), w = MeasureWidth(label, 13);
            if (live) dc.DrawEllipse(LiveDot, null, new Point(area.Left + area.Width / 2 - w / 2 - 4, cy), 3.5, 3.5);
            DrawText(dc, label, 13, Fg, new Point(area.Left + area.Width / 2 + (live ? 5 : 0), cy), true, area.Width - 24);
        }

        /// <summary>铺满区域并居中裁切，竖屏和带鱼屏也不变形。</summary>
        private static void DrawArt(DrawingContext dc, ImageSource art, Rect area)
        {
            if (art == null || area.Width <= 0 || area.Height <= 0) return;
            double k = Math.Max(area.Width / art.Width, area.Height / art.Height);
            double w = art.Width * k, h = art.Height * k;
            dc.PushClip(new RectangleGeometry(area));
            dc.DrawImage(art, new Rect(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h));
            dc.Pop();
        }

        private FormattedText Format(string text, double size, Brush brush)
        {
            return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                size >= 13 ? _typeBold : _typeNormal, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }

        private double MeasureWidth(string text, double size)
        {
            return Format(text, size, Fg).Width;
        }

        private void DrawText(DrawingContext dc, string text, double size, Brush brush, Point at, bool center, double maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return;
            var ft = Format(text, size, brush);
            ft.MaxTextWidth = maxWidth;
            ft.MaxLineCount = 1;
            ft.Trimming = TextTrimming.CharacterEllipsis;

            var p = center ? new Point(at.X - ft.Width / 2, at.Y - ft.Height / 2) : at;
            dc.DrawText(ft, p);
        }
    }
}
