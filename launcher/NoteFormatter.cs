using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MultiTDLauncher
{
    /// <summary>
    /// Yama notlarini basliklar ve maddelerle gosterir. Kurallar sitedeki (docs/app.js) ile aynidir:
    ///   "- metin"                         -> madde
    ///   "(metin)" (tamami parantez icinde)  -> kucuk aciklama
    ///   altinda bos satir olan satir      -> bolum basligi (buyuk, turuncu)
    ///   diger "-" ile baslamayan satirlar -> alt baslik (kalin)
    ///   bos satir                         -> bosluk
    /// </summary>
    public static class NoteFormatter
    {
        private static readonly Regex Bullet = new Regex(@"^[-*•]\s*(.*)$");
        private static readonly Regex Note = new Regex(@"^\([^()]*\)$");
        private static readonly Brush Dim = Frozen(Color.FromRgb(0x8B, 0x94, 0xAB));
        private static readonly Brush Soft = Frozen(Color.FromRgb(0xC3, 0xCA, 0xDB));
        private static readonly Brush Strong = Frozen(Color.FromRgb(0xEE, 0xF1, 0xF8));
        private static readonly Brush Accent = Frozen(Color.FromRgb(0xFF, 0xB2, 0x7A));
        private static readonly Brush Dot = Frozen(Color.FromRgb(0xFF, 0x8A, 0x1E));

        public static void Render(Panel target, string text)
        {
            target.Children.Clear();
            var lines = (text ?? "").Replace("\r\n", "\n").Trim().Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0)
                {
                    target.Children.Add(new Border { Height = 9 });
                    continue;
                }

                var bullet = Bullet.Match(line);
                if (bullet.Success)
                {
                    target.Children.Add(BulletRow(bullet.Groups[1].Value));
                    continue;
                }

                if (Note.IsMatch(line))
                {
                    var note = Text(line, Dim, FontWeights.Normal, 12.5);
                    note.FontStyle = FontStyles.Italic;
                    target.Children.Add(note);
                    continue;
                }

                if (lines.Length == 1)
                {
                    target.Children.Add(Text(line, Soft, FontWeights.Normal, 13.5));
                    continue;
                }

                var isSection = i + 1 < lines.Length && lines[i + 1].Trim().Length == 0;
                var tb = isSection
                    ? Text(line, Accent, FontWeights.Bold, 15)
                    : Text(line, Strong, FontWeights.SemiBold, 13.5);
                if (isSection && target.Children.Count > 0) tb.Margin = new Thickness(0, 4, 0, 0);
                target.Children.Add(tb);
            }
        }

        private static UIElement BulletRow(string text)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Ellipse
            {
                Width = 5, Height = 5, Fill = Dot,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3, 8, 0, 0)
            };
            var tb = Text(text, Soft, FontWeights.Normal, 13.5);
            Grid.SetColumn(tb, 1);
            grid.Children.Add(dot);
            grid.Children.Add(tb);
            return grid;
        }

        private static TextBlock Text(string text, Brush fg, FontWeight weight, double size)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = fg,
                FontWeight = weight,
                FontSize = size,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = size * 1.5,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
        }

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
