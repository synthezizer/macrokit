// The "look" view, next to the deck: theme, effect, brightness and icons.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MacroKit
{
    public partial class Editor
    {
        UIElement LookPanel()
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };   // room for the scroll bar
            var config = engine.Config;
            panel.Children.Add(MakeLabel("theme", 0));
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -6, 0) };
            foreach (var theme in Theme.All)
            {   // every theme is shown in its own colours
                Brush B(string value) => new SolidColorBrush(Theme.ParseColor(value));
                bool on = theme.Name == config.Theme;
                var strip = new System.Windows.Controls.Primitives.UniformGrid
                {
                    Columns = 3,
                    Height = 8,
                    Margin = new Thickness(0, 7, 0, 0)
                };
                foreach (var value in new[] { theme.Accent, theme.Dimmed, theme.Ink })
                {
                    strip.Children.Add(new Border { Background = B(value) });
                }
                var column = new StackPanel();
                column.Children.Add(new TextBlock { Text = theme.Name, Foreground = B(theme.Foreground) });
                column.Children.Add(strip);
                var border = new Border
                {
                    Background = B(theme.Background),
                    BorderBrush = on ? ForegroundBrush : LineBrush,
                    BorderThickness = new Thickness(on ? 2 : 1),
                    Padding = new Thickness(on ? 8 : 9),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    Child = column
                };
                border.MouseEnter += (_, _) => border.BorderBrush = ForegroundBrush;
                border.MouseLeave += (_, _) => border.BorderBrush = on ? ForegroundBrush : LineBrush;
                border.MouseLeftButtonUp += (_, _) =>
                {
                    if (!on)
                    {
                        engine.SetTheme(theme.Name);
                    }
                };
                grid.Children.Add(border);
            }
            panel.Children.Add(grid);
            panel.Children.Add(MakeLabel(board.NoEffects ? "effect  (not on this deck, it is too slow)" : "effect"));
            var effects = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, -6, 0) };
            foreach (var name in Effects.Names)
            {
                effects.Children.Add(MakeChoice(name, name == config.Effect, () =>
                                {
                                    if (name == "picture")
                                    {
                                        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp" };
                                        if (dialog.ShowDialog(this) != true)
                                        {
                                            return;
                                        }
                                        config.Picture = dialog.FileName;
                                    }
                                    engine.SetEffect(name);
                                }));
            }
            panel.Children.Add(effects);
            panel.Children.Add(MakeLabel("brightness  " + config.Brightness + "%"));
            var slider = new Grid { Height = 18, Cursor = Cursors.Hand, Background = ThemeBrush("Faint") };
            slider.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(config.Brightness, GridUnitType.Star) });
            slider.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - config.Brightness, GridUnitType.Star) });
            slider.Children.Add(new Border { Background = ForegroundBrush });
            slider.MouseLeftButtonDown += (_, args) => engine.SetBrightness((int)Math.Round(args.GetPosition(slider).X / slider.ActualWidth * 20) * 5);
            panel.Children.Add(slider);
            panel.Children.Add(MakeLabel("icon pack  (app icons stay the same)"));
            var packs = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -6, 10) };
            foreach (var name in Draw.Packs)
            {
                bool on = name == config.Pack;
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var glyph in new[] { "play", "speaker-high", "microphone" })
                {
                    var image = new Image
                    {
                        Source = Draw.RenderIcon(glyph, Draw.Accent, 64, name),
                        Width = 26,
                        Height = 26,
                        Margin = new Thickness(0, 0, 3, 0)
                    };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    row.Children.Add(image);
                }
                var column = new StackPanel();
                column.Children.Add(row);
                column.Children.Add(new TextBlock { Text = name, Margin = new Thickness(0, 5, 0, 0) });
                var border = new Border
                {
                    Background = Brushes.Black,
                    BorderBrush = on ? ForegroundBrush : LineBrush,
                    BorderThickness = new Thickness(on ? 2 : 1),
                    Padding = new Thickness(on ? 8 : 9),
                    Margin = new Thickness(0, 0, 6, 6),
                    Cursor = Cursors.Hand,
                    Child = column
                };
                border.MouseEnter += (_, _) => border.BorderBrush = ForegroundBrush;
                border.MouseLeave += (_, _) => border.BorderBrush = on ? ForegroundBrush : LineBrush;
                border.MouseLeftButtonUp += (_, _) =>
                {
                    if (!on)
                    {
                        engine.SetIconPack(name);
                    }
                };
                packs.Children.Add(border);
            }
            panel.Children.Add(packs);
            AddOwnIconsChoice(panel);
            panel.Children.Add(MakeCheckbox("full colour", !config.Mono, value =>
            {
                config.Mono = !value;
                engine.Save();
            }));
            panel.Children.Add(MakeCheckbox("ripples, sweeps and intro", config.Animate, value =>
            {
                config.Animate = value;
                engine.Save();
            }));
            var intro = MakeBoxButton("play intro", engine.PlayIntro);
            intro.HorizontalAlignment = HorizontalAlignment.Left;
            intro.Margin = new Thickness(0, 10, 0, 0);
            panel.Children.Add(intro);
            return MakeScroller(panel, "look");
        }
    }
}
