// For developers only: "MacroKit.exe --shot <folder>" saves pictures of every page and of the window, without using a deck.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MacroKit
{
    static partial class Program
    {
        static void SaveTestPictures(Engine engine, string dir, Application app)
        {
            Directory.CreateDirectory(dir);
            Config.ReadOnly = true;   // test pictures never touch the user's settings
            int kind = Array.IndexOf(Environment.GetCommandLineArgs(), "--board");   // --board 0fd9:006c: as if that deck was there
            if (kind >= 0)
            {
                engine.SetBoard(Boards.All[Environment.GetCommandLineArgs()[kind + 1]]);
            }
            var board = engine.Board;
            int sheetWidth = board.Cols * 244 + 20, sheetHeight = board.Rows * 244 + 28, panelWidth = board.Cols * 154 - 10, panelHeight = board.Rows * 154 - 10;
            engine.StartNoDeck();
            var editor = new Editor(engine)
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -6000,
                Top = 0
            };
            editor.Show();
            var steps = new System.Collections.Generic.Queue<Action>();
            void Sheet(string name)
            {
                var visual = new DrawingVisual();
                using (var drawing = visual.RenderOpen())
                {
                    drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2C)), null, new Rect(0, 0, sheetWidth, sheetHeight));
                    for (int i = 0; i < board.GridCount; i++)
                    {
                        drawing.DrawImage(Draw.RenderKey(engine.Faces[i], 224, false, false), new Rect(20 + i % board.Cols * 244, 20 + i / board.Cols * 244, 224, 224));
                    }
                }
                var rendered = new RenderTargetBitmap(sheetWidth, sheetHeight, 96, 96, PixelFormats.Pbgra32);
                rendered.Render(visual);
                Draw.SavePng(rendered, Path.Combine(dir, name + ".png"));
            }
            void Win(string name)
            {
                var rendered = new RenderTargetBitmap((int)editor.ActualWidth, (int)editor.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                rendered.Render((Visual)editor.Content);
                Draw.SavePng(rendered, Path.Combine(dir, name + ".png"));
            }
            Draw.SavePng(Draw.RenderKey(new Face { BigText = "no\nsong", PixelStyle = true }, 336, false, false), Path.Combine(dir, "nosong-blocky.png"));
            Draw.SavePng(Draw.RenderKey(new Face { BigText = "no\nsong" }, 336, false, false), Path.Combine(dir, "nosong-smooth.png"));
            Draw.SavePng(Draw.RenderKey(new Face
            {
                Glyph = "px:microphone",
                Accent = Draw.Accent,
                PixelStyle = true
            }, 336, false, true), Path.Combine(dir, "press-glyph.png"));
            Draw.SavePng(Draw.RenderKey(new Face
            {
                Icon = Apps.Icon("com.squirrel.Discord.Discord"),
                PixelStyle = true,
                RunningMark = "on"
            }, 336, false, true), Path.Combine(dir, "press-app.png"));
            {   // every blocky icon on one sheet
                var visual = new DrawingVisual();
                using (var drawing = visual.RenderOpen())
                {
                    drawing.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 1120, 784));
                    int i = 0;
                    foreach (var name in Draw.PixelIconNames)
                    {
                        Draw.DrawIcon(drawing, name, Draw.Accent, 56 + i % 10 * 112, 56 + i / 10 * 112, 80, false, "blocky");
                        i++;
                    }
                }
                var rendered = new RenderTargetBitmap(1120, 784, 96, 96, PixelFormats.Pbgra32);
                rendered.Render(visual);
                Draw.SavePng(rendered, Path.Combine(dir, "blocks.png"));
            }
            if (dir.EndsWith("fx"))
            {   // only the effects: the whole panel, gaps included
                steps.Clear();
                foreach (var themeName in new[] { "ice", "cherry" })
                {
                    foreach (var name in Effects.Names.Skip(1).Take(themeName == "ice" ? 6 : 3))
                    {
                        steps.Enqueue(() =>
                        {
                            MacroKit.Theme.Get(themeName).Apply(app.Resources);
                            engine.ClearTonedIcons();
                            engine.Config.Effect = name;
                            Editor.Tab = name == "rain" ? "look" : name == "fire" ? "settings" : "key";
                            engine.GoToPage(name == "stars" ? 3 : 0);
                        });
                        steps.Enqueue(() =>
                        {
                            if (name == "rain")
                            {
                                engine.Effects.Press(7);
                            }
                        });
                        steps.Enqueue(() =>
                        {
                            var visual = new DrawingVisual();
                            using (var drawing = visual.RenderOpen())
                            {
                                drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1A)), null, new Rect(0, 0, panelWidth, panelHeight));
                                for (int i = 0; i < board.GridCount; i++)
                                {
                                    if (engine.Effects.LastFrame[i] is { } pixels)
                                    {
                                        drawing.DrawImage(BitmapSource.Create(112, 112, 96, 96, PixelFormats.Bgr32, null, pixels, 448), new Rect(16 + i % board.Cols * 154, 16 + i / board.Cols * 154, 112, 112));
                                    }
                                }
                            }
                            var rendered = new RenderTargetBitmap(panelWidth, panelHeight, 96, 96, PixelFormats.Pbgra32);
                            rendered.Render(visual);
                            Draw.SavePng(rendered, Path.Combine(dir, themeName + "-" + name + ".png"));
                            if (name is "flow" or "rain" or "fire" or "stars")
                            {
                                Win("editor-" + themeName + "-" + name);
                            }
                        });
                    }
                }
            }
            else
            {
                foreach (bool muted in new[] { true, false })
                {
                    for (int pageNumber = 0; pageNumber < engine.Config.Pages.Count; pageNumber++)
                    {
                        int thisPage = pageNumber;
                        steps.Enqueue(() =>
                        {
                            engine.Config.Mono = muted;
                            engine.GoToPage(thisPage);
                        });
                        steps.Enqueue(() => Sheet("page" + (thisPage + 1) + (muted ? "-mono" : "-color")));
                    }
                }
            }
            if (!dir.EndsWith("fx"))
            {
                steps.Enqueue(() =>
                {
                    engine.Config.Mono = true;
                    engine.GoToPage(0);
                });
                steps.Enqueue(() => Win("editor"));
                foreach (var view in new[] { "look", "presets", "settings" })
                {
                    steps.Enqueue(() =>
                    {
                        Editor.Tab = view;
                        engine.GoToPage(0);
                    });
                    steps.Enqueue(() => Win("editor-" + view));
                }
                steps.Enqueue(() =>
                {   // a page without keys, for the form of an empty key
                    Editor.Tab = "key";
                    engine.Config.Pages.Add(new Page { Name = "empty" });
                    engine.GoToPage(engine.Config.Pages.Count - 1);
                });
                steps.Enqueue(() => Win("editor-empty"));
                foreach (var theme in Theme.All.Skip(1))
                {
                    steps.Enqueue(() =>
                    {
                        engine.Config.Theme = theme.Name;
                        theme.Apply(app.Resources);
                        engine.ClearTonedIcons();
                        editor.ReallyClose = true;
                        editor.Close();
                        editor = new Editor(engine)
                        {
                            ShowActivated = false,
                            ShowInTaskbar = false,
                            WindowStartupLocation = WindowStartupLocation.Manual,
                            Left = -6000,
                            Top = 0
                        };
                        editor.Show();
                        engine.GoToPage(0);
                    });
                    steps.Enqueue(() =>
                    {
                        Sheet("theme-" + theme.Name);
                        Win("editor-" + theme.Name);
                    });
                }
            }
            steps.Enqueue(() =>
            {
                File.WriteAllText(Path.Combine(dir, "info.txt"), "spotify err: " + engine.Spotify.LastError + "\r\napps: " + Apps.All.Count + "\r\n");
                app.Shutdown();
            });
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(dir.EndsWith("fx") ? 420 : 900) };
            timer.Tick += (_, _) =>
            {
                if (steps.Count > 0)
                {
                    steps.Dequeue()();
                }
            };
            timer.Start();
        }
    }
}
