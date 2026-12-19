using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace SideTalk
{
    // Prepares Steam's audio devices as virtual cables. Steam leaves them switched off, and the two ends of
    // each cable use different formats, which would change the pitch of your voice.
    static class Setup
    {
        // Returns true if something had to be changed, throws if a device does not exist
        public static bool Run(Settings settings)
        {
            var defaults = new List<string>();
            for (int i = 0; i < 6; i++) defaults.Add(Device.Default(i < 3, i % 3));

            bool enabled = false;
            foreach (string cable in new[] { settings.ClaudeCable, settings.SharedCable })
                foreach (bool microphone in new[] { false, true })
                {
                    Device device = Device.Find(microphone, cable, Device.Active | Device.Disabled);
                    if (device.State == Device.Active) continue;
                    Device.Policy().SetEndpointVisibility(device.Id, 1);
                    enabled = true;
                }
            if (enabled)
            {
                Thread.Sleep(1500);
                // Windows may pick a newly enabled device as default, so restore the previous ones
                for (int i = 0; i < 6; i++)
                    if (defaults[i] != null && Device.Default(i < 3, i % 3) != defaults[i]) Device.Policy().SetDefaultEndpoint(defaults[i], i % 3);
            }

            bool formatted = false;
            foreach (string cable in new[] { settings.ClaudeCable, settings.SharedCable })
            {
                Device output = Device.Find(false, cable), input = Device.Find(true, cable);
                if (!MatchFormat(output.Id, input.Id)) continue;
                formatted = true;
                Thread.Sleep(500);
                Device.Neutral(Device.Find(true, cable).Volume()); // Steam's microphone amplifies by 30 dB otherwise
                Device.Rename(input.Id, cable == settings.ClaudeCable ? "SideTalk Claude" : "SideTalk Everyone");
            }
            return enabled || formatted;
        }

        // Gives the recording end of a cable the format of its playback end
        static bool MatchFormat(string outputId, string inputId)
        {
            IPolicyConfig policy = Device.Policy();
            IntPtr output, input, mix;
            Stream.Check(policy.GetDeviceFormat(outputId, 0, out output));
            Stream.Check(policy.GetDeviceFormat(inputId, 0, out input));
            // Channels, sample rate and bits per sample of WAVEFORMATEX
            if (Marshal.ReadInt16(output, 2) == Marshal.ReadInt16(input, 2) && Marshal.ReadInt32(output, 4) == Marshal.ReadInt32(input, 4) && Marshal.ReadInt16(output, 14) == Marshal.ReadInt16(input, 14)) return false;
            Stream.Check(policy.GetMixFormat(outputId, out mix));
            Stream.Check(policy.SetDeviceFormat(inputId, output, mix));
            return true;
        }
    }
}
