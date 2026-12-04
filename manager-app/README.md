# Fire Tablet Manager

A Windows desktop app made from a private Claude artifact: https://claude.ai/artifact/AWg3n7UsrbzH7yHj2NYmGC

## What it does
- Status, screenshot, screen dark/wake, reload and kiosk restart for both tablets.
- Admin panel per tablet: Start URL, brightness, volume, on-screen message and speech, lock/unlock kiosk, and every Fully setting. Passwords and PINs are hidden, Remote Admin settings are locked, and nothing clears web storage (the plane tracker lives there).
- Watches the `PhotoFrameSync` scheduled task, shows a tray light, and sends a notification when it fails or has not run for 26 hours.
- Sync now: runs `node sync.js` in `C:\PhotoFrameSync`.

## Where it runs
A Windows PC on the 10.3.40.x network, through the Claude desktop app signed in to the owner's account.

## How to start
Open the artifact in the Claude desktop app, choose Install as app, open it and click Allow and start. Then click Start with Windows.

## Files it uses on the PC
- `C:\PhotoFrameSync\sync.js`, `album.txt` (needed for Sync now)
- `%USERPROFILE%\photoframe-tablet-passwords.json` (tablet passwords, never in git)
- `%USERPROFILE%\photoframe-manager.json` (last manual sync result)

## Changing it
Edit `manager.html` and republish to the same artifact. The desktop capability must stay declared. A new version asks for permission again.

## Not yet verified
Tested only against a simulated desktop in a Linux browser. Not run on Windows or against a real tablet.
