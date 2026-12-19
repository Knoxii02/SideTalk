using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideTalk
{
    // Windows Core Audio and the two ends of a virtual cable
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid Id; public int Pid; }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public short Type; public short R1, R2, R3; public IntPtr Pointer; public IntPtr Extra; }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out int frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out int frames);
        [PreserveSig] int IsFormatSupported(int mode, IntPtr format, IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long minimum);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out int frames, out uint flags, out ulong position, out ulong time);
        [PreserveSig] int ReleaseBuffer(int frames);
        [PreserveSig] int GetNextPacketSize(out int frames);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(int frames, out IntPtr data);
        [PreserveSig] int ReleaseBuffer(int frames, uint flags);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(); void UnregisterControlChangeNotify(); void GetChannelCount();
        [PreserveSig] int SetMasterVolumeLevel(float decibel, ref Guid context);
        void SetMasterVolumeLevelScalar(); void GetMasterVolumeLevel(); void GetMasterVolumeLevelScalar();
        void SetChannelVolumeLevel(); void SetChannelVolumeLevelScalar(); void GetChannelVolumeLevel(); void GetChannelVolumeLevelScalar();
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyConfig { }

    // Undocumented, but the same way the Windows sound settings use
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr format);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int original, out IntPtr format);
        void ResetDeviceFormat();
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr device, IntPtr mix);
        void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode();
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int effects, ref PropertyKey key, out PropVariant value);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int effects, ref PropertyKey key, ref PropVariant value);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
    }

    class Device
    {
        public const int Active = 1, Disabled = 2;
        public string Id, Name;
        public int State;
        public bool IsDefault;
        IMMDevice handle;

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant value);

        public static List<Device> List(bool microphones, int states = Active)
        {
            var result = new List<Device>();
            int flow = microphones ? 1 : 0;
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            string defaultId = null;
            IMMDevice device;
            if (enumerator.GetDefaultAudioEndpoint(flow, 0, out device) == 0) device.GetId(out defaultId);
            IMMDeviceCollection devices;
            uint count;
            if (enumerator.EnumAudioEndpoints(flow, states, out devices) != 0 || devices.GetCount(out count) != 0) return result;
            for (uint i = 0; i < count; i++)
            {
                if (devices.Item(i, out device) != 0) continue;
                var entry = new Device { handle = device, Name = NameOf(device) };
                device.GetId(out entry.Id);
                device.GetState(out entry.State);
                entry.IsDefault = entry.Id == defaultId;
                result.Add(entry);
            }
            return result;
        }

        public bool Is(string name) { return Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0; }

        // Searches for a part of the name
        public static Device Find(bool microphone, string name, int states = Active)
        {
            Device found = List(microphone, states).Find(d => d.Is(name));
            if (found == null) throw new InvalidOperationException("Device missing: " + name);
            return found;
        }

        public static IPolicyConfig Policy() { return (IPolicyConfig)new PolicyConfig(); }

        // Windows has three defaults: console, multimedia and communications
        public static string Default(bool microphone, int role)
        {
            IMMDevice device;
            string id;
            if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(microphone ? 1 : 0, role, out device) != 0) return null;
            device.GetId(out id);
            return id;
        }

        public static void SetDefaultMicrophone(string id)
        {
            IPolicyConfig policy = Policy();
            for (int role = 0; role < 3; role++) if (Default(true, role) != id) policy.SetDefaultEndpoint(id, role);
        }

        // Windows feature "Listen to this device": forwards a microphone without this app
        static PropertyKey ForwardKey(int pid) { return new PropertyKey { Id = new Guid("24dbb0fc-9311-4b3d-9cf0-18ff155639d4"), Pid = pid }; }

        public static string ForwardTarget(string microphoneId)
        {
            IPolicyConfig policy = Policy();
            PropertyKey target = ForwardKey(0), enabled = ForwardKey(1);
            PropVariant id, on;
            if (policy.GetPropertyValue(microphoneId, 0, ref target, out id) != 0 || policy.GetPropertyValue(microphoneId, 0, ref enabled, out on) != 0) return null;
            return id.Type == 31 && on.Type == 11 && (short)on.Pointer.ToInt64() != 0 ? Marshal.PtrToStringUni(id.Pointer) : null;
        }

        public static void SetForward(string microphoneId, string outputId, bool on)
        {
            IPolicyConfig policy = Policy();
            PropertyKey target = ForwardKey(0), enabled = ForwardKey(1);
            var id = new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(outputId) };
            var value = new PropVariant { Type = 11, Pointer = (IntPtr)(on ? 0xFFFF : 0) };
            policy.SetPropertyValue(microphoneId, 0, ref target, ref id);
            policy.SetPropertyValue(microphoneId, 0, ref enabled, ref value);
            Marshal.FreeCoTaskMem(id.Pointer);
        }

        public static void Rename(string id, string name)
        {
            var key = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 2 };
            var value = new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(name) };
            Policy().SetPropertyValue(id, 0, ref key, ref value);
            Marshal.FreeCoTaskMem(value.Pointer);
        }

        static string NameOf(IMMDevice device)
        {
            IPropertyStore store;
            if (device.OpenPropertyStore(0, out store) != 0) return "Unknown device";
            var key = new PropertyKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 };
            PropVariant value;
            if (store.GetValue(ref key, out value) != 0) return "Unknown device";
            string name = value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : "Unknown device";
            PropVariantClear(ref value);
            return name;
        }

        public IAudioEndpointVolume Volume()
        {
            var iid = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
            object volume;
            Stream.Check(handle.Activate(ref iid, 23, IntPtr.Zero, out volume));
            return (IAudioEndpointVolume)volume;
        }

        // A cable should not change the volume: 0 dB and not muted
        public static void Neutral(IAudioEndpointVolume volume)
        {
            var context = Guid.Empty;
            volume.SetMasterVolumeLevel(0, ref context);
            volume.SetMute(false, ref context);
        }

        public IAudioClient Open()
        {
            var iid = new Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
            object client;
            Stream.Check(handle.Activate(ref iid, 23, IntPtr.Zero, out client));
            return (IAudioClient)client;
        }
    }

    // Shared by recording and playback. Windows always uses 32-bit float here.
    abstract class Stream : IDisposable
    {
        protected readonly IAudioClient Client;
        public readonly int Channels, Rate;

        public static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }

        protected Stream(Device device, uint flags, long duration)
        {
            Client = device.Open();
            IntPtr format;
            Check(Client.GetMixFormat(out format));
            Channels = Marshal.ReadInt16(format, 2);
            Rate = Marshal.ReadInt32(format, 4);
            int result = Client.Initialize(0, flags, duration, 0, format, IntPtr.Zero);
            Marshal.FreeCoTaskMem(format);
            Check(result);
        }

        protected object Service(string iid)
        {
            var id = new Guid(iid);
            object service;
            Check(Client.GetService(ref id, out service));
            return service;
        }

        public void Start() { Check(Client.Start()); }

        public void Dispose()
        {
            Client.Stop();
            Marshal.FinalReleaseComObject(Client);
        }
    }

    class Recorder : Stream
    {
        const uint EventCallback = 0x40000, Silent = 2;
        readonly IAudioCaptureClient capture;
        readonly AutoResetEvent ready = new AutoResetEvent(false);
        float[] raw = new float[0];

        public Recorder(Device device) : base(device, EventCallback, 1000000)
        {
            Check(Client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle()));
            capture = (IAudioCaptureClient)Service("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
        }

        public bool Wait(int milliseconds) { return ready.WaitOne(milliseconds); }

        // Reads one packet as mono, 0 = nothing there right now
        public int Read(ref float[] mono)
        {
            int frames;
            Check(capture.GetNextPacketSize(out frames));
            if (frames == 0) return 0;
            IntPtr data;
            uint flags;
            ulong position, time;
            Check(capture.GetBuffer(out data, out frames, out flags, out position, out time));
            if (raw.Length < frames * Channels) raw = new float[frames * Channels];
            if (mono.Length < frames) mono = new float[frames];
            if ((flags & Silent) != 0) Array.Clear(raw, 0, raw.Length);
            else Marshal.Copy(data, raw, 0, frames * Channels);
            Check(capture.ReleaseBuffer(frames));
            for (int i = 0; i < frames; i++)
            {
                float sum = 0;
                for (int c = 0; c < Channels; c++) sum += raw[i * Channels + c];
                mono[i] = sum / Channels;
            }
            return frames;
        }
    }

    // One way from the microphone into a virtual cable
    class Route : Stream
    {
        const int RingSize = 1 << 16;
        readonly IAudioRenderClient render;
        readonly float[] ring = new float[RingSize];
        readonly float[] output;
        readonly int bufferFrames, reserve;
        long written;
        double read, averagePadding;
        float gain;
        public bool Open;
        public int Dropouts; // the cable ran dry, the first call counts as well

        public Route(Device device, bool open) : base(device, 0, 2000000)
        {
            Open = open;
            render = (IAudioRenderClient)Service("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");
            Check(Client.GetBufferSize(out bufferFrames));
            reserve = Rate * 40 / 1000; // bridges short hiccups of the PC
            output = new float[bufferFrames * Channels];
        }

        public void Push(float[] mono, int frames)
        {
            for (int i = 0; i < frames; i++) ring[written++ & (RingSize - 1)] = mono[i];
        }

        // Passes everything new on to the cable. Microphone and cable never run at exactly the same speed, so this
        // reads slightly faster or slower to keep the reserve in the cable constant.
        public void Pump(int inputRate)
        {
            int padding;
            Check(Client.GetCurrentPadding(out padding));
            if (padding == 0)
            {
                Array.Clear(output, 0, reserve * Channels);
                Write(reserve);
                averagePadding = padding = reserve;
                Dropouts++;
            }
            averagePadding += (padding - averagePadding) * 0.02;
            double correction = Math.Max(-0.004, Math.Min(0.004, (averagePadding - reserve) / reserve * 0.01));
            double step = (double)inputRate / Rate * (1 + correction);
            float fade = 1000f / (5 * Rate); // fade in and out within 5 ms to avoid clicks
            int frames = 0, space = bufferFrames - padding;
            while (read + 1 < written)
            {
                long index = (long)read;
                float a = ring[index & (RingSize - 1)], b = ring[(index + 1) & (RingSize - 1)], sample = a + (b - a) * (float)(read - index);
                read += step;
                if (frames == space) continue; // drop the backlog after a long hiccup
                gain = Open ? Math.Min(1, gain + fade) : Math.Max(0, gain - fade);
                for (int c = 0; c < Channels; c++) output[frames * Channels + c] = sample * gain;
                frames++;
            }
            if (frames > 0) Write(frames);
        }

        void Write(int frames)
        {
            IntPtr data;
            Check(render.GetBuffer(frames, out data));
            Marshal.Copy(output, 0, data, frames * Channels);
            Check(render.ReleaseBuffer(frames, 0));
        }
    }
}
