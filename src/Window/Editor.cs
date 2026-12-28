// The MacroKit window. It is one class spread over the Editor files in this folder.
//
//   rail      | page name and its settings       _ x      Editor.Rail.cs, Editor.PageBar.cs
//   pages     | deck                     | actions        Editor.Deck.cs, Editor.Actions.cs
//   presets   |                          |
//   look      | the selected key         |                Editor.KeyForm.cs
//   settings  |                          |
//
// "look" stands where the actions are. "presets" and "settings" use everything right of the rail.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace MacroKit
{
    /// <summary>The MacroKit window.</summary>
    public partial class Editor : Window
    {
        readonly Engine engine;
        readonly Board board;
        int keyCount => board.Count;
        readonly Border[] cells = new Border[Boards.MaxKeys];
        readonly Image[] images = new Image[Boards.MaxKeys];
        readonly StackPanel pageList = new(), viewList = new();
        readonly ContentControl heading = new() { VerticalAlignment = VerticalAlignment.Center, Focusable = false };
        readonly DockPanel deckArea = new();   // the deck, with the selected key under it
        readonly Border keyBox = new(), side = new();   // the selected key, and the box on the right
        readonly ContentControl wide = new() { Focusable = false };   // presets and settings
        readonly TextBlock connection = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap }, status = new() { TextTrimming = TextTrimming.CharacterEllipsis };
        public bool ReallyClose;   // really close (theme change rebuilds the window)
        public static string Tab = "key";   // key, look, presets or settings; kept when a theme change rebuilds the window
        string shownTab;
        static int selected;
        Point dragFrom;

        public Editor(Engine owner)
        {
            engine = owner;
            board = owner.Board;
            selected = Math.Min(selected, keyCount - 1);
            Title = "macrokit";
            Width = 1200;
            Height = 780;
            MinWidth = 1100;
            MinHeight = 700;
            Background = BackgroundBrush;
            Foreground = ForegroundBrush;
            FontFamily = (FontFamily)Application.Current.Resources["Mono"];
            FontSize = 13.5;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34,
                ResizeBorderThickness = new Thickness(5),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false
            });
            Icon = Logo.ForWindow();

            var root = new DockPanel();
            var rail = MakeRail();
            DockPanel.SetDock(rail, Dock.Left);
            root.Children.Add(rail);

            var main = new DockPanel { Margin = new Thickness(18, 0, 18, 12) };
            var top = new DockPanel { Height = 54 };
            foreach (var button in new[] { MakeButton("x", Close), MakeButton("_", () => WindowState = WindowState.Minimized) })
            {
                button.Padding = new Thickness(11, 4, 11, 4);
                button.VerticalAlignment = VerticalAlignment.Center;
                WindowChrome.SetIsHitTestVisibleInChrome(button, true);
                DockPanel.SetDock(button, Dock.Right);
                top.Children.Add(button);
            }
            top.Children.Add(heading);
            DockPanel.SetDock(top, Dock.Top);
            main.Children.Add(top);
            status.Foreground = DimmedBrush;
            status.Margin = new Thickness(0, 12, 0, 0);
            DockPanel.SetDock(status, Dock.Bottom);
            main.Children.Add(status);

            foreach (var box in new[] { keyBox, side })
            {
                box.BorderBrush = LineBrush;
                box.BorderThickness = new Thickness(1);
                box.Padding = new Thickness(16, 14, 16, 14);
            }
            keyBox.Height = 266;
            keyBox.Margin = new Thickness(0, 14, 0, 0);
            keyBox.Child = MakeKeyBox();
            DockPanel.SetDock(keyBox, Dock.Bottom);
            deckArea.Children.Add(keyBox);
            AddDeck();
            side.Margin = new Thickness(14, 0, 0, 0);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition());
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(side, 1);
            Grid.SetColumnSpan(wide, 2);
            body.Children.Add(deckArea);
            body.Children.Add(side);
            body.Children.Add(wide);
            main.Children.Add(body);
            root.Children.Add(main);
            Content = new Border
            {
                Background = BackgroundBrush,
                BorderBrush = LineBrush,
                BorderThickness = new Thickness(1),
                Child = root
            };

            engine.Effects.FrameDrawn += f =>
            {
                if (!frameWaiting)
                {
                    frameWaiting = true;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                    {
                        frameWaiting = false;
                        ShowEffectFrame(f);
                    });
                }
            };
            engine.FacesChanged += () =>
            {
                if (IsVisible)
                {
                    ShowFaces();
                }
            };
            engine.PageChanged += () =>
            {
                if (IsVisible)
                {
                    Refresh();
                }
            };
            IsVisibleChanged += (_, _) =>
            {
                if (IsVisible)
                {
                    Refresh();
                }
            };
            Updates.Changed += OnUpdateNews;
            Closed += (_, _) => Updates.Changed -= OnUpdateNews;
            PreviewKeyDown += OnKeyPressed;
            Closing += (_, args) =>
            {
                if (!ReallyClose)
                {
                    args.Cancel = true;
                    Hide();
                }
            };
        }

        // everything again: the page or something about the deck changed
        void Refresh()
        {
            RefreshRail();
            RefreshHeading();
            ShowFaces();
            SelectKey(selected, true);
        }

        void OpenView(string name)
        {
            Tab = name;
            showOwnIcons = false;
            picker = null;
            shownTab = null;
            RefreshView();
        }

        /// <summary>Shows what belongs to the view that is open: the keys, look, presets or settings.</summary>
        void RefreshView()
        {
            if (shownTab != Tab)
            {
                shownTab = Tab;
                bool showDeck = Tab is "key" or "look";
                deckArea.Visibility = side.Visibility = showDeck ? Visibility.Visible : Visibility.Collapsed;
                wide.Visibility = showDeck ? Visibility.Collapsed : Visibility.Visible;
                keyBox.Visibility = Tab == "key" ? Visibility.Visible : Visibility.Collapsed;
                deckBox.VerticalAlignment = Tab == "look" ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                side.Width = Tab == "look" ? 410 : 292;
                wide.Content = null;
                formState = actionListState = "";
                RefreshRail();
                RefreshHeading();
                ShowKeyHelp();
            }
            switch (Tab)
            {
                case "look":
                    side.Child = showOwnIcons ? OwnIconsPanel() : LookPanel();
                    break;
                case "presets":
                    wide.Content ??= PresetsView();   // only once, someone may be typing a name in it
                    break;
                case "settings":
                    wide.Content = SettingsView();
                    break;
                default:
                    RefreshKeyForm();
                    RefreshActions();
                    break;
            }
        }
    }
}
