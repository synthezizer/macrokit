// Looks through the USB devices for a deck and opens it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MacroKit
{
    public partial class DeckDevice
    {
        // what each HID path turned out to be, so other devices are looked at once and then left alone
        readonly Dictionary<string, bool> looksLikeDeck = new();
        static readonly Regex UsbIdPattern = new("vid_([0-9a-f]{4})&pid_([0-9a-f]{4})", RegexOptions.IgnoreCase);
        SafeFileHandle handle;

        static bool GetCaps(SafeFileHandle deviceHandle, out Caps caps)
        {
            caps = new Caps();
            if (!HidD_GetPreparsedData(deviceHandle, out var pre))
            {
                return false;
            }
            HidP_GetCaps(pre, ref caps);
            HidD_FreePreparsedData(pre);
            return true;
        }

        bool TryOpen()
        {
            string unknown = null;
            bool opened = FindAndOpen(ref unknown);
            if (opened)
            {
                unknown = null;
            }
            if (unknown != UnknownId)
            {
                UnknownId = unknown;
                UnknownChanged?.Invoke();
            }
            return opened;
        }

        bool FindAndOpen(ref string unknown)
        {
            Guid guid;
            HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, 0x12);
            try
            {
                var did = new IfData { cb = Marshal.SizeOf(typeof(IfData)) };
                for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref did); i++)
                {
                    uint need;
                    SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out need, IntPtr.Zero);
                    IntPtr windowHandle = Marshal.AllocHGlobal((int)need);
                    string path;
                    try
                    {
                        Marshal.WriteInt32(windowHandle, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref did, windowHandle, need, out need, IntPtr.Zero))
                        {
                            continue;
                        }
                        path = Marshal.PtrToStringUni(windowHandle + 4);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(windowHandle);
                    }
                    var match = UsbIdPattern.Match(path);
                    if (!match.Success)
                    {
                        continue;
                    }
                    string id = (match.Groups[1].Value + ":" + match.Groups[2].Value).ToLowerInvariant();
                    var board = Boards.Find(id, PickedKinds);
                    if (board == null)
                    {   // opened without read or write access, only to ask what it is
                        if (!looksLikeDeck.TryGetValue(path, out bool deck))
                        {
                            using var deviceHandle = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                            looksLikeDeck[path] = deck = !deviceHandle.IsInvalid && GetCaps(deviceHandle, out var queryCaps) && queryCaps.UsagePage == CrtUsagePage && queryCaps.OutLen >= 513;
                        }
                        if (deck)
                        {
                            unknown = id;
                        }
                        continue;
                    }

                    var openedHandle = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                    if (openedHandle.IsInvalid)
                    {
                        LastError = "open failed, error " + Marshal.GetLastWin32Error();
                        openedHandle.Dispose();
                        continue;
                    }
                    if (!GetCaps(openedHandle, out var caps) || caps.InLen == 0 || (board.Protocol == Protocol.Mirabox ? caps.UsagePage != CrtUsagePage || caps.OutLen == 0 : caps.FeatLen == 0))
                    {
                        openedHandle.Dispose();
                        continue;
                    }
                    OutputLength = caps.OutLen;
                    InputLength = caps.InLen;
                    FeatureLength = caps.FeatLen;
                    lock (pendingLock)
                    {
                        Board = board;
                        pending.Clear();
                    }
                    UsbId = id;
                    handle = openedHandle;
                    var openStream = new FileStream(openedHandle, FileAccess.ReadWrite, 1, true);
                    stream = openStream;
                    LastError = "";
                    new Thread(() => ReadLoop(openStream, board)) { IsBackground = true, Name = "deck-reader" }.Start();
                    return true;
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct IfData
        {
            public int cb;
            public Guid g;
            public int flags;
            public IntPtr r;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Caps
        {
            public ushort Usage, UsagePage, InLen, OutLen, FeatLen;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 27)] public ushort[] rest;
        }
    }
}
