using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace SideTalk
{
    // Stored in %APPDATA%\SideTalk\settings.ini, so the exe works from any folder
    class Settings
    {
        public int Key = 0x6B; // Num +
        public int ReleaseDelay = 300; // ms, keeps the last word from being cut off
        public string MicrophoneId; // the real microphone, remembered on the first start
        // Part of the device name. The cable for everyone is the one whose delay is always short.
        public string ClaudeCable = "Steam Streaming Speakers", SharedCable = "Steam Streaming Microphone";
        static readonly string FilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SideTalk", "settings.ini");

        public static bool Exists { get { return File.Exists(FilePath); } }

        public static Settings Load()
        {
            var settings = new Settings();
            foreach (string line in Exists ? File.ReadAllLines(FilePath, Encoding.UTF8) : new string[0])
            {
                int split = line.IndexOf('=');
                if (split < 0) continue;
                string name = line.Substring(0, split).Trim(), value = line.Substring(split + 1).Trim();
                int number;
                if (value == "") continue;
                if (name == "hotkey" && int.TryParse(value, out number) && number > 0) settings.Key = number;
                if (name == "release_ms" && int.TryParse(value, out number) && number >= 0 && number <= 5000) settings.ReleaseDelay = number;
                if (name == "microphone") settings.MicrophoneId = value;
                if (name == "cable_claude") settings.ClaudeCable = value;
                if (name == "cable_everyone") settings.SharedCable = value;
            }
            return settings;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[]
            {
                "hotkey=" + Key, "release_ms=" + ReleaseDelay, "microphone=" + MicrophoneId, "cable_claude=" + ClaudeCable, "cable_everyone=" + SharedCable,
            }, Encoding.UTF8);
        }

        // First start: use the microphone that is the Windows default right now
        public void RememberMicrophone()
        {
            if (MicrophoneId != null) return;
            List<Device> all = Microphones();
            Device first = all.Find(d => d.IsDefault) ?? (all.Count > 0 ? all[0] : null);
            if (first == null) return;
            MicrophoneId = first.Id;
            Save();
        }

        // While the app is closed: microphone -> cable for Claude -> cable for everyone, so that everybody hears you.
        // Has to be off while it runs, otherwise Claude would listen without the key.
        public void ForwardByWindows(bool on)
        {
            string claudeOutput = Device.Find(false, ClaudeCable).Id, sharedOutput = Device.Find(false, SharedCable).Id, claudeInput = Device.Find(true, ClaudeCable).Id;
            if (on)
            {
                Device.SetForward(Microphone().Id, claudeOutput, true);
                Device.SetForward(claudeInput, sharedOutput, true);
                return;
            }
            foreach (Device device in Device.List(true))
            {
                string target = Device.ForwardTarget(device.Id);
                if (target == claudeOutput || target == sharedOutput) Device.SetForward(device.Id, target, false);
            }
        }

        // The cables are no real microphones, using one of them would create a loop
        public List<Device> Microphones()
        {
            return Device.List(true).FindAll(d => !d.Is(ClaudeCable) && !d.Is(SharedCable));
        }

        public Device Microphone()
        {
            Device found = Microphones().Find(d => d.Id == MicrophoneId);
            if (found == null) throw new InvalidOperationException("Microphone missing");
            return found;
        }
    }
}
