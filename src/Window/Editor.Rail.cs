// The rail on the left: the pages, the other views, and which deck is connected.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Shell;

namespace MacroKit
{
    public partial class Editor
    {
        Border MakeRail()
        {
            var dock = new DockPanel { Margin = new Thickness(12, 0, 12, 12) };
            var title = new StackPanel { Orientation = Orientation.Horizontal, Height = 38, Margin = new Thickness(10, 16, 0, 0) };
            var logo = new Image { Source = Logo.Picture(48), Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top };
            title.Children.Add(logo);
            title.Children.Add(new TextBlock { Text = "macrokit", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 0) });
            DockPanel.SetDock(title, Dock.Top);
            dock.Children.Add(title);

            connection.Margin = new Thickness(10, 14, 0, 0);
            DockPanel.SetDock(connection, Dock.Bottom);
            dock.Children.Add(connection);
            var views = new Border { BorderBrush = LineBrush, BorderThickness = new Thickness(0, 1, 0, 1), Padding = new Thickness(0, 10, 0, 10), Child = viewList };
            DockPanel.SetDock(views, Dock.Bottom);
            dock.Children.Add(views);

            var pagesLabel = MakeLabel("pages", 0);
            pagesLabel.Margin = new Thickness(10, 0, 0, 8);
            DockPanel.SetDock(pagesLabel, Dock.Top);
            dock.Children.Add(pagesLabel);
            dock.Children.Add(MakeScroller(pageList));
            return new Border { Width = 196, BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 1, 0), Child = dock };
        }

        void RefreshRail()
        {
            pageList.Children.Clear();
            for (int i = 0; i < engine.Config.Pages.Count; i++)
            {
                int number = i;
                var page = engine.Config.Pages[i];
                var button = MakeRailButton((i + 1) + " " + page.Name, page.Skip ? "mode" : page.AppId != null ? "app" : "", i == engine.PageIndex && Tab == "key", () =>
                {
                    OpenView("key");
                    engine.GoToPage(number);
                });
                button.ToolTip = page.AppId != null ? page.Name + ", shows with " + page.AppName : page.Name;
                if (i == engine.PageIndex)
                {   // still marked while another view is open
                    button.BorderBrush = Tab == "key" ? ForegroundBrush : LineBrush;
                }
                pageList.Children.Add(button);
            }
            pageList.Children.Add(MakeRailButton("+ new page", "", false, () =>
            {
                engine.Config.Pages.Add(new Page { Name = UniquePageName("page") });
                engine.Config.Save();
                OpenView("key");
                engine.GoToPage(engine.Config.Pages.Count - 1);
            }));

            viewList.Children.Clear();
            foreach (var name in new[] { "presets", "look", "settings" })
            {
                viewList.Children.Add(MakeRailButton(name, "", name == Tab, () => OpenView(name)));
            }

            if (Updates.NewVersion != null)
            {
                viewList.Children.Add(MakeRailButton("update", Updates.NewVersion, false, () => OpenView("settings")));
            }

            connection.Text = (engine.Deck.Connected ? "■ " + board.Name + " connected" : engine.Deck.UnknownId != null ? "□ unknown deck, see settings" : "□ deck not connected") + (SystemActions.OtherDeckApp() is { } other ? "\n! close " + other + ", both draw on the deck" : "");
            connection.Foreground = engine.Deck.Connected ? ForegroundBrush : DimmedBrush;
        }

        // a button as wide as the rail, with a small note on the right
        Button MakeRailButton(string text, string note, bool on, System.Action onClick)
        {
            var row = new DockPanel();
            foreach (var (part, side) in new[] { (note, Dock.Right), (text, Dock.Left) })
            {
                var textBlock = new TextBlock { Text = part, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                if (side == Dock.Right)
                {
                    textBlock.FontSize = 11;
                    textBlock.Opacity = 0.65;
                    textBlock.Margin = new Thickness(8, 0, 0, 0);
                }
                DockPanel.SetDock(textBlock, side);
                row.Children.Add(textBlock);
            }
            var button = MakeButton(row, onClick);
            foreach (TextBlock textBlock in row.Children)
            {
                textBlock.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { Source = button });
            }
            button.Focusable = false;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new Thickness(9, 6, 9, 6);
            button.Margin = new Thickness(0, 0, 0, 3);
            button.BorderThickness = new Thickness(1);
            button.BorderBrush = System.Windows.Media.Brushes.Transparent;
            if (on)
            {
                button.Background = ForegroundBrush;
                button.Foreground = BackgroundBrush;
            }
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }
    }
}
