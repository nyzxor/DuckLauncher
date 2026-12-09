// Duck Launcher 2.0: small builders for the window's pieces (the look itself is Theme.xaml).
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace DuckLauncher2
{
    static class Glyph
    {
        public const string Home = "", Tune = "", Advanced = "", Save = "", Pad = "", Log = "",
            Play = "", Stop = "", Folder = "", Refresh = "", Delete = "", Shield = "",
            Download = "", Upload = "", Search = "", Info = "", Warning = "", Check = "",
            Clock = "", History = "", Open = "", Add = "", Restore = "", Chip = "",
            Rocket = "", Bolt = "", Min = "", Max = "", Unmax = "", Close = "", Heart = "",
            Import = "", Copy = "", Mods = "\uEA86", Globe = "\uE774";
    }

    static class Ui
    {
        public static Brush B(string key) { return (Brush)Application.Current.Resources[key]; }
        public static FontFamily Font(string key) { return (FontFamily)Application.Current.Resources[key]; }
        public static Style Sty(string key) { return (Style)Application.Current.Resources[key]; }

        public static TextBlock Text(string text, double size = 13, string brush = "Text", bool bold = false, bool wrap = false)
        {
            return new TextBlock
            {
                Text = text, FontSize = size, Foreground = B(brush), FontFamily = Font("Ui"),
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }
        public static TextBlock Title(string text, double size = 24)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = B("Text"), FontFamily = Font("Display"), FontWeight = FontWeights.Bold };
        }
        public static TextBlock Icon(string glyph, double size = 16, string brush = "Sub")
        {
            return new TextBlock { Text = glyph, FontFamily = Font("Icons"), FontSize = size, Foreground = B(brush), VerticalAlignment = VerticalAlignment.Center };
        }
        public static Border Card(UIElement child, double padding = 20)
        {
            return new Border
            {
                Background = B("Card"), BorderBrush = B("Edge"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(padding), Child = child,
            };
        }
        // "TITLE" in small spaced capitals, over a card's content.
        public static TextBlock Caps(string text)
        {
            return new TextBlock { Text = text.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = B("Dim"), FontFamily = Font("Ui") };
        }
        public static Button Btn(string text, string glyph, string style, RoutedEventHandler click)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            if (!string.IsNullOrEmpty(glyph))
            {
                var ic = new TextBlock { Text = glyph, FontFamily = Font("Icons"), FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
                if (!string.IsNullOrEmpty(text)) ic.Margin = new Thickness(0, 1, 8, 0);
                content.Children.Add(ic);
            }
            if (!string.IsNullOrEmpty(text)) content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            var b = new Button { Content = content, Style = Sty(style) };
            if (click != null) b.Click += click;
            return b;
        }
        public static CheckBox Switch(bool on, Action<bool> changed)
        {
            var c = new CheckBox { Style = Sty("Switch"), IsChecked = on, VerticalAlignment = VerticalAlignment.Center };
            if (changed != null) c.Click += (s, e) => changed(c.IsChecked == true);
            return c;
        }
        public static StackPanel H(params UIElement[] children)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var c in children) p.Children.Add(c);
            return p;
        }
        public static StackPanel V(params UIElement[] children)
        {
            var p = new StackPanel();
            foreach (var c in children) p.Children.Add(c);
            return p;
        }
        public static Grid Columns(params string[] widths)
        {
            var g = new Grid();
            foreach (var w in widths)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = w == "*" ? new GridLength(1, GridUnitType.Star) : w == "auto" ? GridLength.Auto : new GridLength(double.Parse(w, System.Globalization.CultureInfo.InvariantCulture)) });
            return g;
        }
        public static Grid Rows(params string[] heights)
        {
            var g = new Grid();
            foreach (var h in heights)
                g.RowDefinitions.Add(new RowDefinition { Height = h == "*" ? new GridLength(1, GridUnitType.Star) : h == "auto" ? GridLength.Auto : new GridLength(double.Parse(h, System.Globalization.CultureInfo.InvariantCulture)) });
            return g;
        }
        public static T At<T>(this T e, int row, int col, int colSpan = 1) where T : UIElement
        {
            Grid.SetRow(e, row); Grid.SetColumn(e, col);
            if (colSpan > 1) Grid.SetColumnSpan(e, colSpan);
            return e;
        }
        public static T In<T>(this T e, Panel parent) where T : UIElement { parent.Children.Add(e); return e; }
        public static T M<T>(this T e, double left, double top, double right, double bottom) where T : FrameworkElement
        {
            e.Margin = new Thickness(left, top, right, bottom);
            return e;
        }
        public static T W<T>(this T e, double width) where T : FrameworkElement { e.Width = width; return e; }
        public static T Right<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Right; return e; }
        public static T Left<T>(this T e) where T : FrameworkElement { e.HorizontalAlignment = HorizontalAlignment.Left; return e; }
        public static T Tip<T>(this T e, string text) where T : FrameworkElement
        {
            if (!string.IsNullOrEmpty(text)) { e.ToolTip = text; ToolTipService.SetShowDuration(e, 30000); }
            return e;
        }
        public static Border Line()
        {
            return new Border { Height = 1, Background = B("Edge"), Opacity = 0.7, Margin = new Thickness(0, 12, 0, 12) };
        }
        // A small rounded label with a coloured dot.
        public static Border Chip(string text, string dot, out TextBlock label, out System.Windows.Shapes.Ellipse dotShape)
        {
            dotShape = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Fill = B(dot), Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            label = Text(text, 12, "Text", true);
            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x14, 0x12, 0x22)), BorderBrush = B("Edge"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(13), Padding = new Thickness(12, 0, 12, 0), Height = 26, Child = H(dotShape, label),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
        }
        // One line of a settings card: a name and a hint on the left, a control on the right.
        public static Grid Row(string label, string hint, FrameworkElement control)
        {
            var g = Columns("*", "auto");
            g.Margin = new Thickness(0, 7, 0, 7);
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            left.Children.Add(Text(label, 13.5, "Text", true));
            if (!string.IsNullOrEmpty(hint)) left.Children.Add(Text(hint, 12, "Sub", false, true).M(0, 2, 0, 0));
            g.Children.Add(left.At(0, 0));
            control.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(control.At(0, 1));
            return g;
        }
        // A page: a scrolling column of sections.
        public static ScrollViewer Page(out StackPanel column)
        {
            column = new StackPanel { Margin = new Thickness(34, 6, 34, 34), MaxWidth = 1080 };
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = column, Focusable = false };
        }
        // The wheel over a closed drop-down scrolls the page, not the value.
        public static void NoWheel(ComboBox c)
        {
            c.PreviewMouseWheel += (s, e) =>
            {
                if (c.IsDropDownOpen) return;
                e.Handled = true;
                var parent = VisualTreeHelper.GetParent(c) as UIElement;
                if (parent != null) parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = c });
            };
        }
        public static ComboBox Combo(double width)
        {
            var c = new ComboBox { Width = width };
            NoWheel(c);
            return c;
        }
        public static ComboBoxItem Item(string text, string tag) { return new ComboBoxItem { Content = text, Tag = tag }; }
        public static string Tag(ComboBox c)
        {
            var i = c.SelectedItem as ComboBoxItem;
            return i == null ? "" : (i.Tag as string ?? "");
        }
        public static void Select(ComboBox c, string tag)
        {
            foreach (ComboBoxItem i in c.Items)
                if (string.Equals(i.Tag as string, tag, StringComparison.OrdinalIgnoreCase)) { c.SelectedItem = i; return; }
            if (c.Items.Count > 0) c.SelectedIndex = 0;
        }
        public static DropShadowEffect Shadow(Color color, double blur, double depth, double opacity)
        {
            return new DropShadowEffect { Color = color, BlurRadius = blur, ShadowDepth = depth, Opacity = opacity, Direction = 270 };
        }
        // Keeps an element's content inside its rounded corners.
        public static void ClipRound(FrameworkElement e, double radius)
        {
            e.SizeChanged += (s, a) => e.Clip = new RectangleGeometry(new Rect(0, 0, e.ActualWidth, e.ActualHeight), radius, radius);
        }

        // The Discord mark (path from Simple Icons, CC0), for the buttons that open the community's invite.
        static Geometry discordMark;
        public static System.Windows.Shapes.Path DiscordLogo(double size, Brush fill)
        {
            if (discordMark == null)
            {
                discordMark = Geometry.Parse(
                    "M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z");
                discordMark.Freeze();
            }
            return new System.Windows.Shapes.Path { Data = discordMark, Fill = fill, Width = size, Height = size, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
        }
        // A button in Discord's colour: the mark and a label.
        public static Button DiscordButton(string text, RoutedEventHandler click)
        {
            var b = new Button { Style = Sty("BtnDiscord"), Content = H(DiscordLogo(17, Brushes.White), new TextBlock { Text = text, Margin = new Thickness(9, 0, 0, 1), VerticalAlignment = VerticalAlignment.Center }) };
            if (click != null) b.Click += click;
            return b;
        }
    }
}
