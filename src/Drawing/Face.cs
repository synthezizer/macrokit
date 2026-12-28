// Everything one key can show, as plain values. Draw turns it into a picture.
using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>What one key shows.</summary>
    public class Face
    {
        public string Glyph, Label, BigText, SmallText, RunningMark;   // RunningMark = the small mark on an app that is open
        public Color Accent = Colors.White;
        public BitmapSource Icon, Cover;
        public bool Dim, Round, PixelStyle;   // PixelStyle = terminal pixel style
        public double Level = -1;   // 0..1, thin level line
        public string Title, Artist;
        public bool Paused;

        public string Signature()
        {
            return string.Join("~", Draw.Ink, Glyph == null && !Paused ? "" : Draw.Pack + OwnIcons.Version + Draw.Mono, Glyph, Label, BigText, SmallText, RunningMark, Accent, Icon == null ? 0 : Icon.GetHashCode(), Cover == null ? 0 : Cover.GetHashCode(),
                Dim, Round, PixelStyle, Level < 0 ? -1 : Math.Round(Level * 40), Title, Artist, Paused);
        }
    }
}
