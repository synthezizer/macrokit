// The "presets" view: ready-made pages, and the user's own.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MacroKit
{
    public partial class Editor
    {
        // makes the view again, after something in it changed
        void ShowPresets()
        {
            wide.Content = null;
            RefreshView();
        }

        UIElement PresetsView()
        {
            var panel = new StackPanel();
            AddSaveBox(panel);
            if (engine.PagesToBringBack != null)
            {
                var back = MakeBoxButton("bring back my old pages", () =>
                {
                    if (engine.PagesAreUntouchedPreset || Ask("Your old pages come back and the ones you have now are gone. Go on?"))
                    {
                        engine.BringBackPages();
                        ShowPresets();
                    }
                });
                back.HorizontalAlignment = HorizontalAlignment.Left;
                back.Margin = new Thickness(0, 0, 0, 18);
                panel.Children.Add(back);
            }
            var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -14, 0) };
            foreach (var preset in engine.MyPresets.Concat(Presets.All))
            {
                bool isMine = engine.Config.MyPresets.Any(mine => mine.Name == preset.Name);
                var about = new StackPanel();
                about.Children.Add(new TextBlock { Text = preset.Name, FontWeight = FontWeights.Bold });
                about.Children.Add(new TextBlock
                {
                    Text = preset.About,
                    Foreground = DimmedBrush,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 8)
                });
                var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, -8) };
                void AddChoice(string text, string why, bool replace)
                {
                    var button = MakeBoxButton(text, () =>
                    {
                        engine.UsePreset(preset, replace);
                        ShowPresets();
                    });
                    button.ToolTip = why;
                    buttons.Children.Add(button);
                }
                AddChoice("use", "replaces your pages. you can bring them back", true);
                AddChoice("add to mine", "keeps your pages and puts these after them", false);
                if (isMine)
                {
                    buttons.Children.Add(MakeBoxButton("delete", () =>
                    {
                        if (Ask("Delete your preset \"" + preset.Name + "\"? The pages on your deck stay."))
                        {
                            engine.DeletePreset(preset.Name);
                            ShowPresets();
                        }
                    }));
                }
                var card = new DockPanel();
                DockPanel.SetDock(buttons, Dock.Bottom);
                card.Children.Add(buttons);
                card.Children.Add(about);
                cards.Children.Add(new Border
                {
                    BorderBrush = LineBrush,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(16, 14, 16, 14),
                    Margin = new Thickness(0, 0, 14, 14),
                    Child = card
                });
            }
            panel.Children.Add(cards);
            return MakeScroller(panel, "presets");
        }

        void AddSaveBox(StackPanel panel)
        {
            panel.Children.Add(MakeLabel("a preset is all your pages together. save the ones you have now:", 0));
            var row = new DockPanel { Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 18) };
            var name = new TextBox { MaxLength = 30 };
            var save = MakeBoxButton("save", () =>
            {
                var text = name.Text.Trim();
                if (text == "")
                {
                    status.Text = "give your preset a name first";
                    name.Focus();
                }
                else if (Presets.All.Any(preset => preset.Name.Equals(text, StringComparison.OrdinalIgnoreCase)))
                {
                    status.Text = "\"" + text + "\" comes with macrokit, pick another name";
                }
                else if (engine.Config.MyPresets.All(mine => mine.Name != text) || Ask("Replace your preset \"" + text + "\" with the pages you have now?"))
                {
                    engine.SaveAsPreset(text);
                    ShowPresets();
                    status.Text = "saved \"" + text + "\"";
                }
            });
            save.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(save, Dock.Right);
            row.Children.Add(save);
            row.Children.Add(name);
            panel.Children.Add(row);
        }

        bool Ask(string question) => MessageBox.Show(this, question, "macrokit", MessageBoxButton.OKCancel) == MessageBoxResult.OK;
    }
}
