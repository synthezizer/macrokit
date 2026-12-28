// Volume and mute, for the speakers, the microphone or one app.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace MacroKit
{
    /// <summary>Volume and mute.</summary>
    public static partial class Audio
    {
        // data flow: 0 speakers, 1 microphone
        static IAudioEndpointVolume Endpoint(int flow)
        {
            var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDevice device;
            devices.GetDefaultAudioEndpoint(flow, flow == 1 ? 2 : 1, out device);
            var id = typeof(IAudioEndpointVolume).GUID;
            object result;
            device.Activate(ref id, 23, IntPtr.Zero, out result);
            return (IAudioEndpointVolume)result;
        }

        public static int GetVolume(int flow)
        {
            float volume;
            Endpoint(flow).GetMasterVolumeLevelScalar(out volume);
            return (int)Math.Round(volume * 100);
        }

        public static bool GetMute(int flow)
        {
            bool muted;
            Endpoint(flow).GetMute(out muted);
            return muted;
        }

        public static void StepVolume(int flow, int delta)
        {
            var endpoint = Endpoint(flow);
            float volume;
            endpoint.GetMasterVolumeLevelScalar(out volume);
            var guid = Guid.Empty;
            endpoint.SetMasterVolumeLevelScalar(Math.Max(0, Math.Min(1, volume + delta / 100f)), ref guid);
            if (delta > 0)
            {
                endpoint.SetMute(false, ref guid);
            }
        }

        public static void ToggleMute(int flow)
        {
            var endpoint = Endpoint(flow);
            bool muted;
            endpoint.GetMute(out muted);
            var guid = Guid.Empty;
            endpoint.SetMute(!muted, ref guid);
        }

        // how loud the speakers are right now, 0..1. Only a level: no sound is recorded.
        static IAudioMeterInformation meter;
        static long meterAt;

        public static double Peak()
        {
            if (meter == null || Environment.TickCount64 - meterAt > 5000)
            {
                meterAt = Environment.TickCount64;
                meter = null;
                var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                IMMDevice device;
                devices.GetDefaultAudioEndpoint(0, 1, out device);
                var id = typeof(IAudioMeterInformation).GUID;
                object result;
                device.Activate(ref id, 23, IntPtr.Zero, out result);
                meter = (IAudioMeterInformation)result;
            }
            float peak;
            if (meter.GetPeakValue(out peak) != 0)
            {
                meter = null;
                return 0;
            }
            return peak;
        }

        static List<ISimpleAudioVolume> AppSessions(string process)
        {
            var res = new List<ISimpleAudioVolume>();
            var pids = new HashSet<uint>(Process.GetProcessesByName(process).Select(match => (uint)match.Id));
            if (pids.Count == 0)
            {
                return res;
            }
            var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            IMMDeviceCollection col;
            devices.EnumAudioEndpoints(0, 1, out col);
            uint deviceCount;
            col.GetCount(out deviceCount);
            for (uint i = 0; i < deviceCount; i++)
            {
                IMMDevice device;
                col.Item(i, out device);
                var id = typeof(IAudioSessionManager2).GUID;
                object result;
                if (device.Activate(ref id, 23, IntPtr.Zero, out result) != 0)
                {
                    continue;
                }
                IAudioSessionEnumerator sessions;
                ((IAudioSessionManager2)result).GetSessionEnumerator(out sessions);
                int sessionCount;
                sessions.GetCount(out sessionCount);
                for (int sessionIndex = 0; sessionIndex < sessionCount; sessionIndex++)
                {
                    IAudioSessionControl2 session;
                    sessions.GetSession(sessionIndex, out session);
                    uint pid;
                    session.GetProcessId(out pid);
                    if (pids.Contains(pid))
                    {
                        res.Add((ISimpleAudioVolume)session);
                    }
                }
            }
            return res;
        }

        // -1 = the app has no audio session yet
        public static int GetAppVolume(string process, out bool muted)
        {
            muted = false;
            var sessions = AppSessions(process);
            if (sessions.Count == 0)
            {
                return -1;
            }
            float volume;
            sessions[0].GetMasterVolume(out volume);
            sessions[0].GetMute(out muted);
            return (int)Math.Round(volume * 100);
        }

        public static void StepAppVolume(string process, int delta)
        {
            var guid = Guid.Empty;
            foreach (var session in AppSessions(process))
            {
                float volume;
                session.GetMasterVolume(out volume);
                session.SetMasterVolume(Math.Max(0, Math.Min(1, volume + delta / 100f)), ref guid);
                if (delta > 0)
                {
                    session.SetMute(false, ref guid);
                }
            }
        }

        public static void ToggleAppMute(string process)
        {
            var guid = Guid.Empty;
            var sessions = AppSessions(process);
            if (sessions.Count == 0)
            {
                return;
            }
            bool muted;
            sessions[0].GetMute(out muted);
            foreach (var session in sessions)
            {
                session.SetMute(!muted, ref guid);
            }
        }
    }
}
