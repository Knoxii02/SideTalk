using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideTalk
{
    // Passes the microphone on all the time: to everyone, or to Claude only while Talk is set
    class Router : IDisposable
    {
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr AvSetMmThreadCharacteristics(string task, ref uint index);

        readonly Settings settings;
        readonly Thread thread;
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        volatile bool talk, pause, restart, working;
        volatile string error = "starting";
        public const int GoodDelay = 250;
        public volatile int Delay; // ms in the cable for Claude, without the microphone
        public volatile bool TestTone; // self test: a tone instead of the microphone
        public const double TestHz = 15000, TestLevel = 0.002; // too quiet and high to be heard, disturbs nobody in a running call
        public volatile int Dropouts; // how often a cable ran dry

        public Router(Settings settings)
        {
            this.settings = settings;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.Highest;
            thread.Start();
        }

        public bool Talk { get { return talk; } set { talk = value; } }
        public bool Pause { get { return pause; } set { pause = value; } } // everybody hears you, Claude as well
        public bool Working { get { return working; } }
        public string Error { get { return error; } }
        public void Restart() { restart = true; }

        void Run()
        {
            uint index = 0;
            AvSetMmThreadCharacteristics("Pro Audio", ref index);
            while (!stop.WaitOne(0))
            {
                restart = false;
                try { Forward(); }
                catch (Exception e) { error = e.Message; }
                working = false;
                if (!restart) stop.WaitOne(1000); // a device is missing: try again every second
            }
        }

        // Depending on the moment it is opened, Steam's driver holds back up to half a second of sound. The delay stays
        // the same as long as somebody listens. So the app itself listens all the time, and on start it reconnects
        // until the delay is short.
        void OpenClaudeCable(out Route route, out Recorder listener)
        {
            for (int attempt = 1; ; attempt++)
            {
                listener = new Recorder(Device.Find(true, settings.ClaudeCable));
                route = null;
                try
                {
                    route = new Route(Device.Find(false, settings.ClaudeCable), false);
                    listener.Start();
                    route.Start();
                    Delay = MeasureDelay(route, listener);
                    if (Delay < GoodDelay || attempt == 6 || restart || stop.WaitOne(0)) return;
                }
                catch (Exception)
                {
                    if (route != null) route.Dispose();
                    listener.Dispose();
                    throw;
                }
                route.Dispose();
                listener.Dispose();
                stop.WaitOne(50 * attempt); // another moment, another delay
            }
        }
        // Sends a quiet, very high beep into the cable and measures when it comes out
        static int MeasureDelay(Route route, Recorder listener)
        {
            var silence = new float[route.Rate / 100];
            var beep = new float[silence.Length * 3];
            for (int i = 0; i < beep.Length; i++) beep[i] = (float)(0.05 * Math.Sin(2 * Math.PI * 15000 * i / route.Rate));
            var heard = new float[0];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long sent = -1;
            route.Open = true;
            while (clock.ElapsedMilliseconds < 1000)
            {
                listener.Wait(20);
                int frames;
                while ((frames = listener.Read(ref heard)) > 0)
                {
                    double re = 0, im = 0;
                    for (int i = 0; i < frames; i++)
                    {
                        re += heard[i] * Math.Cos(2 * Math.PI * 15000 * i / listener.Rate);
                        im += heard[i] * Math.Sin(2 * Math.PI * 15000 * i / listener.Rate);
                    }
                    if (sent >= 0 && 2 * Math.Sqrt(re * re + im * im) / frames > 0.02) return (int)(clock.ElapsedMilliseconds - sent);
                    if (sent < 0 && clock.ElapsedMilliseconds > 100) { sent = clock.ElapsedMilliseconds; route.Push(beep, beep.Length); }
                    else route.Push(silence, silence.Length);
                    route.Pump(route.Rate);
                }
            }
            return int.MaxValue;
        }

        void Forward()
        {
            // The volume of the microphone for everyone belongs to the user and stays as set in Windows
            Device.Neutral(Device.Find(false, settings.SharedCable).Volume());
            Device.Neutral(Device.Find(false, settings.ClaudeCable).Volume());
            Device.Neutral(Device.Find(true, settings.ClaudeCable).Volume());
            Route claude;
            Recorder listener;
            OpenClaudeCable(out claude, out listener);
            using (claude)
            using (listener)
            using (var input = new Recorder(settings.Microphone()))
            using (var shared = new Route(Device.Find(false, settings.SharedCable), !talk))
            {
                var mono = new float[0];
                double phase = 0;
                IAudioEndpointVolume claudeVolume = Device.Find(true, settings.ClaudeCable).Volume();
                int rounds = 0;
                input.Start();
                shared.Start();
                while (!restart && !stop.WaitOne(0))
                {
                    if (!input.Wait(1000)) throw new InvalidOperationException("No sound from microphone");
                    bool now = talk, both = pause;
                    claude.Open = now || both;
                    shared.Open = !now || both;
                    int frames;
                    while ((frames = input.Read(ref mono)) > 0)
                    {
                        if (TestTone) for (int i = 0; i < frames; i++, phase += 2 * Math.PI * TestHz / input.Rate) mono[i] = (float)(TestLevel * Math.Sin(phase));
                        claude.Push(mono, frames);
                        shared.Push(mono, frames);
                    }
                    claude.Pump(input.Rate);
                    shared.Pump(input.Rate);
                    while (listener.Read(ref mono) > 0) { } // not needed
                    if (++rounds % 25 == 0) Device.Neutral(claudeVolume); // other programs may change it
                    Dropouts = claude.Dropouts + shared.Dropouts - 2; // the start does not count
                    working = true;
                }
            }
        }
        public void Dispose()
        {
            stop.Set();
            thread.Join(3000);
        }
    }
}
