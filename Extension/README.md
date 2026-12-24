# Catty Extension for Brave

Load this lightweight extension into **Brave** so Catty can detect the exact distracting URL (e.g. YouTube, Reddit, TikTok), jump toward the tab's position, warn you, and cleanly swat only that tab closed.

## Setup (takes ~20 seconds)
1. Open Brave and navigate to `brave://extensions`.
2. Turn on **Developer mode** (top-right toggle).
3. Click **Load unpacked** and select this `Extension` folder.

That's it! It connects automatically to Catty on `ws://127.0.0.1:47321/`.

> Even without the extension, Catty includes a built-in Windows fallback that checks the active browser window title and sends `Ctrl+W` after the warning bubble.
