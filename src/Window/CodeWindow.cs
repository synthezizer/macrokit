// The window for writing code on a key: the code on the left, help and examples on the right.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace MacroKit
{
    /// <summary>Edits the code of one key. Code only changes on "save", so a half-written line never runs.</summary>
    public class CodeWindow : Window
    {
        readonly Engine engine;
        readonly KeyDef key;
        readonly TextBox codeBox = new()
        {
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            FontSize = 14.5,
            Padding = new Thickness(12, 10, 12, 10)
        };
        readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, MinHeight = 38, Margin = new Thickness(0, 12, 0, 6) };
        readonly DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(400) };

        public CodeWindow(Engine engine, KeyDef key, string keyName)
        {
            this.engine = engine;
            this.key = key;
            Title = "macrokit code";
            Width = 1040;
            Height = 680;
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
            var closeButton = MakeButton("x", Close, false);
            closeButton.VerticalAlignment = VerticalAlignment.Center;
            WindowChrome.SetIsHitTestVisibleInChrome(closeButton, true);
            DockPanel.SetDock(closeButton, Dock.Right);
            top.Children.Add(closeButton);
            top.Children.Add(new TextBlock { Text = "code on " + keyName, FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });

            var buttons = new WrapPanel();
            buttons.Children.Add(MakeButton("save", Save));
            buttons.Children.Add(MakeButton("save and run", SaveAndRun));
            buttons.Children.Add(MakeButton("stop", () => engine.CodeOn(key)?.StopAll()));
            var left = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            left.Children.Add(buttons);
            DockPanel.SetDock(status, Dock.Bottom);
            left.Children.Add(status);
            left.Children.Add(codeBox);

            var help = new ScrollViewer { Content = MakeHelp(), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            grid.Children.Add(left);
            Grid.SetColumn(help, 2);
            grid.Children.Add(help);

            var root = new DockPanel { Margin = new Thickness(18, 0, 18, 14) };
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);
            root.Children.Add(grid);
            Content = new Border { Background = ThemeBrush("Bg"), BorderBrush = ThemeBrush("Line"), BorderThickness = new Thickness(1), Child = root };

            codeBox.Text = key["code"].Replace("\r", "").Replace("\n", "\r\n");
            codeBox.TextChanged += (_, _) => ShowStatus();
            codeBox.PreviewKeyDown += OnCodeKey;
            watch.Tick += (_, _) => ShowStatus();
            watch.Start();
            ShowStatus();
            Loaded += (_, _) =>
            {
                codeBox.Focus();
                codeBox.CaretIndex = codeBox.Text.Length;
            };
            Closing += (_, _) =>
            {
                watch.Stop();
                if (IsChanged && MessageBox.Show(this, "Save the changes to this code?", "macrokit", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    Save();
                }
            };
        }

        string Code => codeBox.Text.Replace("\r", "");
        bool IsChanged => Code != key["code"];

        static Brush ThemeBrush(string name) => (Brush)Application.Current.Resources[name];

        Button MakeButton(string text, Action onClick, bool framed = true)
        {
            var button = new Button { Content = text, Focusable = false };
            if (framed)
            {
                button.BorderBrush = ThemeBrush("Line");
                button.BorderThickness = new Thickness(1);
                button.Padding = new Thickness(11, 5, 11, 5);
                button.Margin = new Thickness(0, 0, 8, 8);
            }
            button.Click += (_, _) => onClick();
            return button;
        }

        // ---- saving and running ----
        void Save()
        {
            key["code"] = Code;
            engine.Save();
            ShowStatus();
        }

        void SaveAndRun()
        {
            Save();
            engine.CodeOn(key)?.Restart();
        }

        /// <summary>Says whether the code can be read and, once it is saved, how the last run went.</summary>
        void ShowStatus()
        {
            var program = new MacroProgram(Code);
            var code = IsChanged ? null : engine.CodeOn(key);
            string text;
            if (program.Error != null)
            {
                text = "! " + program.Error.Text;
            }
            else if (!engine.Config.Advanced)
            {
                text = "looks good, but \"advanced\" is off in settings, so it won't run";
            }
            else if (code?.Problem != null)
            {
                text = "! " + code.Problem;
            }
            else
            {
                text = code?.IsRunning == true ? "running" : Code.Trim() == "" ? "write something, or start with an example" : "looks good" + (IsChanged ? ", not saved yet" : "");
            }
            status.Text = text + "\nline " + (codeBox.GetLineIndexFromCharacterIndex(codeBox.CaretIndex) + 1);
            status.Foreground = ThemeBrush(text.StartsWith('!') ? "Fg" : "Mid");
        }

        // ---- typing help ----
        void OnCodeKey(object sender, KeyEventArgs args)
        {
            if (args.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Save();
                args.Handled = true;
            }
            else if (args.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None)
            {
                codeBox.SelectedText = "  ";
                codeBox.CaretIndex = codeBox.SelectionStart + codeBox.SelectionLength;
                args.Handled = true;
            }
            else if (args.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {   // the new line starts as far in as this one, and further in after "if", "repeat" and so on
                int caret = codeBox.SelectionStart, start = codeBox.Text.LastIndexOf('\n', Math.Max(0, caret - 1), Math.Max(0, caret)) + 1;
                var line = codeBox.Text[start..caret];
                var words = line.TrimStart();
                var indent = line[..(line.Length - words.Length)];
                if (words.Split(' ')[0].ToLowerInvariant() is "if" or "else" or "repeat" or "while" or "every" or "when" or "at")
                {
                    indent += "  ";
                }
                codeBox.SelectedText = "\r\n" + indent;
                codeBox.CaretIndex = codeBox.SelectionStart + codeBox.SelectionLength;
                args.Handled = true;
            }
        }

        // ---- help ----
        StackPanel MakeHelp()
        {
            var panel = new StackPanel();
            void Title(string text) => panel.Children.Add(new TextBlock { Text = text, FontWeight = FontWeights.Bold, Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 16, 0, 6) });
            Title("examples");
            var examples = new WrapPanel();
            foreach (var (name, code) in MacroGuide.Examples)
            {
                examples.Children.Add(MakeButton(name, () => AddExample(code)));
            }
            panel.Children.Add(examples);
            foreach (var (title, lines) in MacroGuide.Help)
            {
                Title(title);
                foreach (var line in lines)
                {
                    var parts = line.Split('|');
                    var row = new Grid { Margin = new Thickness(0, 0, 8, 4) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(205) });
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    row.Children.Add(new TextBlock { Text = parts[0], FontSize = 12, TextWrapping = TextWrapping.Wrap });
                    var meaning = new TextBlock { Text = parts[1], FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = ThemeBrush("Mid") };
                    Grid.SetColumn(meaning, 1);
                    row.Children.Add(meaning);
                    panel.Children.Add(row);
                }
            }
            return panel;
        }

        // goes below what is already there, so nothing is ever overwritten
        void AddExample(string code)
        {
            var before = codeBox.Text.TrimEnd();
            codeBox.Text = (before == "" ? "" : before + "\r\n\r\n") + code.Replace("\r", "").Replace("\n", "\r\n");
            codeBox.CaretIndex = codeBox.Text.Length;
            codeBox.ScrollToEnd();
            codeBox.Focus();
        }
    }
}
