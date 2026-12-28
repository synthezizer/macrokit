// The window for a sprite sheet without a spec: set the size of the icons, and click the ones that should replace a built-in icon.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace MacroKit
{
    /// <summary>Shows how a sheet is cut into icons before it is imported.</summary>
    public class SheetWindow : Window
    {
        readonly IconSheet sheet;
        readonly Canvas lines = new() { Background = Brushes.Transparent };
        readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 10) };
        readonly StackPanel names = new();
        readonly Button importButton;
        SheetIcon selected;

        public SheetWindow(IconSheet sheet)
        {
            this.sheet = sheet;
            Title = "macrokit sprite sheet";
            Width = 1000;
            Height = 660;
            MinWidth = 760;
            MinHeight = 460;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            Background = ThemeBrush("Bg");
            Foreground = ThemeBrush("Fg");
            FontFamily = (FontFamily)Application.Current.Resources["Mono"];
            FontSize = 13.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34,
                ResizeBorderThickness = new Thickness(5),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });

            var top = new DockPanel { Height = 46 };
            var closeButton = MakeButton("x", Close);
            closeButton.BorderThickness = new Thickness(0);
            closeButton.VerticalAlignment = VerticalAlignment.Center;
            WindowChrome.SetIsHitTestVisibleInChrome(closeButton, true);
            DockPanel.SetDock(closeButton, Dock.Right);
            top.Children.Add(closeButton);
            top.Children.Add(new TextBlock { Text = "sprite sheet: " + sheet.Name, FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });

            // the sheet, with a frame around every icon
            var picture = new Image { Source = sheet.Picture, Width = sheet.Picture.PixelWidth, Height = sheet.Picture.PixelHeight, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(picture, sheet.Picture.PixelWidth < 700 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            var both = new Grid { Width = picture.Width, Height = picture.Height };
            both.Children.Add(picture);
            both.Children.Add(lines);
            lines.MouseLeftButtonDown += (_, args) =>
            {
                var point = args.GetPosition(lines);
                selected = sheet.Icons.FirstOrDefault(icon => new Rect(icon.Area.X, icon.Area.Y, icon.Area.Width, icon.Area.Height).Contains(point));
                Refresh();
            };
            var frame = new Border { Background = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x28)), Padding = new Thickness(12), Child = new Viewbox { Child = both } };

            var side = new DockPanel();
            var sizes = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            AddNumber(sizes, "icon width", sheet.CellWidth, value => sheet.CellWidth = value);
            AddNumber(sizes, "icon height", sheet.CellHeight, value => sheet.CellHeight = value);
            AddNumber(sizes, "space around the sheet", sheet.Margin, value => sheet.Margin = value);
            AddNumber(sizes, "space between icons", sheet.Gap, value => sheet.Gap = value);
            DockPanel.SetDock(sizes, Dock.Top);
            side.Children.Add(sizes);
            DockPanel.SetDock(status, Dock.Top);
            side.Children.Add(status);
            importButton = MakeButton("import", () => DialogResult = true);
            importButton.HorizontalAlignment = HorizontalAlignment.Left;
            importButton.Margin = new Thickness(0, 12, 0, 0);
            DockPanel.SetDock(importButton, Dock.Bottom);
            side.Children.Add(importButton);
            side.Children.Add(new ScrollViewer { Content = names, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
            grid.Children.Add(frame);
            Grid.SetColumn(side, 2);
            grid.Children.Add(side);
            var root = new DockPanel { Margin = new Thickness(18, 0, 18, 18) };
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            root.Children.Add(grid);
            Content = new Border { Background = ThemeBrush("Bg"), BorderBrush = ThemeBrush("Line"), BorderThickness = new Thickness(1), Child = root };
            Refresh();
        }

        static Brush ThemeBrush(string name) => (Brush)Application.Current.Resources[name];

        static Button MakeButton(object content, Action onClick)
        {
            var button = new Button { Content = content, Focusable = false, BorderBrush = ThemeBrush("Line"), BorderThickness = new Thickness(1), Padding = new Thickness(11, 5, 11, 5) };
            button.Click += (_, _) => onClick();
            return button;
        }

        void AddNumber(Panel panel, string text, int value, Action<int> set)
        {
            var box = new TextBox { Text = value.ToString(), MaxLength = 4 };
            box.TextChanged += (_, _) =>
            {
                set(int.TryParse(box.Text, out int number) ? number : 0);
                selected = null;
                Refresh();
            };
            var column = new StackPanel { Margin = new Thickness(0, 0, 8, 10) };
            column.Children.Add(new TextBlock { Text = text, Foreground = ThemeBrush("Mid"), Margin = new Thickness(0, 0, 0, 6) });
            column.Children.Add(box);
            panel.Children.Add(column);
        }

        void Refresh()
        {
            lines.Children.Clear();
            names.Children.Clear();
            try
            {
                var place = selected?.Area;
                sheet.CutIntoCells();
                selected = sheet.Icons.FirstOrDefault(icon => icon.Area == place);
            }
            catch (IconSheetError error)
            {
                status.Text = "! " + error.Message;
                importButton.IsEnabled = false;
                return;
            }
            importButton.IsEnabled = sheet.Icons.Count > 0;
            double thin = Math.Max(1, Math.Max(sheet.Picture.PixelWidth, sheet.Picture.PixelHeight) / 500.0);
            foreach (var icon in sheet.Icons)
            {
                bool strong = icon == selected || icon.Name != "";
                var box = new Border { Width = icon.Area.Width, Height = icon.Area.Height, BorderThickness = new Thickness(icon == selected ? thin * 2 : thin), BorderBrush = ThemeBrush(strong ? "Fg" : "Mid"), Opacity = strong ? 1 : 0.6 };
                Canvas.SetLeft(box, icon.Area.X);
                Canvas.SetTop(box, icon.Area.Y);
                lines.Children.Add(box);
            }
            int named = sheet.Icons.Count(icon => icon.Name != "");
            status.Text = selected == null ? sheet.Icons.Count + " icons found, " + named + " replace a built-in one. click an icon to say which. the others you can pick for any key"
                : selected.Name == "" ? "which icon should this one replace?" : "replaces \"" + selected.Name + "\". pick another one, or click it to undo";
            if (selected != null)
            {
                ShowNames();
            }
        }

        void ShowNames()
        {
            var wrap = new WrapPanel();
            foreach (var name in Draw.Names)
            {
                bool on = selected.Name == name;
                var button = MakeButton(new Image { Source = Draw.RenderIcon(name, Draw.Accent, 64, Draw.Pack), Width = 32, Height = 32 }, () =>
                {
                    foreach (var other in sheet.Icons.Where(icon => icon.Name == name))
                    {
                        other.Name = "";   // one picture per icon
                    }
                    selected.Name = on ? "" : name;
                    Refresh();
                });
                button.ToolTip = name;
                button.Padding = new Thickness(7);
                button.BorderBrush = on ? ThemeBrush("Fg") : Brushes.Transparent;
                button.Opacity = !on && sheet.Icons.Any(icon => icon.Name == name) ? 0.35 : 1;
                wrap.Children.Add(button);
            }
            names.Children.Add(wrap);
        }
    }
}
