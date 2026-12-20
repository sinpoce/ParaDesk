using System.Windows;

namespace ParaDesk.Shell
{
    /// <summary>给导航项和设置行指定彩色图标：local:Nav.Tile="desktop"，名字见 Icons.xaml。</summary>
    internal static class Nav
    {
        public static readonly DependencyProperty TileProperty = DependencyProperty.RegisterAttached(
            "Tile", typeof(string), typeof(Nav), new PropertyMetadata(null));

        public static string GetTile(DependencyObject d) { return (string)d.GetValue(TileProperty); }

        public static void SetTile(DependencyObject d, string value) { d.SetValue(TileProperty, value); }
    }
}
