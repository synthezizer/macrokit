// MacroKit's own logo, for the window, the taskbar and the tray. The pictures are in Assets/app.ico, one for each size.
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace MacroKit
{
    /// <summary>The MacroKit logo.</summary>
    static class Logo
    {
        static Stream OpenFile() => typeof(Logo).Assembly.GetManifestResourceStream("app.ico");

        /// <summary>For a window. Windows picks the size it needs from it.</summary>
        public static BitmapFrame ForWindow()
        {
            using var file = OpenFile();
            return BitmapFrame.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }

        /// <summary>One size, which has to be in the file: 16, 20, 24, 32, 40, 48, 64, 128 or 256.</summary>
        public static BitmapSource Picture(int size)
        {
            using var file = OpenFile();
            return BitmapDecoder.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.First(frame => frame.PixelWidth == size);
        }

        /// <summary>For the tray, in the size this screen uses.</summary>
        public static System.Drawing.Icon ForTray()
        {
            using var file = OpenFile();
            return new System.Drawing.Icon(file, System.Windows.Forms.SystemInformation.SmallIconSize);
        }
    }
}
