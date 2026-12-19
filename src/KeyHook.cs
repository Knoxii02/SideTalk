using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SideTalk
{
    // The global hotkey
    class KeyHook : IDisposable
    {
        delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int type, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        public const int NumpadEnter = 0x10D; // Windows reports both Enter keys as 0x0D, the one on the numpad is also "extended"
        const int Keyboard = 13, Mouse = 14, Escape = 0x1B, Enter = 0x0D;
        readonly HookProc keyboardProc, mouseProc; // keep a reference, otherwise the garbage collector removes them
        IntPtr keyboardHook, mouseHook;
        bool down;
        int swallowUp; // the key that was just chosen: swallow its release as well

        [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        public static readonly IntPtr TypedByUs = (IntPtr)0x4D534B31; // marks keys typed by this app
        int scanCode;
        bool extended;

        public int Key;
        public bool Paused; // let the key pass
        public bool OnlyInjected; // self test: do not touch real key presses
        public Action Pressed, Released;
        public Action<int> Learn; // set while a new key is being chosen (0 = canceled)

        public KeyHook()
        {
            keyboardProc = OnKeyboard;
            mouseProc = OnMouse;
            keyboardHook = SetWindowsHookEx(Keyboard, keyboardProc, GetModuleHandle(null), 0);
            if (keyboardHook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        }

        static bool IsMouseKey(int key) { return key >= 4 && key <= 6; }

        // The mouse hook only runs when it is needed
        public void UpdateMouseHook()
        {
            bool needed = IsMouseKey(Key) || Learn != null;
            if (needed && mouseHook == IntPtr.Zero) mouseHook = SetWindowsHookEx(Mouse, mouseProc, GetModuleHandle(null), 0);
            if (!needed && mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(mouseHook); mouseHook = IntPtr.Zero; }
        }

        public void Reset() { down = false; }

        // Types the swallowed key after all. Mouse buttons are not repeated.
        public void TypeKey()
        {
            if (IsMouseKey(Key)) return;
            uint flags = extended ? 1u : 0u;
            keybd_event((byte)(Key & 0xFF), (byte)scanCode, flags, (UIntPtr)(ulong)TypedByUs.ToInt64());
            keybd_event((byte)(Key & 0xFF), (byte)scanCode, flags | 2, (UIntPtr)(ulong)TypedByUs.ToInt64());
        }

        // true: swallow the key, it does nothing in other programs
        bool Handle(int key, bool isDown)
        {
            if (Learn != null && isDown)
            {
                Action<int> learn = Learn;
                Learn = null;
                swallowUp = key;
                learn(key == Escape ? 0 : key);
                return true;
            }
            if (!isDown && key == swallowUp) { swallowUp = 0; return true; }
            if (key != Key || Paused) return false;
            if (isDown && !down) { down = true; Pressed(); }
            if (!isDown && down) { down = false; Released(); }
            return true;
        }

        IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                int m = (int)message, key = Marshal.ReadInt32(data), flags = Marshal.ReadInt32(data, 8);
                if (Marshal.ReadIntPtr(data, 16) == TypedByUs || (OnlyInjected && (flags & 0x10) == 0)) return CallNextHookEx(IntPtr.Zero, code, message, data);
                if (key == Enter && (flags & 1) != 0) key = NumpadEnter;
                if (key == Key) { scanCode = Marshal.ReadInt32(data, 4); extended = (flags & 1) != 0; }
                if (Handle(key, m == 0x100 || m == 0x104)) return (IntPtr)1;
            }
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        IntPtr OnMouse(int code, IntPtr message, IntPtr data)
        {
            int m = (int)message, key = 0;
            if (code >= 0 && (m == 0x207 || m == 0x208)) key = 4;
            if (code >= 0 && (m == 0x20B || m == 0x20C)) key = (Marshal.ReadInt32(data, 8) >> 16) == 1 ? 5 : 6;
            if (key != 0 && Handle(key, m == 0x207 || m == 0x20B)) return (IntPtr)1;
            return CallNextHookEx(IntPtr.Zero, code, message, data);
        }

        public void Dispose()
        {
            if (keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(keyboardHook);
            if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook);
            keyboardHook = mouseHook = IntPtr.Zero;
        }

        public static string NameOf(int key)
        {
            switch (key)
            {
                case 4: return "Middle Mouse";
                case 5: return "Mouse 4";
                case 6: return "Mouse 5";
                case Enter: return "Enter";
                case NumpadEnter: return "Num Enter";
                case 0x6B: return "Num +";
                case 0x13: return "Pause";
                case 0x91: return "Scroll Lock";
                case 0xA2: return "Left Ctrl";
                case 0xA3: return "Right Ctrl";
                case 0xA0: return "Left Shift";
                case 0xA1: return "Right Shift";
                case 0xA4: return "Alt";
                case 0xA5: return "Right Alt";
                default: return ((Keys)key).ToString();
            }
        }
    }
}
