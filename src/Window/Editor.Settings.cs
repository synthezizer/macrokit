// The "settings" view.
using System;
using System.Windows;
using System.Windows.Controls;

namespace MacroKit
{
    public partial class Editor
    {
        UIElement SettingsView()
        {
            var config = engine.Config;
            StackPanel general = new(), updates = new(), deck = new(), streaming = new();
            void Add(StackPanel panel, string title, string why, bool on, Action<bool> set)
            {
                panel.Children.Add(MakeCheckbox(title, on, set));
                panel.Children.Add(new TextBlock
                {
                    Text = why,
                    Foreground = DimmedBrush,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(24, 0, 0, 14)
                });
            }
            Add(general, "start with windows", "opens hidden in the tray", SystemActions.Autostart, value => SystemActions.Autostart = value);
            Add(general, "use the internet", "only for website icons and playlist covers", config.Online, value =>
            {
                config.Online = WebPictures.Allowed = value;
                engine.Save();
            });
            Add(general, "advanced", "adds \"code a macro\" to the actions. Code can do anything you can do on this pc, so only use code you understand. Off stops all of it", config.Advanced, value =>
            {
                config.Advanced = value;
                engine.Save();
            });
            var folder = MakeBoxButton("open settings folder", () => SystemActions.OpenWithWindows(Config.Folder));
            folder.HorizontalAlignment = HorizontalAlignment.Left;
            general.Children.Add(folder);

            Add(updates, "check every day", "asks github if there is a new version. It is never installed by itself", config.CheckUpdates, value =>
            {
                config.CheckUpdates = value;
                Updates.CheckDaily(value);
                engine.Save();
            });
            AddUpdateSection(updates);

            AddDeckSection(deck);
            if (board.HasLightRing)
            {
                Add(deck, "led bar in theme colour", "double click the deck's led button first", config.LedBar, value =>
                {
                    config.LedBar = value;
                    engine.ApplyLightRing();
                    engine.Save();
                });
            }
            Add(deck, "rows are flipped", "tick this if the top and bottom rows are swapped", config.FlipRows, value =>
            {
                config.FlipRows = value;
                engine.Save();
            });
            AddObsSection(streaming);

            StackPanel left = new() { Margin = new Thickness(0, 0, 7, 0) }, right = new() { Margin = new Thickness(7, 0, 0, 0) };
            left.Children.Add(MakeSection("general", general));
            left.Children.Add(MakeSection("updates", updates));
            right.Children.Add(MakeSection("deck", deck));
            right.Children.Add(MakeSection("streaming with obs", streaming));
            var columns = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            columns.Children.Add(left);
            columns.Children.Add(right);
            return MakeScroller(columns, "settings");
        }

        // a box with a name on top
        Border MakeSection(string title, UIElement content)
        {
            var panel = new StackPanel();
            panel.Children.Add(MakeLabel(title, 0));
            panel.Children.Add(content);
            return new Border
            {
                BorderBrush = LineBrush,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 14),
                Child = panel
            };
        }

        void AddUpdateSection(StackPanel panel)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "macrokit " + Program.Version + (Updates.Message == "" ? "" : ": " + Updates.Message),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });
            if (Updates.Busy)
            {
                return;
            }
            var button = Updates.NewVersion == null ? MakeBoxButton("check now", () => _ = Updates.Check())
                : Updates.IsInstalled ? MakeBoxButton("install " + Updates.NewVersion, () => _ = Updates.Install())
                : MakeBoxButton("open the download page", () => SystemActions.OpenWithWindows(Updates.DownloadPage));
            button.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(button);
        }

        // comes from a background thread
        void OnUpdateNews() => Dispatcher.BeginInvoke(() =>
        {
            if (!IsVisible)
            {
                return;   // everything is made again when the window opens
            }
            RefreshRail();
            if (Tab == "settings")
            {
                RefreshView();
            }
        });

        void AddObsSection(StackPanel panel)
        {
            var now = engine.Obs.Now;
            void Line(string text, bool small) => panel.Children.Add(new TextBlock
            {
                Text = text,
                Foreground = small ? DimmedBrush : ForegroundBrush,
                FontSize = small ? 12 : 14,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });
            Line(now.Connected ? "connected, " + now.Scenes.Length + (now.Scenes.Length == 1 ? " scene" : " scenes") : now.Problem == "" ? "looking for obs..." : now.Problem, false);
            if (now.Connected)
            {
                var button = MakeBoxButton("add a stream page", () =>
                {
                    Tab = "key";
                    engine.AddStreamPage(UniquePageName("stream"));
                });
                button.HorizontalAlignment = HorizontalAlignment.Left;
                panel.Children.Add(button);
            }
            else
            {
                Line(ObsHelp, true);
            }
        }

        // the deck, and for the Mirabox kind a way to say what it is: unknown clones, or an id that is used for two decks
        void AddDeckSection(StackPanel panel)
        {
            string id = engine.Deck.Connected ? engine.Deck.UsbId : engine.Deck.UnknownId;
            panel.Children.Add(new TextBlock { Text = engine.Deck.Connected ? board.Name + "  " + id : id != null ? "unknown deck  " + id : "none connected", TextWrapping = TextWrapping.Wrap });
            if (id != null && (!engine.Deck.Connected || board.Protocol == Protocol.Mirabox))
            {
                engine.Config.Decks.TryGetValue(id, out var pick);
                if (pick != null || !engine.Deck.Connected)
                {
                    showDeckKinds = true;
                }
                if (!showDeckKinds)
                {
                    var button = MakeBoxButton("wrong keys or pictures?", () =>
                    {
                        showDeckKinds = true;
                        RefreshView();
                    });
                    button.HorizontalAlignment = HorizontalAlignment.Left;
                    button.Margin = new Thickness(0, 10, 0, 0);
                    panel.Children.Add(button);
                }
                else
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = "pick what it looks like. if the pictures are turned or missing, try the next one",
                        Foreground = DimmedBrush,
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 8)
                    });
                    var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, -6, 0) };
                    if (Boards.All.ContainsKey(id))
                    {
                        grid.Children.Add(MakeChoice("automatic", pick == null, () => engine.PickDeckKind(id, null)));
                    }
                    foreach (var (name, _) in Boards.Kinds)
                    {
                        grid.Children.Add(MakeChoice(name, name == pick, () => engine.PickDeckKind(id, name)));
                    }
                    panel.Children.Add(grid);
                }
            }
            panel.Children.Add(new Border { Height = 12 });
        }

        static bool showDeckKinds;
    }
}
