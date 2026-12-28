// The colour themes. To add one, add a line to "All".
using System.Linq;
using System.Windows.Media;

namespace MacroKit
{
    /// <summary>One colour theme.</summary>
    // Ink/Accent are the two colours icons are drawn with; the rest is the window
    public record Theme(string Name, string Ink, string Accent, string Background, string Foreground, string Dimmed, string Line, string Faint, string Sel)
    {
        public static readonly Theme[] All =
        {
            new("mono",     "#F6F6F4", "#707074", "#0A0A0A", "#E8E8E6", "#8E8E8C", "#4A4A49", "#1C1C1C", "#3A3A3A"),
            new("cherry",   "#FFE3E8", "#D81E48", "#12060A", "#FFD6DE", "#C27A8B", "#7A2C40", "#260D15", "#54192B"),
            new("amber",    "#FFD27A", "#B86A00", "#0D0800", "#FFC45C", "#B08440", "#5E4318", "#1F1505", "#4A330C"),
            new("phosphor", "#B6FFC4", "#1E8F3C", "#030B05", "#8CF5A2", "#4FA364", "#245C33", "#0A1F0F", "#17452A"),
            new("ice",      "#E4F6FF", "#2B86C5", "#050B10", "#CDEBFA", "#7FA8BD", "#2F566B", "#0D1C26", "#1A3E52"),
            new("grape",    "#EFE4FF", "#7B45D6", "#0B0712", "#DDCBFA", "#9C86BF", "#4C3870", "#1A112A", "#38245C"),
        };
        public static Theme Get(string name) => All.FirstOrDefault(theme => theme.Name == name) ?? All[0];
        public static Color ParseColor(string text) => (Color)ColorConverter.ConvertFromString(text);
        public void Apply(System.Windows.ResourceDictionary resources)
        {
            foreach (var (name, value) in new[] { ("Bg", Background), ("Fg", Foreground), ("Mid", Dimmed), ("Line", Line), ("Faint", Faint), ("Sel", Sel) })
            {
                var brush = new SolidColorBrush(ParseColor(value));
                brush.Freeze();
                resources[name] = brush;
            }
            Draw.SetTheme(ParseColor(Ink), ParseColor(Accent));
        }
    }
}
