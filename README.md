<img src="docs/icon.png" width="96" align="right" alt="">

# SideTalk

Hold a key and only Claude hears you. Let go and everyone else does.

SideTalk is for people who talk to Claude by voice while they are in a Discord or Teams call or in a game. Without it, you have to mute yourself in one app and unmute in the other every time.

![The SideTalk menu, the window for changing the hotkey and the "Claude is listening" sign](docs/screenshot.png)

| | Discord, Teams, games | Claude |
|---|---|---|
| Key released | hear you | hears nothing |
| **Key held** | hear nothing | hears you |
| Paused | hear you | hears you |
| SideTalk closed | hear you | hears you |

While you hold the key, a small "Claude is listening" sign appears in the bottom right corner of every screen.

## Requirements

- 64-bit Windows 11. Windows 10 may work, but I haven't tried it.
- **Steam's audio devices**, "Steam Streaming Speakers" and "Steam Streaming Microphone". Steam installs them for Remote Play. SideTalk uses them as virtual cables and switches them on for you. Steam itself doesn't have to run.

If you don't have them, any two other virtual audio cables should work too, see [Settings](#settings).

## Setup

1. Download `SideTalk.exe` from the [latest release](https://github.com/Knoxii02/SideTalk/releases/latest) and start it. There is nothing to install. The file isn't signed, so Windows may show a warning the first time.
2. Open the Windows volume mixer (SideTalk offers a button for it) and set the input device of Claude to **SideTalk Claude**. Claude only shows up there while it is using the microphone, so start a voice chat first. For Claude Code, the entry is called "Claude Code".
3. In your other apps, choose the **default** microphone. Apps that are set to your real microphone can't be muted by SideTalk.

## Using it

- Hold **Num +** to talk to Claude. Wait for the sign before you start, it takes 0.2 seconds.
- A short tap still types a normal "+".
- Click the icon next to the clock to pause, change the hotkey or the microphone, start SideTalk with Windows, or close it. Mouse side buttons work as a hotkey too.

## Good to know

- Your voice arrives about 0.1 seconds later than without SideTalk. For Claude it can be up to half a second.
- Close SideTalk from its menu. If you end it in the Task Manager, nobody hears you until you start it again.
- If a game runs as administrator, start SideTalk as administrator too. Otherwise Windows doesn't pass the key on.
- SideTalk records nothing and sends nothing over the internet. It only passes your microphone on to other apps on your PC.

## Settings

Settings are stored in `%APPDATA%\SideTalk\settings.ini`. Two of them are not in the menu:

- `release_ms`: how long Claude keeps listening after you let go, 300 by default
- `cable_claude` and `cable_everyone`: part of the names of the two virtual cables

## How it works

SideTalk reads your microphone and writes it into one of two virtual cables. The cable for everyone is your default microphone while SideTalk runs. Muting the real microphone wouldn't work, because Windows then mutes it for every app, including SideTalk.

When you close it, your real microphone becomes the default again, and Windows forwards it to both cables with its "Listen to this device" feature. That's why everyone still hears you.

## Building

Run `build.cmd`. It uses the C# compiler that comes with Windows, so you don't need Visual Studio.

`SideTalk.exe --test result.txt` runs the self test. It presses the hotkey artificially and checks with a very quiet test tone who can hear it.

---

SideTalk is a hobby project and not affiliated with Anthropic, Discord or Valve. You may use and change it freely under the [MIT License](LICENSE).
