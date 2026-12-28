// The box on the right: the list of actions, always there. Choosing an app or an icon takes its place for a moment.
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MacroKit
{
    public partial class Editor
    {
        const string DraggedAction = "macrokit.action";   // marks an action that is dragged from the list to a key
        UIElement picker, actionList;   // picker: what stands in the list's place now, or null
        int pickerPage;
        string actionListState = "";
        TextBlock actionHint;

        void ShowPicker(string title, string about, UIElement content)
        {
            picker = MakePanel(title, new TextBlock { Text = about }, () =>
            {
                picker = null;
                RefreshActions();
            }, content);
            pickerPage = engine.PageIndex;
            RefreshActions();
        }

        void RefreshActions()
        {
            if (picker != null)
            {
                side.Child = picker;
                return;
            }
            // next and previous page are on every page by themselves, so they are only offered where they are extra
            bool offerPageKeys = slot > 0 || selected >= board.GridCount;
            string state = engine.Config.Advanced + "/" + offerPageKeys + "/" + Draw.Pack + "/" + OwnIcons.Current;
            if (state != actionListState)
            {   // only when it has to, so it stays scrolled where it was
                actionListState = state;
                actionHint = new TextBlock();
                actionList = MakePanel("actions", actionHint, null, MakeSearchList(
                    ActionCatalog.All.Where(action => (action.Category != "advanced" || engine.Config.Advanced) && (offerPageKeys || action.Id is not ("page.next" or "page.prev"))),
                    action => action.Category + " " + action.Name,
                    action => MakeIconRow(Draw.RenderIcon(action.Glyph, Draw.Accent, 64), action.Name),
                    action => UseAction(action.Id),
                    action => action.Category,
                    action => new DataObject(DraggedAction, action.Id),
                    false));
            }
            engine.Page.Keys.TryGetValue(selected, out var main);
            string key = (selected < board.GridCount ? "key " + (selected + 1) : KeyName) + (slot == 0 ? "" : ", " + SlotNames[slot]);
            actionHint.Text = slot == 0 && MustStay(selected) ? "drag one onto another key" : (ActionInSlot(main) == null ? "click one for " : "click to replace ") + key;
            side.Child = actionList;
        }

        /// <summary>Gives the selected key an action from the list.</summary>
        void UseAction(string id)
        {
            if (id is "page.next" or "page.prev" && slot == 0 && selected < board.GridCount)
            {
                status.Text = PageKeyHelp;
                return;
            }
            var key = ActionCatalog.New(id);
            if (SetActionInSlot(key) && id == "app")
            {
                ShowAppPicker(key);
            }
        }

        UIElement AppPicker(Action<AppEntry> pick) => MakeSearchList(Apps.All, app => app.Name, app =>
        {
            var image = new Image { Width = 20, Height = 20, Margin = new Thickness(0, 0, 10, 0) };
            image.Loaded += (_, _) =>
            {
                if (image.Source == null)
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, () => image.Source = Apps.Icon(app.Id));
                }
            };
            var dock = new DockPanel();
            dock.Children.Add(image);
            dock.Children.Add(new TextBlock { Text = app.Name, TextTrimming = TextTrimming.CharacterEllipsis });
            return dock;
        }, pick);

        void ShowAppPicker(KeyDef key)
        {
            ShowPicker("pick an app", "for " + KeyName, AppPicker(app =>
            {
                key["id"] = app.Id;
                key["target"] = app.Target ?? "";
                key["name"] = app.Name;
                engine.Save();
                formState = "";
                SelectKey(selected);
            }));
        }

        void ShowIconPicker(KeyDef key)
        {
            var wrap = new WrapPanel();
            foreach (var name in Draw.Names.Concat(OwnIcons.Extras))
            {
                var button = MakeButton(new Image { Source = Draw.RenderIcon(name, Draw.Accent, 64), Width = 32, Height = 32 }, () =>
                {
                    key.Glyph = name;
                    key.Image = null;
                    engine.Save();
                    formState = "";
                    SelectKey(selected);
                });
                button.ToolTip = name.Replace("own:", "");
                button.Padding = new Thickness(8);
                wrap.Children.Add(button);
            }
            ShowPicker("pick an icon", "for " + KeyName, MakeScroller(wrap));
        }
    }
}
