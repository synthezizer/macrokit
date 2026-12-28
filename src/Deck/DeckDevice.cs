// Talks to the deck over USB. No drivers, no vendor software. What differs between decks is in Board.cs and Boards.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MacroKit
{
    /// <summary>The connection to the deck that is plugged in.</summary>
    public partial class DeckDevice : IDisposable
    {
        const int CrtUsagePage = 0xFFA0;
        // the deck that is connected, or was last
        public volatile Board Board = Boards.Default;
        public volatile string UsbId = "";   // its USB id, "3142:0060"
        public volatile string UnknownId;   // one that looks like a deck but is not in the list
        public event Action UnknownChanged;
        public volatile IReadOnlyDictionary<string, string> PickedKinds;   // USB id -> the user's own choice, see Boards.Kinds

        public event Action<int, bool> KeyChanged;   // reading order, extras after the grid; true = down
        public event Action<bool> ConnectionChanged;

        public bool Connected
        {
            get
            {
                return stream != null;
            }
        }
        public string LastError = "";
        public int OutputLength, InputLength, FeatureLength;

        FileStream stream;
        readonly object pendingLock = new object();
        readonly Dictionary<int, byte[]> pending = new Dictionary<int, byte[]>();
        readonly AutoResetEvent wakeWriter = new AutoResetEvent(false);
        int brightness = 80, wantBrightness = -1;
        volatile bool stop, wantReset;

        public void Start()
        {
            writer = new Thread(WriteLoop) { IsBackground = true, Name = "deck-writer" };
            writer.Start();
        }

        Thread writer;
        volatile bool sending;

        public bool Idle
        {
            get
            {
                lock (pendingLock)
                {
                    return pending.Count == 0 && !sending;
                }
            }
        }

        // px: 112 x 112 upright BGRx. made = the deck it was drawn for; a leftover for the deck before this one is dropped
        public void DrawKey(Board made, int key, byte[] pixels, int quality = 93)
        {
            if (isDark || made != Board || !made.HasScreen(key))
            {
                return;
            }
            var img = made.Encode(pixels, key, quality);
            lock (pendingLock)
            {
                if (made != Board)
                {
                    return;
                }
                pending[key] = img;
            }
            wakeWriter.Set();
        }

        public void SetBrightness(int pct)
        {
            wantBrightness = Math.Max(0, Math.Min(100, pct));
            wakeWriter.Set();
        }

        // The LED ring: 23 lights. The deck only listens while in PC mode (double click its LED button),
        // otherwise it plays its built-in effects. Format: 00 'C' 'R' 'T' 41 64 12, then R G B for each light.
        byte[] ringColor = { 0, 0, 0 };
        volatile bool ringChanged = true;
        DateTime ringSentAt;

        public void SetLightRing(bool on, byte red, byte green, byte blue)
        {
            ringColor = on ? new byte[] { red, green, blue } : new byte[3];
            ringChanged = true;
            wakeWriter.Set();
        }

        void SendLightRing()
        {
            ringChanged = false;
            if (!Board.HasLightRing)
            {
                return;
            }
            ringSentAt = DateTime.UtcNow;
            var color = isDark ? new byte[3] : ringColor;
            var buf = new byte[OutputLength];
            new byte[] { 0, 0x43, 0x52, 0x54, 0x41, 100, 18 }.CopyTo(buf, 0);
            for (int i = 0; i < 69; i++)
            {
                buf[7 + i] = color[i % 3];
            }
            stream.Write(buf, 0, buf.Length);
        }

        // Standby: LCD powered down, LED ring black, nothing drawn. The deck still reports key presses.
        volatile bool isDark, darkChanged;

        public void SetDark(bool on)
        {
            if (isDark == on)
            {
                return;
            }
            isDark = on;
            if (on)
            {
                lock (pendingLock)
                {
                    pending.Clear();
                }
            }
            darkChanged = true;
            wakeWriter.Set();
        }

        public bool Settled
        {
            get
            {
                return !darkChanged || stream == null;
            }
        }

        void Standby()
        {
            if (Board.Protocol != Protocol.Mirabox)
            {
                SendFeature(Board.BrightnessReport(FeatureLength, 0));
                return;
            }
            SendLightRing();
            SendCommand("LIG", 0, 0, 0);
            SendCommand("CLE", 0, 0, 0, 0xFF);
            SendCommand("STP");
            SendCommand("HAN");
        }

        void WakeUp()
        {
            if (Board.Protocol != Protocol.Mirabox)
            {
                SendBrightness();
                return;
            }
            if (Board.HasLightRing)
            {
                SendCommand("DIS", 0, 0, 1);
            }
            else
            {
                SendCommand("DIS");   // on the D6 the 1 is what powers the LCD back up
            }
            SendBrightness();
            SendCommand("CLE", 0, 0, 0, 0xFF);
            SendCommand("STP");
            SendLightRing();
        }

        void SendBrightness()
        {
            if (Board.Protocol == Protocol.Mirabox)
            {
                SendCommand("LIG", 0, 0, (byte)brightness);
            }
            else
            {
                SendFeature(Board.BrightnessReport(FeatureLength, brightness));
            }
        }

        void SendFeature(byte[] report)
        {
            if (!HidD_SetFeature(handle, report, report.Length))
            {
                throw new IOException("feature report failed, error " + Marshal.GetLastWin32Error());
            }
        }

        public void Reconnect()
        {
            wantReset = true;
            wakeWriter.Set();
        }

        /// <summary>Runs all the time in the background: connects, sends pictures and settings, and connects again after a problem.</summary>
        void WriteLoop()
        {
            var lastBeat = DateTime.UtcNow;
            while (!stop)
            {
                try
                {
                    if (wantReset)
                    {
                        wantReset = false;
                        CloseDevice();
                    }
                    if (stream == null)
                    {
                        if (!TryOpen())
                        {
                            wakeWriter.WaitOne(1500);
                            continue;
                        }
                        if (wantBrightness >= 0)
                        {
                            brightness = wantBrightness;
                        }
                        wantBrightness = -1;
                        darkChanged = false;
                        if (isDark)
                        {
                            Standby();
                        }
                        else
                        {
                            WakeUp();
                        }
                        lastBeat = DateTime.UtcNow;
                        lock (pendingLock)
                        {
                            pending.Clear();
                        }
                        var onChange = ConnectionChanged;
                        if (onChange != null)
                        {
                            onChange(true);
                        }
                    }
                    wakeWriter.WaitOne(250);
                    if (wantBrightness >= 0)
                    {
                        brightness = wantBrightness;
                        wantBrightness = -1;
                        if (!isDark)
                        {
                            SendBrightness();
                        }
                    }
                    if (darkChanged)
                    {
                        if (isDark)
                        {
                            Standby();
                        }
                        else
                        {
                            WakeUp();
                        }
                        darkChanged = false;
                    }
                    if (Board.HasLightRing && !isDark && (ringChanged || (DateTime.UtcNow - ringSentAt).TotalSeconds > 2))
                    {
                        SendLightRing();
                    }
                    KeyValuePair<int, byte[]>[] batch;
                    lock (pendingLock)
                    {
                        batch = new List<KeyValuePair<int, byte[]>>(pending).ToArray();
                        pending.Clear();
                        sending = batch.Length > 0;
                    }
                    if (batch.Length > 0)
                    {
                        var board = Board;
                        Array.Sort(batch, (x, y) => board.PictureNumbers[x.Key].CompareTo(board.PictureNumbers[y.Key]));
                        foreach (var picture in batch)
                        {
                            if (stop || isDark)
                            {
                                break;
                            }
                            foreach (var report in board.PictureReports(picture.Key, picture.Value, OutputLength))
                            {
                                stream.Write(report, 0, report.Length);
                            }
                        }
                        if (board.Protocol == Protocol.Mirabox)
                        {
                            SendCommand("STP");
                        }
                        sending = false;
                    }
                    if (Board.Protocol == Protocol.Mirabox && (DateTime.UtcNow - lastBeat).TotalSeconds > 10)
                    {
                        lastBeat = DateTime.UtcNow;
                        SendCommand("CONNECT");
                    }
                }
                catch (Exception error)
                {
                    sending = false;
                    LastError = error.Message;
                    CloseDevice();
                    Thread.Sleep(400);
                }
            }
        }

        void SendCommand(string name, params byte[] args)
        {
            var report = Board.Command(OutputLength, name, args);
            stream.Write(report, 0, report.Length);
        }

        /// <summary>Waits for key presses for as long as the deck is connected.</summary>
        void ReadLoop(FileStream openStream, Board board)
        {
            var buf = new byte[InputLength];
            var reader = new Board.Reader(board);
            try
            {
                while (!stop && openStream == stream)
                {
                    int length = openStream.Read(buf, 0, buf.Length);
                    var listeners = KeyChanged;
                    if (listeners == null)
                    {
                        continue;
                    }
                    foreach (var (keyIndex, down) in reader.Read(buf, length))
                    {
                        listeners(keyIndex, down);
                    }
                }
            }
            catch (Exception error)
            {
                LastError = error.Message;
                if (openStream == stream)
                {
                    wantReset = true;
                }
            }
        }

        /// <summary>Lets go of the deck after it was unplugged or something failed.</summary>
        void CloseDevice()
        {
            var openStream = stream;
            stream = null;
            if (openStream != null)
            {
                try
                {
                    openStream.Dispose();
                }
                catch { }
                var onChange = ConnectionChanged;
                if (onChange != null)
                {
                    onChange(false);
                }
            }
        }

        public void Dispose()
        {
            stop = true;
            wakeWriter.Set();
            if (writer != null)
            {
                writer.Join(600);
            }
            try
            {
                if (stream != null && Board.Protocol != Protocol.Mirabox)
                {
                    SendFeature(Board.ResetReport(FeatureLength));
                }
                else if (stream != null)
                {
                    SendCommand("CLE", 0, 0, 0x44, 0x43);
                    SendCommand("HAN");
                }
            }
            catch { }
            CloseDevice();
        }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr p);
        [DllImport("hid.dll", SetLastError = true)] static extern bool HidD_SetFeature(SafeFileHandle h, byte[] b, int n);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p, ref Caps c);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr w, uint f);
        [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, uint i, ref IfData o);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref IfData d, IntPtr o, uint n, out uint r, IntPtr x);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string p, uint a, uint s, IntPtr x, uint c, uint f, IntPtr t);
    }
}
