using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SideTalk
{
    // Self test: listens to both cables while the key is pressed artificially
    class Listener
    {
        readonly Thread thread;
        volatile bool stop;
        volatile float level, peak;
        int rate = 48000;

        public Listener(string cable)
        {
            thread = new Thread(delegate()
            {
                using (var recorder = new Recorder(Device.Find(true, cable)))
                {
                    var mono = new float[0];
                    double re = 0, im = 0, sum = 0;
                    int counted = 0, parts = 0;
                    float loudest = 0;
                    rate = recorder.Rate;
                    recorder.Start();
                    while (!stop)
                    {
                        recorder.Wait(200);
                        int frames;
                        while ((frames = recorder.Read(ref mono)) > 0)
                        {
                            for (int i = 0; i < frames; i++, counted++)
                            {
                                double angle = 2 * Math.PI * Router.TestHz * counted / rate;
                                re += mono[i] * Math.Cos(angle);
                                im += mono[i] * Math.Sin(angle);
                                loudest = Math.Max(loudest, Math.Abs(mono[i]));
                            }
                            // Short parts of 5 to 10 ms: the speed correction shifts the pitch slightly,
                            // measured over a longer time the tone would cancel itself out
                            if (counted < rate / 200) continue;
                            sum += 2 * Math.Sqrt(re * re + im * im) / counted;
                            re = im = 0;
                            if (++parts == 5)
                            {
                                level = (float)(sum / parts); // only the test tone, not real sound in the room
                                peak = loudest;
                                loudest = 0;
                                sum = 0;
                                parts = 0;
                            }
                            counted = 0;
                        }
                    }
                }
            });
            thread.IsBackground = true;
            thread.Start();
        }

        public float Level { get { return level; } } // only the test tone
        public float Peak { get { return peak; } } // any sound
        public void Stop() { stop = true; thread.Join(1000); }
    }

    static class SelfTest
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        delegate IntPtr GuardProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int type, GuardProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static GuardProc guard;
        static int passed, typed, failed; // artificial key presses that got through, typed by the app, errors
        static readonly List<string> lines = new List<string>();

        // Runs behind the real hook and keeps the test from typing into other windows
        public static void InstallGuard()
        {
            guard = delegate(int code, IntPtr message, IntPtr data)
            {
                if (code >= 0 && (Marshal.ReadInt32(data, 8) & 0x10) != 0) { if (Marshal.ReadIntPtr(data, 16) == KeyHook.TypedByUs) typed++; else passed++; return (IntPtr)1; }
                return CallNextHookEx(IntPtr.Zero, code, message, data);
            };
            SetWindowsHookEx(13, guard, GetModuleHandle(null), 0);
        }

        static void Result(bool good, string text) { if (!good) failed++; lines.Add((good ? "PASS " : "FAIL ") + text); }

        public static void Run(App app, string output)
        {
            bool numpadEnter = app.Settings.Key == KeyHook.NumpadEnter;
            Action<bool> press = delegate(bool down) { keybd_event((byte)(app.Settings.Key & 0xFF), (byte)(numpadEnter ? 0x1C : 0x1D), down ? 1u : 3u, UIntPtr.Zero); };
            lines.Add("Key: " + KeyHook.NameOf(app.Settings.Key) + ", microphone: " + app.Settings.Microphone().Name);
            var thread = new Thread(delegate()
            {
                try { Steps(app, press); }
                catch (Exception e) { Result(false, "exception: " + e); }
                lines.Add(failed == 0 ? "ALL OK" : failed + " FAILED");
                File.WriteAllLines(output, lines.ToArray(), Encoding.UTF8);
                Program.Ui.Post(delegate { app.ExitThread(); }, null);
            });
            thread.IsBackground = true;
            thread.Start();
        }

        // Checks what happens outside of the app: first start, default microphone and forwarding by Windows
        public static void Devices(string output)
        {
            Settings settings = Settings.Load();
            var claude = new Listener(settings.ClaudeCable);
            var others = new Listener(settings.SharedCable);
            var lines = new List<string>();
            Action<string, bool> check = delegate(string name, bool on)
            {
                float direct = claude.Peak; // room noise of the real microphone
                using (var tone = new Route(Device.Find(false, settings.ClaudeCable), true))
                {
                    // Test tone into the cable for Claude: does it reach the cable for everyone as well?
                    var samples = new float[tone.Rate / 100];
                    double phase = 0;
                    tone.Start();
                    for (int n = 0; n < 130; n++)
                    {
                        for (int i = 0; i < samples.Length; i++, phase += 2 * Math.PI * Router.TestHz / tone.Rate) samples[i] = (float)(Router.TestLevel * Math.Sin(phase));
                        tone.Push(samples, samples.Length);
                        tone.Pump(tone.Rate);
                        Thread.Sleep(10);
                    }
                    double chained = others.Level / Router.TestLevel;
                    lines.Add(((on ? direct > 0 && chained > 0.15 : direct == 0 && chained < 0.1) ? "PASS " : "FAIL ") + name + " | microphone at Claude " + direct.ToString("0.00000") + ", Claude's cable at everyone " + chained.ToString("0.00"));
                }
                Thread.Sleep(400);
            };
            lines.Add((Setup.Run(settings) ? "FAIL" : "PASS") + " devices are already set up, nothing to change");

            var before = new[] { Device.Default(true, 0), Device.Default(true, 1), Device.Default(true, 2) };
            string cable = Device.Find(true, settings.SharedCable).Id;
            Device.SetDefaultMicrophone(cable);
            bool set = Device.Default(true, 0) == cable && Device.Default(true, 1) == cable && Device.Default(true, 2) == cable;
            for (int role = 0; role < 3; role++) Device.Policy().SetDefaultEndpoint(before[role], role);
            bool back = Device.Default(true, 0) == before[0] && Device.Default(true, 1) == before[1] && Device.Default(true, 2) == before[2];
            lines.Add((set && back ? "PASS" : "FAIL") + " default microphone can be changed and restored");

            settings.ForwardByWindows(false); Thread.Sleep(800); check("forwarding off", false);
            settings.ForwardByWindows(true); Thread.Sleep(1500); check("forwarding on: everyone hears you without the app", true);
            settings.ForwardByWindows(false); Thread.Sleep(1200); check("forwarding off again: Claude hears nothing", false);
            File.WriteAllLines(output, lines.ToArray(), Encoding.UTF8);
        }

        static void Steps(App app, Action<bool> press)
        {
            var claude = new Listener(app.Settings.ClaudeCable);
            var others = new Listener(app.Settings.SharedCable);
            Action<string, bool, bool> check = delegate(string name, bool claudeHears, bool othersHear)
            {
                double c = claude.Level / Router.TestLevel, d = others.Level / Router.TestLevel;
                bool sign = app.OverlayVisible, good = (claudeHears ? c > 0.2 : c < 0.1) && (othersHear ? d > 0.2 : d < 0.1) && sign == (claudeHears && !othersHear);
                Result(good, name + " | Claude " + c.ToString("0.00") + ", everyone else " + d.ToString("0.00") + ", sign " + (sign ? "on" : "off"));
            };
            for (int i = 0; i < 200 && !app.Router.Working; i++) Thread.Sleep(100);
            Result(app.Router.Working, "routing works" + (app.Router.Working ? "" : ": " + app.Router.Error));
            int lag = Math.Min(app.Router.Delay, 1000); // the sound reaches Claude that much later
            lines.Add("     delay of the cable for Claude: " + lag + " ms");
            app.Router.TestTone = true;
            Thread.Sleep(1000 + lag); check("start: everyone but Claude hears", false, true);
            press(true); Thread.Sleep(600 + lag); check("key held: only Claude hears", true, false);
            int screens = 0;
            Program.Ui.Send(delegate { screens = app.OverlayScreens; }, null);
            Result(screens == Screen.AllScreens.Length, "sign on " + screens + " of " + Screen.AllScreens.Length + " screens");
            press(true); press(true); Thread.Sleep(1500); check("held for long: stays with Claude", true, false);
            press(false); Thread.Sleep(150); check("right after the release: still Claude", true, false);
            press(true); Thread.Sleep(500); check("pressed again right away: stays with Claude", true, false);
            press(false); Thread.Sleep(800 + lag); check("released: everyone but Claude hears", false, true);
            Result(passed == 0 && typed == 0, "holding types nothing and triggers nothing elsewhere");
            press(true); Thread.Sleep(100); press(false); Thread.Sleep(400 + lag); check("short tap: nothing switches", false, true);
            Result(typed == 2 && passed == 0, "short tap: types exactly one character");
            typed = 0;

            string texts = null;
            Program.Ui.Send(delegate { texts = app.ClickMenu("Pause"); }, null);
            Result(texts == "Pause, Microphone, Hotkey, Start with Windows, Close", "menu: " + texts);
            Result(typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) != null, "left click can open the menu");
            Thread.Sleep(600 + lag); check("pause: everyone hears, Claude as well", true, true);
            press(true); Thread.Sleep(600 + lag); check("pause: holding the key changes nothing", true, true);
            press(false); Thread.Sleep(100);
            Result(passed == 2 && typed == 0, "pause: the key works normally everywhere");
            passed = 0;
            Program.Ui.Send(delegate { app.ClickMenu("Pause"); }, null);
            Thread.Sleep(600 + lag); check("pause ended: everyone but Claude hears", false, true);
            press(true); Thread.Sleep(600 + lag); check("after the pause: the key works again", true, false);
            Program.Ui.Send(delegate { app.ClickMenu("Pause"); }, null); // pause while holding
            Thread.Sleep(600 + lag); check("pause while holding: everyone hears", true, true);
            press(false);
            Program.Ui.Send(delegate { app.ClickMenu("Pause"); }, null);
            passed = 0;
            keybd_event(0x0D, 0x1C, 0, UIntPtr.Zero); keybd_event(0x0D, 0x1C, 2, UIntPtr.Zero); Thread.Sleep(200);
            Result(passed == 2, "the normal Enter key still works everywhere");
            Result(app.Router.Dropouts == 0, "sound without dropouts: " + app.Router.Dropouts);
            claude.Stop();
            others.Stop();
        }
    }
}
