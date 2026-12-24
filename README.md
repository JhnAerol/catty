# Catty 🐱

A lightweight Windows desktop productivity cat built with **C# WPF (.NET 10)** and a **Brave** companion extension.

Catty patrols your Windows taskbar, holds a floating Pomodoro focus timer, calls out distractions with speech bubbles, and jumps up to swat closed distracting browser tabs after a short warning countdown.

## Features
- **Roaming tabby cat**: Transparent, always-on-top, click-through overlay that walks and sits along the top edge of your taskbar (supports Primary, specific display, or All Screens).
- **Floating Pomodoro card**: Countdown timer, progress bar, `Focus` / `Break` modes, start/pause/reset/skip, auto-start next session, and a draggable **compact timer pill** (`—` / `⤢`) while Catty keeps roaming.
- **Tasks & Quick Capture**: Active focus task displayed on the timer card, mini To-Do list window (`Ctrl+Alt+C`), and **+2 treats** when you complete a task.
- **Focus Stats & Streaks**: Daily dashboard with focused minutes, completed Pomodoros, distractions resisted, tabs swatted, mood, treats, streak tracking, and a 7-day bar chart (plus a Daily Summary bubble).
- **Smarter distraction control**: Warning countdown speech bubble with per-site custom messages before swatting tabs closed, **Strict Focus Mode**, **Daily Site Pass** (5-min pass from a daily budget), and **fullscreen/gaming/meeting auto-pause**.
- **Health & idle awareness**: Micro-break tips (hydration, 20-20-20 eyes, posture) and automatic idle timer pause/resume.
- **Ambient focus audio**: Built-in looping **Rain**, **Cat Purr**, and **Soft Hum** generators (no external audio files needed).
- **Windows integration**: Launch at startup toggle, global keyboard shortcuts, system tray controls, and a Brave Manifest V3 companion extension (with Win32 fallback).

## Global Hotkeys
- `Ctrl+Alt+P` — Start / Pause Focus Timer
- `Ctrl+Alt+M` — Toggle Compact Timer Pill
- `Ctrl+Alt+S` — Snooze 5 minutes
- `Ctrl+Alt+H` — Hide / Show Catty
- `Ctrl+Alt+C` — Open Focus Tasks / Quick Capture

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
