// The buttons, labels and lists the window is built from.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MacroKit
{
    public partial class Editor
    {
        Brush ThemeBrush(string name) => (Brush)Application.Current.Resources[name];
        Brush ForegroundBrush => ThemeBrush("Fg");
        Brush BackgroundBrush => ThemeBrush("Bg");
        Brush DimmedBrush => ThemeBrush("Mid");
        Brush LineBrush => ThemeBrush("Line");

        // ---- building blocks ----
        Button MakeButton(object text, Action onClick)
        {
            var button = new Button { Content = text is string s ? new TextBlock { Text = s } : text };
            button.Click += (_, _) => onClick();
            if (button.Content is TextBlock textBlock)
            {
                textBlock.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { Source = button });
            }
            return button;
        }

        Button MakeBoxButton(string text, Action onClick)
        {
            var button = MakeButton(text, onClick);
            button.BorderBrush = LineBrush;
            button.BorderThickness = new Thickness(1);
            button.Padding = new Thickness(11, 5, 11, 5);
            button.Margin = new Thickness(0, 0, 8, 8);
            return button;
        }

        Button MakeChoice(string text, bool on, Action onClick)
        {
            var button = MakeBoxButton(text, onClick);
            button.Focusable = false;
            button.HorizontalContentAlignment = HorizontalAlignment.Center;
            button.Margin = new Thickness(0, 0, 6, 6);
            button.Padding = new Thickness(4, 6, 4, 6);
            if (on)
            {
                button.Background = button.BorderBrush = ForegroundBrush;
                button.Foreground = BackgroundBrush;
            }
            return button;
        }

        TextBlock MakeLabel(string text, double above = 18) => new()
        {
            Text = text,
            Foreground = DimmedBrush,
            Margin = new Thickness(0, above, 0, 8),
            TextWrapping = TextWrapping.Wrap
        };
        static ScrollViewer MakeScroller(UIElement content) => new()
        {
            Content = content,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false
        };

        Button MakeCheckbox(string text, bool on, Action<bool> set)
        {
            bool value = on;
            Button button = null;
            var dot = new Border { Width = 8, Height = 8, Visibility = on ? Visibility.Visible : Visibility.Hidden };
            var box = new Border
            {
                Width = 14,
                Height = 14,
                BorderThickness = new Thickness(1),
                Child = dot,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(box);
            panel.Children.Add(new TextBlock { Text = text });
            button = MakeButton(panel, () =>
            {
                value = !value;
                dot.Visibility = value ? Visibility.Visible : Visibility.Hidden;
                set(value);
            });
            button.Padding = new Thickness(0, 4, 8, 4);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            foreach (var (border, property) in new[] { (box, Border.BorderBrushProperty), (dot, Border.BackgroundProperty) })
            {
                border.SetBinding(property, new System.Windows.Data.Binding("Foreground") { Source = button });
            }
            return button;
        }

        // where each long view was scrolled to, so it stays in place when it is made again after a click
        readonly Dictionary<string, double> scrolledTo = new();

        ScrollViewer MakeScroller(UIElement content, string name)
        {
            var scroller = MakeScroller(content);
            scroller.Loaded += (_, _) => scroller.ScrollToVerticalOffset(scrolledTo.GetValueOrDefault(name));
            scroller.ScrollChanged += (_, args) =>
            {
                if (args.OriginalSource == scroller && args.VerticalChange != 0)
                {
                    scrolledTo[name] = args.VerticalOffset;
                }
            };
            return scroller;
        }

        /// <summary>A title, a line about it, a back button if there is a way back, and the content below.</summary>
        UIElement MakePanel(string title, TextBlock about, Action back, UIElement content)
        {
            var names = new StackPanel();
            names.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold });
            about.Foreground = DimmedBrush;
            about.FontSize = 12;
            about.TextTrimming = TextTrimming.CharacterEllipsis;
            about.Margin = new Thickness(0, 1, 0, 0);
            names.Children.Add(about);
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            if (back != null)
            {
                var button = MakeBoxButton("back", back);
                button.Margin = new Thickness(8, 0, 0, 0);
                button.VerticalAlignment = VerticalAlignment.Top;
                DockPanel.SetDock(button, Dock.Right);
                header.Children.Add(button);
            }
            header.Children.Add(names);
            var dock = new DockPanel();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(content);
            return dock;
        }

        UIElement MakeSearchList<T>(IEnumerable<T> items, Func<T, string> text, Func<T, object> row, Action<T> pick,
            Func<T, string> group = null, Func<T, object> drag = null, bool focus = true)
        {
            var dock = new DockPanel();
            var textBox = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
            var hint = new TextBlock { Text = "search", Foreground = DimmedBrush, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 8) };
            var searchBox = new Grid();
            searchBox.Children.Add(textBox);
            searchBox.Children.Add(hint);
            DockPanel.SetDock(searchBox, Dock.Top);
            dock.Children.Add(searchBox);
            var listBox = new ListBox();
            VirtualizingPanel.SetScrollUnit(listBox, ScrollUnit.Pixel);
            dock.Children.Add(listBox);
            var all = items.ToList();
            void Fill()
            {
                listBox.Items.Clear();
                string lastGroup = null;
                foreach (var item in all.Where(t => text(t).Contains(textBox.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    if (group != null && group(item) != lastGroup)
                    {
                        lastGroup = group(item);
                        listBox.Items.Add(new ListBoxItem { IsEnabled = false, Content = MakeLabel(lastGroup, listBox.Items.Count == 0 ? 0 : 12) });
                    }
                    listBox.Items.Add(new ListBoxItem { Tag = item, Content = row(item) });
                }
                if (textBox.Text != "" && listBox.Items.Count > 0)
                {
                    Move(1);
                }
            }
            // to the next or previous item, over the names of groups
            void Move(int step)
            {
                int index = listBox.SelectedIndex + step;
                while (index >= 0 && index < listBox.Items.Count && listBox.Items[index] is ListBoxItem { Tag: null })
                {
                    index += step;
                }
                if (index >= 0 && index < listBox.Items.Count)
                {
                    listBox.SelectedIndex = index;
                    listBox.ScrollIntoView(listBox.SelectedItem);
                }
            }
            void Go()
            {
                if (listBox.SelectedItem is ListBoxItem { Tag: T item })
                {
                    listBox.SelectedIndex = -1;
                    pick(item);
                }
            }
            textBox.TextChanged += (_, _) =>
            {
                hint.Visibility = textBox.Text == "" ? Visibility.Visible : Visibility.Hidden;
                Fill();
            };
            dock.PreviewKeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    Go();
                    args.Handled = true;
                }
                if (args.Key is Key.Down or Key.Up && textBox.IsKeyboardFocused)
                {
                    Move(args.Key == Key.Down ? 1 : -1);
                    args.Handled = true;
                }
            };
            listBox.PreviewMouseLeftButtonUp += (_, args) =>
            {
                if (ItemsControl.ContainerFromElement(listBox, args.OriginalSource as DependencyObject) is ListBoxItem)
                {
                    Go();
                }
            };
            if (drag != null)
            {
                Point from = default;
                ListBoxItem held = null;
                listBox.PreviewMouseLeftButtonDown += (_, args) =>
                {
                    from = args.GetPosition(listBox);
                    held = ItemsControl.ContainerFromElement(listBox, args.OriginalSource as DependencyObject) as ListBoxItem;
                };
                listBox.PreviewMouseMove += (_, args) =>
                {
                    var moved = args.GetPosition(listBox) - from;
                    if (args.LeftButton == MouseButtonState.Pressed && held is { Tag: T item } && Math.Abs(moved.X) + Math.Abs(moved.Y) > 10)
                    {
                        held = null;
                        DragDrop.DoDragDrop(listBox, drag(item), DragDropEffects.Move);
                        listBox.SelectedIndex = -1;
                    }
                };
            }
            Fill();
            dock.Loaded += (_, _) =>
            {
                if (focus && IsActive)
                {
                    textBox.Focus();
                }
            };
            return dock;
        }

        object MakeIconRow(ImageSource icon, string text, string right = null)
        {
            var dock = new DockPanel();
            dock.Children.Add(new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 12, 0) });
            if (right != null)
            {
                var textBlock = new TextBlock { Text = right, Foreground = DimmedBrush, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(textBlock, Dock.Right);
                dock.Children.Add(textBlock);
            }
            dock.Children.Add(new TextBlock
            {
                Text = text,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            return dock;
        }
    }
}
