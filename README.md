# Catty 🐱

A lightweight Windows desktop productivity cat built with **C# WPF (.NET 10)** and a **Brave** companion extension.

Catty patrols your Windows taskbar, holds a floating Pomodoro focus timer, calls out distractions with speech bubbles, and jumps up to swat closed distracting browser tabs after a short warning countdown.

## Features
- **Roaming tabby cat**: Transparent, always-on-top, click-through overlay that walks and sits along the top edge of your taskbar.
- **Floating Pomodoro card**: Countdown timer, progress bar, `Focus` / `Break` modes, start/pause/reset/skip, and a **compact timer pill** (`—` / `⤢`) that stays draggable while Catty keeps roaming.
- **Warning before swatting**: Shows a countdown speech bubble (default `3s`, e.g., `YouTube again? (3s)`) before jumping toward the tab bar to close the distracting tab. Switching away cancels the swat.
- **Brave extension bridge**: Manifest V3 extension connects over `ws://127.0.0.1:47321/` for exact URL matching and single-tab closing. Includes a built-in Win32 window-title fallback when the extension isn't connected.
- **Customizable settings**: Blocked domains, allowed keywords, work hours, timer durations, warning delay, cat size, walking toggle, and sound cues.

## Requirements
- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/)

## Run
```powershell
dotnet run
```

Or build once and run the executable:
```powershell
dotnet build -c Release
.\bin\Release\net10.0-windows\Catty.exe
```

## Brave Extension Setup
1. Open Brave and go to `brave://extensions`.
2. Turn on **Developer mode**.
3. Click **Load unpacked** and select the `Extension` folder.

See [`Extension/README.md`](Extension/README.md) for details.
