// SideTalk: hold a key and only Claude hears you, release it and everybody else does.
//
// The microphone is passed on to one of two virtual audio cables (the audio devices that come with Steam).
// The cable for everyone is the Windows default microphone while the app runs. After closing it, Windows
// itself keeps forwarding the microphone, so that everybody hears you.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("SideTalk")]
[assembly: System.Reflection.AssemblyProduct("SideTalk")]
[assembly: System.Reflection.AssemblyDescription("Hold a key to talk to Claude only")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace SideTalk
{
    static class Program
    {
        public static SynchronizationContext Ui;
        public const string QuitEvent = "SideTalk-quit";
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            string option = args.Length > 0 ? args[0] : "", file = args.Length > 1 ? args[1] : null;
            if (option == "--quit")
            {
                EventWaitHandle quit;
                if (EventWaitHandle.TryOpenExisting(QuitEvent, out quit)) quit.Set();
                return;
            }
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; // no long pauses in the sound
            SetProcessDPIAware(); // otherwise everything is blurry on scaled screens
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (file != null && option == "--icon") { Logo.SaveIcon(file); return; }
            if (file != null && option == "--pictures") { App.SavePictures(file); return; }
            if (file != null && option == "--test-devices") { SelfTest.Devices(file); return; }

            bool test = file != null && option == "--test", first;
            using (var mutex = new Mutex(true, test ? "SideTalk-test" : "SideTalk-running", out first))
            {
                if (!first) { MessageBox.Show("SideTalk is already running.", "SideTalk"); return; }
                Ui = new WindowsFormsSynchronizationContext();
                SynchronizationContext.SetSynchronizationContext(Ui);
                if (test) SelfTest.InstallGuard();
                var app = new App(test);
                if (test) SelfTest.Run(app, file);
                Application.Run(app);
                GC.KeepAlive(mutex);
            }
        }
    }
}
