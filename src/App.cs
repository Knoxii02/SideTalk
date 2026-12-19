using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SideTalk
{
    // The app in the notification area
    class App : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const int TapTime = 200; // ms: shorter presses type the key, longer ones switch
        readonly Settings settings = Settings.Load();
        readonly Router router;
        readonly KeyHook hook;
        readonly Overlays overlay = new Overlays();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly TrayMenu menu = new TrayMenu();
        readonly System.Windows.Forms.Timer releaseTimer = new System.Windows.Forms.Timer(), holdTimer = new System.Windows.Forms.Timer(), checkTimer = new System.Windows.Forms.Timer();
        readonly System.Diagnostics.Stopwatch pressTime = new System.Diagnostics.Stopwatch();
        readonly Icon idleIcon = Logo.TrayIcon(Logo.White), talkIcon = Logo.TrayIcon(Logo.Orange), errorIcon = Logo.TrayIcon(Color.FromArgb(235, 70, 70)), pauseIcon = Logo.TrayIcon(Color.FromArgb(90, 160, 250));
        readonly SynchronizationContext ui = Program.Ui;
        Form keyDialog;
        readonly bool test;
        bool closed, shared; // shared: the cable for everyone is the default microphone
        int failures;

        public App(bool test)
        {
            this.test = test;
            if (!test) Prepare();
            settings.RememberMicrophone();
            Forward(false);
            router = new Router(settings);
            hook = new KeyHook();
            hook.Key = settings.Key;
            hook.OnlyInjected = test;
            hook.Pressed = delegate
            {
                releaseTimer.Stop();
                pressTime.Restart();
                if (!router.Talk) holdTimer.Start();
            };
            hook.Released = delegate
            {
                holdTimer.Stop();
                if (!router.Talk || pressTime.ElapsedMilliseconds < TapTime) ui.Post(delegate { hook.TypeKey(); }, null);
                if (router.Talk) releaseTimer.Start();
            };
            hook.UpdateMouseHook();
            holdTimer.Interval = TapTime;
            holdTimer.Tick += delegate { holdTimer.Stop(); router.Talk = true; UpdateState(); };
            releaseTimer.Interval = Math.Max(1, settings.ReleaseDelay);
            releaseTimer.Tick += delegate { StopTalking(); };
            checkTimer.Interval = 500;
            checkTimer.Tick += delegate { UpdateState(); };
            checkTimer.Start();

            tray.ContextMenuStrip = menu;
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; BuildMenu(); };
            // A left click opens the same menu
            tray.MouseUp += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(tray, null);
            };
            BuildMenu();
            UpdateState();
            tray.Visible = true;

            if (!test)
            {
                var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Program.QuitEvent);
                ThreadPool.RegisterWaitForSingleObject(quit, delegate { ui.Post(delegate { ExitThread(); }, null); }, null, -1, true);
            }
            SystemEvents.SessionEnding += delegate { ShareDefault(false); Forward(true); };
            SystemEvents.SessionSwitch += delegate { ui.Post(delegate { hook.Reset(); StopTalking(); }, null); }; // the release gets lost when the PC is locked
        }

        public Settings Settings { get { return settings; } }
        public Router Router { get { return router; } }
        public bool OverlayVisible { get { return overlay.Visible; } }
        public int OverlayScreens { get { return overlay.CountScreens(); } }

        public void TogglePause()
        {
            StopTalking();
            router.Pause = hook.Paused = !router.Pause;
            hook.Reset();
            UpdateState();
        }

        void StopTalking()
        {
            releaseTimer.Stop();
            holdTimer.Stop();
            router.Talk = false;
            UpdateState();
        }

        void Prepare()
        {
            bool firstStart = !Settings.Exists;
            try
            {
                if (!Setup.Run(settings) && !firstStart) return;
                string name = Device.Find(true, settings.ClaudeCable).Name;
                new MessageWindow("One last step", "In the volume mixer, set the input device\nof Claude to\n\n" + name, "Open volume mixer", "ms-settings:apps-volume").Show();
            }
            catch (InvalidOperationException)
            {
                new MessageWindow("Audio devices not found", "SideTalk uses the audio devices that Steam\ninstalls for Remote Play.", "How to get them", "https://github.com/Knoxii02/SideTalk#requirements").Show();
            }
            catch (Exception e)
            {
                new MessageWindow("Setup failed", e.Message, "Open the sound settings", "ms-settings:sound").Show();
            }
        }

        void Forward(bool on)
        {
            if (test) return;
            try { settings.ForwardByWindows(on); }
            catch (Exception) { } // a cable is missing, the router reports that
        }

        // Makes the cable for everyone the default microphone, or the real one again. The self test leaves Windows alone.
        void ShareDefault(bool on)
        {
            if (test || shared == on) return;
            try
            {
                Device.SetDefaultMicrophone(on ? Device.Find(true, settings.SharedCable).Id : settings.MicrophoneId);
                shared = on;
            }
            catch (Exception) { } // a device is missing, the next round tries again
        }

        void UpdateState()
        {
            if (closed) return;
            bool talk = router.Talk, working = router.Working;
            failures = working ? 0 : failures + 1;
            if (working) ShareDefault(true);
            else if (failures > 6) ShareDefault(false); // not working for 3 seconds: do not leave anybody without sound
            if (overlay.Visible != (talk && working)) overlay.SetVisible(talk && working);
            string text = !working ? "Error: " + router.Error : router.Pause ? "Paused" : talk ? "Claude is listening" : "On";
            tray.Icon = !working ? errorIcon : router.Pause ? pauseIcon : talk ? talkIcon : idleIcon;
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        void BuildMenu()
        {
            menu.Items.Clear();
            menu.AddToggle("\uE769", "Pause", () => router.Pause, TogglePause);
            List<Device> devices = settings.Microphones();
            Device current = devices.Find(d => d.Id == settings.MicrophoneId);
            MenuEntry microphones = menu.Add("\uE720", "Microphone", current == null ? "missing" : ShortName(current.Name), null);
            foreach (Device device in devices)
            {
                string id = device.Id;
                menu.AddChoice(microphones, ShortName(device.Name), id == settings.MicrophoneId, delegate { settings.MicrophoneId = id; settings.Save(); router.Restart(); });
            }
            menu.Add("\uE765", "Hotkey", KeyHook.NameOf(settings.Key), ChooseKey);
            menu.AddToggle("\uE7E8", "Start with Windows", AutostartOn, delegate { SetAutostart(!AutostartOn()); });
            menu.AddLine();
            menu.Add("\uE711", "Close", null, ExitThread);
        }

        // "Microphone (2- USB Audio)" -> "USB Audio"
        static string ShortName(string name)
        {
            var match = System.Text.RegularExpressions.Regex.Match(name, @"\((?:\d+- ?)?(.+)\)$");
            return match.Success ? match.Groups[1].Value : name;
        }

        // Self test: clicks the real menu entry and returns all texts
        public string ClickMenu(string text)
        {
            BuildMenu();
            var texts = new List<string>();
            foreach (ToolStripItem item in menu.Items)
            {
                if (item is MenuEntry) texts.Add(item.Text);
                if (item.Text == text) item.PerformClick();
            }
            return string.Join(", ", texts.ToArray());
        }

        // Saves the windows as a picture, used for the README
        public static void SavePictures(string path)
        {
            using (var sample = new TrayMenu())
            using (var window = new KeyWindow())
            {
                bool pause = false;
                sample.AddToggle("\uE769", "Pause", () => pause, delegate { });
                MenuEntry microphone = sample.Add("\uE720", "Microphone", "USB Microphone", null);
                sample.AddChoice(microphone, "x", true, null);
                sample.Add("\uE765", "Hotkey", KeyHook.NameOf(0x6B), null).Select();
                sample.AddToggle("\uE7E8", "Start with Windows", () => true, delegate { });
                sample.AddLine();
                sample.Add("\uE711", "Close", null, null);
                sample.Show(new Point(-4000, -4000));
                window.CreateControl();
                using (Bitmap sign = Overlay.Draw(Style.Px(100) / 100f))
                using (var picture = new Bitmap(sample.Width + window.Width + 60, sample.Height + 40))
                {
                    using (Graphics g = Graphics.FromImage(picture)) { g.Clear(Color.FromArgb(232, 230, 224)); g.DrawImage(sign, sample.Width + 40, window.Height + 35, sign.Width, sign.Height); }
                    sample.DrawToBitmap(picture, new Rectangle(20, 20, sample.Width, sample.Height));
                    window.DrawToBitmap(picture, new Rectangle(sample.Width + 40, 20, window.Width, window.Height));
                    picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
        }
        void ChooseKey()
        {
            if (keyDialog != null) { keyDialog.Activate(); return; }
            StopTalking();
            keyDialog = new KeyWindow();
            keyDialog.FormClosed += delegate { hook.Learn = null; hook.UpdateMouseHook(); keyDialog = null; };
            hook.Learn = delegate(int key)
            {
                // Continue after the hook call has returned
                ui.Post(delegate
                {
                    if (key != 0) { settings.Key = hook.Key = key; hook.Reset(); settings.Save(); UpdateState(); }
                    if (keyDialog != null) keyDialog.Close();
                }, null);
            };
            hook.UpdateMouseHook();
            keyDialog.Show();
        }

        static bool AutostartOn()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey)) return key != null && key.GetValue("SideTalk") != null;
        }

        static void SetAutostart(bool on)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue("SideTalk", "\"" + System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName + "\"");
                else key.DeleteValue("SideTalk", false);
            }
        }

        protected override void ExitThreadCore()
        {
            if (!closed)
            {
                closed = true;
                checkTimer.Stop();
                hook.Dispose();
                overlay.SetVisible(false);
                tray.Visible = false;
                ShareDefault(false);
                router.Dispose();
                Forward(true);
            }
            base.ExitThreadCore();
        }
    }
}
