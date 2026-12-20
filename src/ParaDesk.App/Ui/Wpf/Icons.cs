using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using ParaDesk.Core;

namespace ParaDesk.Shell
{
    /// <summary>按名字取 Icons.xaml 里的矢量图形。</summary>
    internal static class IconSet
    {
        public const double Canvas = 24;

        public static Geometry Find(string key)
        {
            var app = Application.Current;
            var g = app == null ? null : app.TryFindResource(key) as Geometry;
            if (g == null) Log.Debug("找不到图标: " + key);
            return g;
        }
    }

    /// <summary>
    /// 彩色圆角底 + 白色图形的功能图标，用于导航和设置行。
    /// 底色按用途固定分配，同一个功能在各处都是同一个颜色。
    /// </summary>
    internal class TileIcon : FrameworkElement
    {
        private static readonly Dictionary<string, Brush> Fills = BuildFills();
        private static readonly Brush MutedFill = Gradient(0xA3A9B5, 0x737A88);

        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
            "Kind", typeof(string), typeof(TileIcon),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty MutedProperty = DependencyProperty.Register(
            "Muted", typeof(bool), typeof(TileIcon),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public string Kind
        {
            get { return (string)GetValue(KindProperty); }
            set { SetValue(KindProperty, value); }
        }

        /// <summary>画成灰色，表示对应的功能当前没有在运行。</summary>
        public bool Muted
        {
            get { return (bool)GetValue(MutedProperty); }
            set { SetValue(MutedProperty, value); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            string kind = Kind;
            if (size <= 0 || string.IsNullOrEmpty(kind)) return;

            Brush fill;
            if (Muted || !Fills.TryGetValue(kind, out fill)) fill = MutedFill;
            double x = (ActualWidth - size) / 2, y = (ActualHeight - size) / 2, r = size * 0.24;
            dc.DrawRoundedRectangle(fill, null, new Rect(x, y, size, size), r, r);

            Geometry g = IconSet.Find("T." + kind);
            if (g == null) return;
            double k = size * 0.70 / IconSet.Canvas;
            dc.PushTransform(new MatrixTransform(k, 0, 0, k, x + size * 0.15, y + size * 0.15));
            dc.DrawGeometry(Brushes.White, null, g);
            dc.Pop();
        }

        private static Dictionary<string, Brush> BuildFills()
        {
            var map = new Dictionary<string, Brush>(StringComparer.Ordinal);
            Add(map, 0x4FA3FF, 0x0B66E4, "desktop", "info", "globe", "folder", "down", "play", "wrench");
            Add(map, 0x7F80FF, 0x4B45D6, "resize", "speech", "shield");
            Add(map, 0x3CCFCB, 0x0E93A0, "swap", "eye", "camera", "refresh");
            Add(map, 0xFF6F65, 0xE0322B, "record", "target", "loop", "exit", "cross");
            Add(map, 0x5C6270, 0x2B2F38, "keyboard", "terminal");
            Add(map, 0xA3A9B5, 0x737A88, "gear", "cursor", "tray", "doc");
            Add(map, 0x57D06F, 0x1E9E46, "pulse", "scissors", "up", "power", "book", "check");
            Add(map, 0xFFB14A, 0xEF7A0B, "pin", "gauge", "mic", "pause", "warning", "undo");
            Add(map, 0xC07BFF, 0x8A3FE0, "window", "film", "link");
            Add(map, 0x5AD1FF, 0x1591D6, "expand", "cube");
            Add(map, 0xFF7FB0, 0xE5377D, "zoom", "speaker");
            Add(map, 0xFFCC4D, 0xEE9E05, "clipboard", "cup", "key");
            Add(map, 0xC49A6C, 0x8D6238, "box");
            return map;
        }

        private static void Add(Dictionary<string, Brush> map, int top, int bottom, params string[] kinds)
        {
            Brush b = Gradient(top, bottom);
            foreach (string k in kinds) map[k] = b;
        }

        private static Brush Gradient(int top, int bottom)
        {
            var b = new LinearGradientBrush(Rgb(top), Rgb(bottom), 90);
            b.Freeze();
            return b;
        }

        private static Color Rgb(int v)
        {
            return Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        }
    }

    /// <summary>单色线性图标，放在按钮里，颜色跟随按钮文字。</summary>
    internal class GlyphIcon : global::Wpf.Ui.Controls.IconElement
    {
        private readonly Path _path = new Path { Stretch = Stretch.None };
        private string _kind;

        public GlyphIcon() { }

        public GlyphIcon(string kind) { Kind = kind; }

        public string Kind
        {
            get { return _kind; }
            set
            {
                if (_kind == value) return;
                _kind = value;
                _path.Data = string.IsNullOrEmpty(value) ? null : IconSet.Find("G." + value);
            }
        }

        protected override UIElement InitializeChildren()
        {
            _path.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = this });
            _path.Width = _path.Height = IconSet.Canvas;
            return new System.Windows.Controls.Viewbox
            {
                Width = 17,
                Height = 17,
                VerticalAlignment = VerticalAlignment.Center,
                Child = _path,
            };
        }
    }

    /// <summary>XAML 里写 Icon="{local:Glyph play}"。</summary>
    [MarkupExtensionReturnType(typeof(GlyphIcon))]
    internal class GlyphExtension : MarkupExtension
    {
        public GlyphExtension() { }

        public GlyphExtension(string kind) { Kind = kind; }

        [ConstructorArgument("kind")]
        public string Kind { get; set; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return new GlyphIcon(Kind);
        }
    }
}
