// The box under the deck: what the selected key does and how it looks.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MacroKit
{
    public partial class Editor
    {
        readonly Image preview = new() { Width = 72, Height = 72 };
        readonly TextBlock keyTitle = new()
        {
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        }, keySub = new() { FontSize = 12, Margin = new Thickness(0, 1, 0, 7) };
        readonly StackPanel slotBar = new() { Orientation = Orientation.Horizontal }, keyButtons = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        readonly ContentControl keyFields = new() { Focusable = false };
        KeyDef copiedKey, slotKey;
        int slot, slotPage;
        string formState = "";   // what the form shows now. empty = make it again

        // the parts that are always there. RefreshKeyForm fills them
        UIElement MakeKeyBox()
        {
            RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
            var previewBox = new Border
            {
                Child = preview,
                Background = Brushes.Black,
                BorderBrush = LineBrush,
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 14, 0)
            };
            keySub.Foreground = DimmedBrush;
            var names = new StackPanel();
            names.Children.Add(keyTitle);
            names.Children.Add(keySub);
            names.Children.Add(slotBar);
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            header.Children.Add(previewBox);
            DockPanel.SetDock(keyButtons, Dock.Right);
            header.Children.Add(keyButtons);
            header.Children.Add(names);
            var dock = new DockPanel();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            dock.Children.Add(keyFields);
            return dock;
        }

        /// <summary>Selects a key. With keep, the view and a list that is open stay as they are.</summary>
        void SelectKey(int i, bool keep = false)
        {
            if (!keep || i != selected || engine.PageIndex != pickerPage)
            {
                picker = null;
            }
            if (!keep)
            {
                Tab = "key";
            }
            if (i != selected)
            {
                slot = 0;
            }
            selected = i;
            preview.Source = images[i].Source;
            for (int key = 0; key < keyCount; key++)
            {
                cells[key].BorderBrush = key == i ? ForegroundBrush : LineBrush;
            }
            ShowKeyHelp();
            RefreshView();
        }

        void ShowKeyHelp() =>
            status.Text = Tab == "look" ? "click a key to set it up" : Tab != "key" ? "" : !engine.Page.Keys.ContainsKey(selected) ? "drag an action onto a key, or click one for the selected key" : "drag to swap   ctrl+c copy   ctrl+v paste   del clear   enter test   ctrl+z undo";

        string KeyName => selected >= board.GridCount ? board.ExtraNames[selected - board.GridCount] : "key " + (selected + 1) + (!board.CanPress(selected) ? ", only a screen" : board.HasScreen(selected) ? "" : ", no screen");
        // slot: 0 tap, 1 double tap, 2 hold
        static readonly string[] SlotNames = { "tap", "double tap", "hold" };
        KeyDef ActionInSlot(KeyDef main) => slot == 0 ? main : slot == 1 ? main?.Double : main?.Hold;

        const string PageKeyHelp = "every page needs its page keys. drag them to another corner if you like";

        // a page key that can't be removed or replaced
        bool MustStay(int i) => Navigation.MustStay(engine.Config.Pages, engine.Page, i, board);

        // the last key that was replaced or cleared, for ctrl+z
        (Page page, int key, string before)? lastChange;

        void RememberKey()
        {
            engine.Page.Keys.TryGetValue(selected, out var main);
            lastChange = (engine.Page, selected, main == null ? null : JsonSerializer.Serialize(main));
        }

        void Undo()
        {
            if (lastChange is not { } change || !engine.Config.Pages.Contains(change.page))
            {
                status.Text = "nothing to undo";
                return;
            }
            if (engine.Page != change.page)
            {
                engine.GoToPage(engine.Config.Pages.IndexOf(change.page));
            }
            if (MustStay(change.key))
            {   // the page keys were moved there in the meantime
                status.Text = PageKeyHelp;
                return;
            }
            lastChange = null;
            if (change.before == null)
            {
                change.page.Keys.Remove(change.key);
            }
            else
            {
                change.page.Keys[change.key] = JsonSerializer.Deserialize<KeyDef>(change.before);
            }
            engine.Save();
            SelectKey(change.key);
        }

        /// <summary>Sets or clears what the selected key does. False = it has to stay as it is.</summary>
        bool SetActionInSlot(KeyDef key)
        {
            if (slot == 0 && MustStay(selected))
            {
                status.Text = PageKeyHelp;
                return false;
            }
            RememberKey();
            var keys = engine.Page.Keys;
            keys.TryGetValue(selected, out var main);
            if (slot > 0 && main == null && key != null)
            {
                main = keys[selected] = ActionCatalog.New("none");
                slotKey = main;
            }   // a key that only does something on hold
            if (slot == 1 && main != null)
            {
                main.Double = key;
            }
            else if (slot == 2 && main != null)
            {
                main.Hold = key;
            }
            else if (key == null)
            {
                keys.Remove(selected);
            }
            else
            {
                key.Double = main?.Double;
                key.Hold = main?.Hold;
                keys[selected] = key;
            }
            engine.Save();
            SelectKey(selected);
            return true;
        }

        void RefreshSlotBar(KeyDef main)
        {
            slotBar.Children.Clear();
            for (int i = 0; i < 3; i++)
            {
                int number = i;
                bool set = (i == 0 ? main : i == 1 ? main?.Double : main?.Hold) != null;
                var button = MakeChoice((set ? "" : "+ ") + SlotNames[i], i == slot, () =>
                {
                    slot = number;
                    picker = null;
                    RefreshView();
                });
                button.Padding = new Thickness(12, 5, 12, 5);
                button.Margin = new Thickness(0, 0, 6, 0);
                if (!set && i != slot)
                {
                    button.Foreground = DimmedBrush;
                }
                slotBar.Children.Add(button);
            }
        }

        void RefreshKeyForm()
        {
            engine.Page.Keys.TryGetValue(selected, out var main);
            if (main != slotKey || slotPage != engine.PageIndex)
            {
                slotKey = main;
                slotPage = engine.PageIndex;
                slot = 0;
            }
            var def = ActionInSlot(main);
            string where = KeyName + (slot == 0 ? "" : ", " + SlotNames[slot]);
            // don't rebuild while the user is typing in it
            string state = engine.PageIndex + "/" + selected + "/" + slot + "/" + (main?.GetHashCode() ?? 0) + "/" + (def?.GetHashCode() ?? 0)
                + (def?.Type.StartsWith("obs.") == true ? engine.Obs.Now.Problem : "");
            if (state == formState)
            {
                return;
            }
            formState = state;
            RefreshSlotBar(main);
            keyButtons.Children.Clear();
            keySub.Text = where + (def?.Type == "app" ? ", app" : "");
            if (def == null)
            {
                keyTitle.Text = slot == 0 ? "empty" : "no " + SlotNames[slot] + " yet";
                var panel = new StackPanel();
                AddNote(panel, slot == 0 ? "click an action on the right to put it here, or drag one onto any key." : "click an action on the right for it.");
                AddSlotNotes(panel);
                keyFields.Content = MakeScroller(panel);
                return;
            }
            keyTitle.Text = def.Type == "app" && def["name"] != "" ? def["name"] : ActionCatalog.Get(def.Type)?.Name ?? def.Type;
            keyButtons.Children.Add(MakeBoxButton("test", () => engine.RunAction(def)));
            if (slot > 0 || !MustStay(selected))
            {
                keyButtons.Children.Add(MakeBoxButton(slot == 0 ? "clear" : "remove", ClearKey));
            }
            foreach (Button button in keyButtons.Children)
            {
                button.Margin = new Thickness(8, 0, 0, 0);
            }
            keyFields.Content = MakeKeyForm(def);
        }

        void AddNote(StackPanel panel, string text) => panel.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = DimmedBrush,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 12, 0, 0)
        });

        // what is special about a double tap or a hold
        void AddSlotNotes(StackPanel panel)
        {
            if (slot == 1)
            {
                AddNote(panel, "With a double tap set, a single tap on this key runs a quarter second later, because it waits for a second one.");
            }
            if (slot == 2)
            {
                AddNote(panel, "Keep the key down for half a second. The tap action then runs when you let go, not when you press.");
            }
            if (board.TapOnly && slot == 2)
            {
                AddNote(panel, "This deck doesn't tell when a key is let go, so hold actions never run on it.");
            }
        }

        /// <summary>The form for one key: on the left what it does, on the right how it looks.</summary>
        UIElement MakeKeyForm(KeyDef keyDef)
        {
            StackPanel panel = new(), looks = new();
            var act = ActionCatalog.Get(keyDef.Type);
            if (act == null)
            {
                AddNote(panel, "this version doesn't know this action. click another one on the right.");
                return panel;
            }
            void Cap(string text) => panel.Children.Add(MakeLabel(text, panel.Children.Count == 0 ? 0 : 16));
            TextBox Input(string value, Action<string> set, StackPanel where = null)
            {
                var textBox = new TextBox { Text = value };
                textBox.TextChanged += (_, _) =>
                {
                    set(textBox.Text);
                    engine.Update();
                };
                textBox.LostKeyboardFocus += (_, _) => engine.Save();
                (where ?? panel).Children.Add(textBox);
                return textBox;
            }
            foreach (var field in act.Fields)
            {
                if (field.Kind == "bool")
                {
                    panel.Children.Add(MakeCheckbox(field.Name, keyDef[field.Key] == "1", value =>
                    {
                        keyDef[field.Key] = value ? "1" : "0";
                        engine.Save();
                    }));
                    continue;
                }
                Cap(field.Name + (field.Hint == "" ? "" : "  e.g. " + field.Hint));
                switch (field.Kind)
                {
                    case "code":
                        AddCodeField(panel, keyDef);
                        break;
                    case "app":
                        {
                            var button = MakeBoxButton(keyDef["name"] == "" ? "pick an app" : keyDef["name"] + "  (change)", () => ShowAppPicker(keyDef));
                            button.Margin = new Thickness(0, 0, 0, 8);
                            panel.Children.Add(button);
                            break;
                        }
                    case "path":
                        {
                            var textBox = Input(keyDef["path"], value => keyDef["path"] = value.Trim().Trim('"'));
                            var wrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
                            wrap.Children.Add(MakeBoxButton("file", () =>
                            {
                                var dialog = new Microsoft.Win32.OpenFileDialog();
                                if (dialog.ShowDialog(this) == true)
                                {
                                    textBox.Text = dialog.FileName;
                                    engine.Save();
                                }
                            }));
                            wrap.Children.Add(MakeBoxButton("folder", () =>
                            {
                                var dialog = new Microsoft.Win32.OpenFolderDialog();
                                if (dialog.ShowDialog(this) == true)
                                {
                                    textBox.Text = dialog.FolderName;
                                    engine.Save();
                                }
                            }));
                            panel.Children.Add(wrap);
                            break;
                        }
                    case "page":
                        {
                            var wrap = new WrapPanel();
                            foreach (var page in engine.Config.Pages)
                            {
                                var name = page.Name;
                                var button = MakeButton(name, () =>
                                {
                                    keyDef[field.Key] = name;
                                    engine.Save();
                                    formState = "";
                                    SelectKey(selected);
                                });
                                if (keyDef[field.Key] == name)
                                {
                                    button.Background = ForegroundBrush;
                                    button.Foreground = BackgroundBrush;
                                }
                                wrap.Children.Add(button);
                            }
                            panel.Children.Add(wrap);
                            break;
                        }
                    case "obs.scene" or "obs.sound" or "obs.source":
                        AddObsChoices(panel, field.Kind, Input(keyDef[field.Key], value => keyDef[field.Key] = value));
                        break;
                    case "hotkey":
                        {
                            var textBox = new TextBox { Text = keyDef["keys"], IsReadOnly = true };
                            textBox.PreviewKeyDown += (_, args) =>
                            {
                                args.Handled = true;
                                var key = args.Key == Key.System ? args.SystemKey : args.Key;
                                if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
                                {
                                    return;
                                }
                                var modifiers = Keyboard.Modifiers;
                                var parts = new List<string>();
                                if (modifiers.HasFlag(ModifierKeys.Control))
                                {
                                    parts.Add("Ctrl");
                                }
                                if (modifiers.HasFlag(ModifierKeys.Shift))
                                {
                                    parts.Add("Shift");
                                }
                                if (modifiers.HasFlag(ModifierKeys.Alt))
                                {
                                    parts.Add("Alt");
                                }
                                parts.Add(key.ToString());
                                textBox.Text = keyDef["keys"] = string.Join("+", parts);
                                engine.Save();
                            };
                            panel.Children.Add(textBox);
                            panel.Children.Add(MakeBoxButton("add win key", () =>
                            {
                                if (keyDef["keys"] != "" && !keyDef["keys"].StartsWith("Win+"))
                                {
                                    textBox.Text = keyDef["keys"] = "Win+" + keyDef["keys"];
                                    engine.Save();
                                }
                            }));
                            break;
                        }
                    default:
                        Input(keyDef[field.Key], value => keyDef[field.Key] = value);
                        break;
                }
            }
            if (act.Fields.Length == 0)
            {
                AddNote(panel, "nothing to set for this action.");
            }
            if (keyDef.Type.StartsWith("obs.") && !engine.Obs.Now.Connected && engine.Obs.Now.Problem != "")
            {
                AddNote(panel, engine.Obs.Now.Problem + "\n" + ObsHelp);
            }
            if (keyDef.Type == "obs.clip")
            {
                AddNote(panel, "Saves what just happened. OBS has to keep the last moments for that: settings > output > replay buffer. The first press starts it, every press after that saves a clip.");
            }
            AddSlotNotes(looks);
            if (slot == 0)
            {
                looks.Children.Add(MakeLabel("label (optional)", 0));
                Input(keyDef.Label ?? "", value => keyDef.Label = value, looks);
                looks.Children.Add(MakeLabel("icon", 14));
                var wrap = new WrapPanel();
                wrap.Children.Add(MakeBoxButton("pick icon", () => ShowIconPicker(keyDef)));
                wrap.Children.Add(MakeBoxButton("use image", () =>
                {
                    var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico" };
                    if (dialog.ShowDialog(this) == true)
                    {
                        keyDef.Image = dialog.FileName;
                        keyDef.Glyph = null;
                        engine.Save();
                        formState = "";
                        SelectKey(selected);
                    }
                }));
                if (keyDef.Glyph != null || keyDef.Image != null)
                {
                    wrap.Children.Add(MakeBoxButton("default", () =>
                    {
                        keyDef.Glyph = keyDef.Image = null;
                        engine.Save();
                        formState = "";
                        SelectKey(selected);
                    }));
                }
                looks.Children.Add(wrap);
                if (MustStay(selected))
                {
                    AddNote(looks, PageKeyHelp);
                }
            }
            var columns = new Grid();
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var (does, look) = (MakeScroller(panel), MakeScroller(looks));
            Grid.SetColumn(look, 2);
            columns.Children.Add(does);
            columns.Children.Add(look);
            return columns;
        }

        const string ObsHelp = "One time, in obs: tools > websocket server settings > tick \"enable websocket server\" > ok. MacroKit reads the password from obs's own settings.";

        // the names OBS knows, to click instead of typing them
        void AddObsChoices(StackPanel panel, string kind, TextBox box)
        {
            var now = engine.Obs.Now;
            var names = kind == "obs.scene" ? now.Scenes : kind == "obs.sound" ? now.Muted.Keys.ToArray() : now.Sources.Keys.ToArray();
            var wrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var name in names)
            {
                wrap.Children.Add(MakeBoxButton(name, () =>
                {
                    box.Text = name;
                    engine.Save();
                }));
            }
            panel.Children.Add(wrap);
            if (kind == "obs.source")
            {
                panel.Children.Add(new TextBlock { Text = "from the scene that is showing now. in another scene the key looks for the same name", Foreground = DimmedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
        }

        // the start of the code, and a button to the window where it is written
        void AddCodeField(StackPanel panel, KeyDef key)
        {
            var lines = key["code"].Split('\n');
            panel.Children.Add(new Border
            {
                Background = ThemeBrush("Faint"),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock
                {
                    Text = key["code"].Trim() == "" ? "nothing yet" : string.Join("\n", lines.Take(8)) + (lines.Length > 8 ? "\n..." : ""),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    FontSize = 12
                }
            });
            var button = MakeBoxButton("write code", () =>
            {
                new CodeWindow(engine, key, KeyName) { Owner = this }.ShowDialog();
                formState = "";
                SelectKey(selected);
            });
            button.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(button);
            var problem = new MacroProgram(key["code"]).Error?.Text ?? engine.CodeOn(key)?.Problem;
            if (!engine.Config.Advanced)
            {
                problem = "\"advanced\" is off in settings, so this code does not run.";
            }
            if (problem != null)
            {
                panel.Children.Add(new TextBlock { Text = "! " + problem, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
        }

        void ClearKey() => SetActionInSlot(null);

        void OnKeyPressed(object sender, KeyEventArgs args)
        {
            if (Keyboard.FocusedElement is TextBox)
            {
                if (args.Key == Key.Escape)
                {
                    formState = "";
                    Focus();
                    Keyboard.ClearFocus();
                    SelectKey(selected);
                    args.Handled = true;
                }
                return;
            }
            bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
            engine.Page.Keys.TryGetValue(selected, out var main);
            var key = ActionInSlot(main);
            args.Handled = true;
            if (ctrl && args.Key == Key.C && main != null)
            {
                copiedKey = main;
            }
            else if (ctrl && args.Key == Key.V && copiedKey != null && (MustStay(selected) || selected < board.GridCount && Navigation.IsPageKey(copiedKey)))
            {
                status.Text = PageKeyHelp;
            }
            else if (ctrl && args.Key == Key.V && copiedKey != null)
            {
                RememberKey();
                engine.Page.Keys[selected] = JsonSerializer.Deserialize<KeyDef>(JsonSerializer.Serialize(copiedKey));
                engine.Save();
                SelectKey(selected);
            }
            else if (ctrl && args.Key == Key.Z)
            {
                Undo();
            }
            else if (args.Key == Key.Delete && key != null)
            {
                ClearKey();
            }
            else if (args.Key == Key.Enter && key != null && Keyboard.FocusedElement is not Button)
            {
                engine.RunAction(key);
            }
            else if (args.Key == Key.Left)
            {
                SelectKey((selected + keyCount - 1) % keyCount);
            }
            else if (args.Key == Key.Right)
            {
                SelectKey((selected + 1) % keyCount);
            }
            else if (args.Key == Key.Up)
            {
                SelectKey(selected >= board.Cols ? selected - board.Cols : selected);
            }
            else if (args.Key == Key.Down)
            {
                SelectKey(selected + board.Cols < keyCount ? selected + board.Cols : selected);
            }
            else
            {
                args.Handled = false;
            }
        }
    }
}
