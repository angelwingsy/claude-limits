# Claude Limits: Claude usage limits in your Mac menu bar or Windows tray

**Claude Limits is a free, open-source app for macOS and Windows that shows how much of your Claude usage limit you have left.** It tracks your 5-hour session limit, your weekly limit and per-model weekly limits (such as Fable), with the exact time each one resets. A pixel Claude sits in your Mac menu bar or Windows system tray and gets more nervous as you get closer to a limit.

<p align="center">
  <img src="docs/mascot.gif" alt="Pixel Claude mascot for the Claude Limits app on macOS and Windows: calm under 50% usage, busy from 50 to 80%, sweating above 80%" width="600">
</p>

## Features

- **Claude usage at a glance.** On a Mac, the menu bar shows your current session and weekly usage, for example `6% · 67%`. On Windows, hover over the tray icon to read the same two numbers.
- **Every limit on your plan.** Click the crab for a pop-up with the 5-hour session limit, the weekly limit and each per-model weekly limit.
- **Reset times.** See when your Claude limit resets: "Resets in 2 hr 21 min" or "Resets Sat 12:00".
- **A mascot with moods.** It is calm while you have plenty of usage left, wide awake from 50%, and sweating above 80%.
- **Dances while Claude works (Mac).** On a Mac, the pixel Claude dances whenever Claude is generating a reply anywhere on your computer: the Claude desktop app, Claude Code, Claude Design or claude.ai in any browser. When Claude finishes, it stands still, blinks now and then, and waits for you. On Windows it blinks.
- **Covers Claude Code too.** Your plan limits are shared across claude.ai, the Claude desktop app and Claude Code, so the numbers include all of them.
- **Opens at login.** Tick **Open at login** in the pop-up and Claude Limits starts with your computer.
- **Light and private.** One small source file per system, no Dock or taskbar icon, no analytics. It only talks to claude.ai.

<p align="center">
  <img src="docs/menubar.png" alt="Claude Limits in the macOS menu bar showing 6% session usage and 67% weekly usage" width="236"><br><br>
  <img src="docs/popup.png" alt="Claude Limits pop-up on macOS with current session, weekly and Fable weekly usage limits and their reset times" width="420"><br><br>
  <img src="docs/popup-windows.png" alt="Claude Limits pop-up on Windows 11 above the system tray with current session, weekly and Fable weekly usage limits and their reset times" width="290">
</p>

## Install

### macOS

Requires macOS 14 Sonoma or later and the Xcode Command Line Tools (`xcode-select --install`).

```bash
git clone https://github.com/angelwingsy/claude-limits.git
cd claude-limits
./build.sh
open ~/Applications/"Claude Limits.app"
```

Click the crab in the menu bar, choose **Sign in**, and log in to claude.ai in the window that opens. The login is remembered between launches.

### Windows

Requires Windows 10 or 11. Download `ClaudeLimits-Windows.zip` from [Releases](https://github.com/angelwingsy/claude-limits/releases/latest), unzip it anywhere and run `ClaudeLimits.exe`. Keep the files in the zip together. The app is unsigned, so Windows may ask you to confirm the first run: choose **More info**, then **Run anyway**.

The pixel Claude sits in the system tray, next to the clock. Windows may tuck it under the **^** arrow; drag it onto the taskbar to keep it in view. Click it, choose **Sign in**, and log in to claude.ai in the window that opens. The login is remembered between launches.

To build it yourself, install the [.NET SDK](https://dotnet.microsoft.com/download) and run `dotnet publish windows/ClaudeLimits.csproj -c Release -o out`.

## FAQ

### How do I check my Claude usage limit on a Mac or a Windows PC?

Install Claude Limits. On a Mac, look at the menu bar: the first number is your 5-hour session usage and the second is your weekly usage. On Windows, hover over the crab in the system tray. Click the crab for every limit and its reset time. The same figures appear on the claude.ai usage page (Settings → Usage).

### When does my Claude usage limit reset?

The session limit resets 5 hours after your session starts. The weekly limits reset at a fixed time each week. Claude Limits shows both reset times in the pop-up.

### Does it work with Claude Code?

Yes. When you sign in to Claude Code with your Claude account, it uses the same plan limits as claude.ai, and Claude Limits shows the combined usage.

### Which Claude plans does it support?

Any claude.ai plan that has usage limits, including Pro, Max and Team. If your account belongs to several organizations, it reads the one you last used on claude.ai.

### Is it safe? Where does my data go?

Your login stays in the app's own web view on your computer. The app reads the same usage data the claude.ai usage page shows and sends nothing anywhere else. All the code is in [`main.swift`](main.swift) for macOS and [`windows/Program.cs`](windows/Program.cs) for Windows, so you can read it before you run it.

### What is different on Windows?

The limits, reset times, moods and pop-up are the same. Two things differ. Windows has no room for text beside a tray icon, so the percentages appear when you hover over the crab. And the crab blinks but does not dance while Claude works, because Windows gives per-connection traffic only to apps that run as administrator.

### Why does the crab dance on my Mac when I'm not using Claude?

Anything that downloads from claude.ai counts, such as opening a claude.ai page or a Claude Code session loading. The dance stops a few seconds later. If you sit behind a corporate proxy, all traffic goes to the proxy, and the crab cannot tell Claude apart from other traffic.

### The numbers disappeared. What now?

Click the crab and choose **Usage page** to check you are still signed in. The app reads claude.ai's internal API, which is undocumented and can change. Errors are logged to `~/Library/Logs/ClaudeLimits.log` on a Mac and `%LOCALAPPDATA%\ClaudeLimits\ClaudeLimits.log` on Windows; please open an issue if it breaks.

## How it works

A hidden web view (WebKit on macOS, WebView2 on Windows) keeps you signed in to claude.ai and fetches your organization's usage data every 5 minutes, after each page load and whenever you open the pop-up. The mascot is drawn pixel by pixel in code. On macOS the menu bar item and pop-up are built with AppKit and SwiftUI; on Windows the tray icon and pop-up are built with Windows Forms on the .NET Framework that ships with Windows.

To know when Claude is working, the Mac app keeps macOS's built-in `nettop` running and reads, once a second, how many bytes each connection to Anthropic's servers received, over TCP and over UDP (the desktop app and Claude Design use HTTP/3). A streaming reply feeds one connection every second, while idle traffic (heartbeats, polling) arrives in single blips. So the crab dances when any connection is busy in 3 of the last 4 seconds, and keeps dancing for 10 seconds to ride out pauses such as tool runs. While Claude thinks, the server sends a small keep-alive every second, which keeps the dance going too. The app reads byte counts only, never the content, and needs no extra permissions.

The rule's numbers are constants at the top of `ActivityMonitor` in `main.swift`. To see every sample, launch the app with `open ~/Applications/"Claude Limits.app" --args --debug` and watch `~/Library/Logs/ClaudeLimits.log`.

| File | What it does |
| --- | --- |
| `main.swift` | The whole Mac app: menu bar item, pop-up, pixel mascot and data fetching |
| `build.sh` | Compiles it into `~/Applications/Claude Limits.app` |
| `windows/Program.cs` | The whole Windows app: tray icon, pop-up, pixel mascot and data fetching |
| `.github/workflows/windows.yml` | Builds and test-launches the Windows app, and attaches the zip to each release |

## Contributing

Issues and pull requests are welcome, especially new mascot moods and dance moves, and a way to make the crab dance on Windows.

## Disclaimer

Claude Limits is an unofficial fan project and is not affiliated with or endorsed by Anthropic. Claude is a trademark of Anthropic.

## License

[MIT](LICENSE)
