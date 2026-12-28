// The deck in the middle of the window: its keys, dragging them around, and the pictures on them.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    public partial class Editor
    {
        Border deckBox;

        void AddDeck()
        {
            var keys = new System.Windows.Controls.Primitives.UniformGrid { Rows = board.Rows, Columns = board.Cols };
            for (int i = 0; i < board.GridCount; i++)
            {
                keys.Children.Add(cells[i] = MakeCell(i));
            }
            if (board.ExtraNames.Length > 0)
            {   // buttons and knobs under the grid, with their names since they have no picture of their own
                bool three = board.ExtraNames.Length % 3 == 0;
                var extras = new System.Windows.Controls.Primitives.UniformGrid { Columns = three ? Math.Min(12, board.ExtraNames.Length) : board.ExtraNames.Length, Margin = new Thickness(0, 8, 0, 0) };
                for (int i = board.GridCount; i < keyCount; i++)
                {
                    var border = cells[i] = MakeCell(i);
                    images[i].Width = images[i].Height = 34;
                    border.Margin = new Thickness(0, 0, 4, 0);
                    border.HorizontalAlignment = HorizontalAlignment.Center;
                    var name = board.ExtraNames[i - board.GridCount];
                    bool knob = name.StartsWith("knob");
                    var column = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
                    column.Children.Add(border);
                    column.Children.Add(new TextBlock
                    {
                        Text = knob ? name.Substring(5).Replace(" left", " <").Replace(" press", " o").Replace(" right", " >") : name.Replace("button ", "btn ").Replace("touch ", ""),
                        Foreground = DimmedBrush,
                        FontSize = 11,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                    border.ToolTip = name;
                    extras.Children.Add(column);
                }
                DockPanel.SetDock(extras, Dock.Bottom);
                deckArea.Children.Add(extras);
            }
            deckArea.Children.Add(deckBox = new Border
            {
                Background = ThemeBrush("Faint"),
                Padding = new Thickness(12),
                Child = new Viewbox { Child = new Border { Width = 120 * board.Cols, Height = 120 * board.Rows, Child = keys }, Stretch = Stretch.Uniform }
            });
        }

        Border MakeCell(int i)
        {
            var image = images[i] = new Image { Width = 100, Height = 100 };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var border = new Border
            {
                Margin = new Thickness(4),
                BorderThickness = new Thickness(2),
                Background = Brushes.Black,
                Child = image,
                AllowDrop = true,
                Cursor = Cursors.Hand
            };
            border.MouseLeftButtonDown += (_, args) =>
            {
                dragFrom = args.GetPosition(this);
                SelectKey(i);
            };
            border.MouseEnter += (_, _) =>
            {
                if (i != selected)
                {
                    border.BorderBrush = DimmedBrush;
                }
            };
            border.MouseLeave += (_, _) =>
            {
                if (i != selected)
                {
                    border.BorderBrush = LineBrush;
                }
            };
            border.MouseMove += (_, args) =>
            {
                if (args.LeftButton != MouseButtonState.Pressed || !engine.Page.Keys.ContainsKey(i))
                {
                    return;
                }
                var moved = args.GetPosition(this) - dragFrom;
                if (Math.Abs(moved.X) + Math.Abs(moved.Y) < 10)
                {
                    return;
                }
                DragDrop.DoDragDrop(border, i, DragDropEffects.Move);
            };
            border.DragEnter += (_, _) => border.BorderBrush = ForegroundBrush;
            border.DragLeave += (_, _) => border.BorderBrush = i == selected ? ForegroundBrush : LineBrush;
            border.Drop += (_, args) =>
            {
                border.BorderBrush = i == selected ? ForegroundBrush : LineBrush;
                if (args.Data.GetData(DraggedAction) is string action)
                {   // dragged in from the list of actions
                    SelectKey(i);
                    slot = 0;
                    UseAction(action);
                    return;
                }
                if (args.Data.GetData(DataFormats.FileDrop) is string[] { Length: 1 } files)
                {
                    UsePictureOnKey(i, files[0]);   // a picture dragged in from a folder
                    return;
                }
                if (args.Data.GetData(typeof(int)) is not int from || from == i)
                {
                    return;
                }
                var keys = engine.Page.Keys;
                keys.TryGetValue(from, out var key);
                keys.TryGetValue(i, out var keyDef);
                if (MustStay(from) || MustStay(i))
                {   // the page keys move together, from corner to corner
                    if (MustStay(from) && !Navigation.MoveTo(engine.Config.Pages, engine.Page, i, board) || !MustStay(from))
                    {
                        status.Text = PageKeyHelp;
                        return;
                    }
                    engine.Save();
                    SelectKey(i);
                    return;
                }
                if (keyDef == null)
                {
                    keys.Remove(from);
                }
                else
                {
                    keys[from] = keyDef;
                }
                keys[i] = key;
                engine.Save();
                SelectKey(i);
            };
            return border;
        }

        readonly string[] shownSignatures = new string[Boards.MaxKeys];
        volatile bool frameWaiting;

        void ShowEffectFrame(byte[][] pictures)
        {
            if (!IsVisible || !engine.EffectIsOn || engine.Board != board || pictures.Length != board.GridCount)
            {
                return;
            }
            const int size = Board.SourcePixels;
            for (int i = 0; i < pictures.Length; i++)
            {
                images[i].Source = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgr32, null, pictures[i], size * 4);
                shownSignatures[i] = null;
            }
            preview.Source = images[selected].Source;
        }

        void ShowFaces()
        {
            if (engine.Board != board)
            {
                return;
            }
            for (int i = engine.EffectIsOn ? board.GridCount : 0; i < keyCount; i++)
            {
                if (shownSignatures[i] != (shownSignatures[i] = engine.Faces[i]?.Signature() ?? ""))
                {
                    images[i].Source = Draw.RenderKey(engine.Faces[i], 224, false, false);
                }
            }
            preview.Source = images[selected].Source;
        }
    }
}
