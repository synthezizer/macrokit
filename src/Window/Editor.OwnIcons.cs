// The user's own icons in the "look" view: one picture at a time, or a whole sprite sheet at once.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    public partial class Editor
    {
        const string PictureFiles = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico";
        const string FirstSet = "my-icons";   // where single pictures go if there is no set yet
        bool showOwnIcons;

        void AddOwnIconsChoice(StackPanel panel)
        {
            panel.Children.Add(MakeLabel("own icons  (drawn over the pack)", 8));
            var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            void Add(string text, string set)
            {
                var choice = MakeChoice(text, OwnIcons.Current == set, () => engine.SetOwnIcons(set));
                choice.Padding = new Thickness(11, 6, 11, 6);
                row.Children.Add(choice);
            }
            Add("none", null);
            foreach (var set in OwnIcons.Sets)
            {
                Add(set, set);
            }
            var more = MakeBoxButton("import icons", () =>
            {
                showOwnIcons = true;
                scrolledTo.Remove("own icons");
                RefreshView();
            });
            row.Children.Add(more);
            panel.Children.Add(row);
        }

        UIElement OwnIconsPanel()
        {
            var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
            void Help(string text) => panel.Children.Add(new TextBlock { Text = text, Foreground = DimmedBrush, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });

            panel.Children.Add(MakeLabel("many at once: a sprite sheet", 0));
            Help("one picture with all icons on it. save the template, draw over it and import it again, or bring any sheet you have.");
            var sheetButtons = new WrapPanel();
            sheetButtons.Children.Add(MakeBoxButton("import sheet", ImportSheet));
            sheetButtons.Children.Add(MakeBoxButton("save template", SaveTemplate));
            panel.Children.Add(sheetButtons);

            panel.Children.Add(MakeLabel("one by one", 10));
            Help("click an icon to use your own picture for it, on every key that shows it. click it again to go back.");
            var icons = new WrapPanel();
            foreach (var name in Draw.Names)
            {
                bool replaced = OwnIcons.Replaces(name);
                var button = MakeButton(new Image { Source = Draw.RenderIcon(name, Draw.Accent, 64), Width = 32, Height = 32 }, () => ReplaceIcon(name, replaced));
                button.ToolTip = name + (replaced ? ", yours. click for the built-in one" : "");
                button.Padding = new Thickness(7);
                button.BorderThickness = new Thickness(1);
                button.BorderBrush = replaced ? ForegroundBrush : System.Windows.Media.Brushes.Transparent;
                icons.Children.Add(button);
            }
            panel.Children.Add(icons);

            var more = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            more.Children.Add(MakeBoxButton("add several pictures", ImportPictures));
            if (Directory.Exists(OwnIcons.Folder))
            {
                more.Children.Add(MakeBoxButton("open folder", () => SystemActions.OpenWithWindows(OwnIcons.Folder)));
            }
            panel.Children.Add(more);
            Help("a picture named like an icon, such as play.png, replaces it. the others show up under \"pick icon\" on a key.");
            return MakePanel("own icons", new TextBlock { Text = OwnIcons.Current == null ? "none in use yet" : "set: " + OwnIcons.Current }, () => OpenView("look"), MakeScroller(panel, "own icons"));
        }

        // ---- one by one ----
        void ReplaceIcon(string name, bool replaced)
        {
            if (replaced)
            {
                OwnIcons.Remove(OwnIcons.Current, name);
                engine.SetOwnIcons(OwnIcons.Current);
                return;
            }
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = PictureFiles, Title = "a picture for \"" + name + "\"" };
            if (dialog.ShowDialog(this) == true)
            {
                AddPictures(new[] { dialog.FileName }, name);
            }
        }

        void ImportPictures()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = PictureFiles, Multiselect = true };
            if (dialog.ShowDialog(this) == true)
            {
                AddPictures(dialog.FileNames, null);
            }
        }

        // name = the icon to replace. Without one, the name of the file counts
        void AddPictures(string[] files, string name)
        {
            var set = OwnIcons.Current ?? FirstSet;
            int added = 0;
            foreach (var file in files)
            {
                if (Pictures.FromFile(file) is { } picture)
                {
                    OwnIcons.Save(set, name ?? OwnIcons.CleanName(Path.GetFileNameWithoutExtension(file)), picture);
                    added++;
                }
            }
            if (added > 0)
            {
                engine.SetOwnIcons(set);
            }
            status.Text = added == files.Length ? added + (added == 1 ? " picture added" : " pictures added") : "! can't open " + (files.Length - added) + " of these pictures";
        }

        void UsePictureOnKey(int index, string file)
        {
            if (!engine.Page.Keys.TryGetValue(index, out var key))
            {
                status.Text = "give this key an action first, then drop the picture on it";
            }
            else if (Pictures.FromFile(file) == null)
            {
                status.Text = "! can't open this as a picture";
            }
            else
            {
                key.Image = file;
                key.Glyph = null;
                engine.Save();
                formState = "";
                SelectKey(index);
            }
        }

        // ---- sprite sheets ----
        void ImportSheet()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Sprite sheet or its spec|*.png;*.bmp;*.gif;*.jpg;*.jpeg;*.json" };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }
            try
            {
                var path = dialog.FileName;
                if (Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
                {   // the picture belongs next to its spec
                    path = new[] { ".png", ".bmp", ".gif", ".jpg", ".jpeg" }.Select(ending => Path.ChangeExtension(dialog.FileName, ending)).FirstOrDefault(File.Exists)
                        ?? throw new IconSheetError("there is no picture with the same name next to this spec");
                }
                var sheet = new IconSheet(path);
                if (sheet.HasSpec || new SheetWindow(sheet) { Owner = this }.ShowDialog() == true)
                {
                    UseSheet(sheet);
                }
            }
            catch (IconSheetError error)
            {
                status.Text = "! " + error.Message;
            }
        }

        void UseSheet(IconSheet sheet)
        {
            sheet.SaveTo(sheet.Name);
            engine.SetOwnIcons(sheet.Name);
            int replaced = sheet.Icons.Count(icon => Draw.Names.Contains(icon.Name));
            status.Text = sheet.Icons.Count + " icons imported: " + replaced + " replace built-in ones, " + (sheet.Icons.Count - replaced) + " are extra";
        }

        void SaveTemplate()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png", FileName = "macrokit-icons.png" };
            if (dialog.ShowDialog(this) == true)
            {
                IconSheet.SaveTemplate(dialog.FileName);
                status.Text = "saved, with its spec next to it. keep both together";
            }
        }
    }
}
