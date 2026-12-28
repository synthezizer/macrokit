// The top of the window: the name of the page that is open, and what you can do with it.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MacroKit
{
    public partial class Editor
    {
        string UniquePageName(string text)
        {
            string name = text;
            for (int i = 2; engine.Config.Pages.Any(page => page.Name == name); i++)
            {
                name = text + " " + i;
            }
            return name;
        }

        void RefreshHeading()
        {
            if (Tab != "key")
            {
                heading.Content = new TextBlock { Text = Tab, FontSize = 18, FontWeight = FontWeights.SemiBold };
                return;
            }
            var pageBar = new StackPanel { Orientation = Orientation.Horizontal };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(pageBar, true);
            heading.Content = pageBar;
            var config = engine.Config;
            var name = new TextBox { Text = engine.Page.Name, Width = 150, Margin = new Thickness(0, 0, 8, 0) };
            name.LostKeyboardFocus += (_, _) => RenamePage(name.Text);
            name.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    RenamePage(name.Text);
                }
            };
            name.ToolTip = "the name of this page, type to change it";
            pageBar.Children.Add(name);
            var app = MakeBoxButton(engine.Page.AppId == null ? "show when an app is open" : "shows with " + engine.Page.AppName + "  x", () =>
            {
                if (engine.Page.AppId != null)
                {
                    engine.Page.AppId = engine.Page.AppTarget = engine.Page.AppName = null;
                    engine.Save();
                    Refresh();
                }
                else
                {
                    ShowPicker("pick an app", "opens this page when it's in front", AppPicker(entry =>
                    {
                        engine.Page.AppId = entry.Id;
                        engine.Page.AppTarget = entry.Target;
                        engine.Page.AppName = entry.Name;
                        engine.Save();
                        picker = null;
                        Refresh();
                    }));
                }
            });
            app.Margin = new Thickness(0, 0, 8, 0);
            pageBar.Children.Add(app);
            var skip = MakeChoice("mode", engine.Page.Skip, () =>
            {
                engine.Page.Skip = !engine.Page.Skip;
                engine.Save();
                RefreshRail();
                RefreshHeading();
            });
            skip.ToolTip = "next and previous page skip this page, only a go to page key opens it";
            skip.Padding = new Thickness(11, 5, 11, 5);
            skip.Margin = new Thickness(0, 0, 8, 0);
            pageBar.Children.Add(skip);
            if (config.Pages.Count > 1)
            {
                var del = MakeBoxButton("delete page", () =>
                {
                    if (engine.Page.Keys.Count > 0 && MessageBox.Show(this, "Delete page \"" + engine.Page.Name + "\" and its " + engine.Page.Keys.Count + " keys?", "macrokit", MessageBoxButton.OKCancel) != MessageBoxResult.OK)
                    {
                        return;
                    }
                    config.Pages.RemoveAt(engine.PageIndex);
                    config.Save();
                    engine.GoToPage(Math.Max(0, engine.PageIndex - 1));
                });
                del.Margin = new Thickness(0);
                pageBar.Children.Add(del);
            }
        }

        void RenamePage(string name)
        {
            name = name.Trim();
            var old = engine.Page.Name;
            if (name == "" || name == old)
            {
                return;
            }
            name = UniquePageName(name);
            foreach (var key in engine.Config.Pages.SelectMany(page => page.Keys.Values).SelectMany(keyDef => keyDef.AllActions()))
            {
                if (key.Type is "page.go" or "macro" && key["page"] == old)
                {
                    key["page"] = name;
                }
            }
            engine.Page.Name = name;
            engine.Save();
            Refresh();
        }
    }
}
