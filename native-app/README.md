# Alexa Tablet Management (Windows)

A tray app for the Fire tablets, built like BusyLightz: C#, no installs needed to run it, MSI installer built by GitHub.

## What it does
- Each tablet: status, screenshot, screen dark/wake, reload, restart kiosk, and full Fully Kiosk admin.
- Add, edit, remove and scan for tablets (port 2323).
- **Tablet Options** per tablet: Shared iCloud Photo Frame, Flight and Weather Tracker, Other. The list is `TabletOption.All` in `src/Core.cs`.
- Watches the nightly photo sync: tray light, and a pop-up when it fails, is off, or has not run for 26 hours.
- Sync now, iCloud shared album link (short and long styles), sync schedule editor (time and days, Settings > Photo Frame), set up or turn off the job, install Node.js. Skipped photos are retried up to 3 times.
- **Log in** on a tablet card: type the tablet's Fully Remote Admin password once; it is checked and kept on this PC. **More > Open the tablet's own admin page** opens Fully's web admin (port 2323).
- The card shows the **type of tablet** (for example Fire Max 11) once the tablet answers.
- **Settings** (also in the tray menu): appearance, start with Windows, notifications, updates, screen hours, seconds per photo, send the tracker page to its tablet.
- **Screen hours** (Settings > Screens): off at, on at, and how soon the screen goes off again after a touch (default 9 PM, 8 AM, 1 minute). Photo frame: press Sync now, then Reload page. Tracker: Settings > Flight Tracker > Send to tablet.
- **Updates:** checks this repo's Releases, verifies the download against GitHub's SHA-256 and installs it quietly. **Update now** does it on request. The repo is public, so this needs no key. If it is ever made private again it needs an update key: a fine-grained GitHub token for this repo only, Contents: read-only, pasted in Settings > General. It is stored encrypted for this Windows user (`%APPDATA%\FireTabletManager\update-key.bin`) and sent only to api.github.com.
- Tray icon: a tablet on fire, with a dot when something needs attention. Right-click menu: each tablet with its state, Sync now, all screens dark or wake, Settings, Update now, What's new, Send feedback, version.
- Buy me a coffee: https://buymeacoffee.com/krabbzdev

## Layout
One window with a sidebar: **Overview** (a tile per tablet and the sync state), a page per tablet, and **Settings** (General, Screens, About).
- Settings and pop-up windows share one look: sections, one choice to a row. Admin has two tabs, Controls and All settings. The building blocks are in `src/Controls.cs`.
- Each tablet's page and its Overview tile show battery, screen and free storage (from Fully Kiosk).
- A photo frame's page holds the photo sync (with a progress bar), the sync schedule and the slideshow options: seconds per photo, and switches for descriptions, the countdown timer and transitions.
- A tracker's page holds **Update this tablet**.
- **Update this tablet** and **Save and send to tablets** put the page and settings on the tablets and reload them in seconds, without a full photo sync. **Sync now** also reloads the photo frames when it finishes.

## Where it runs
**Shared iCloud Photo Frame needs a helper app on a Windows PC to do the sync.** The tablet cannot fetch the album by itself. The helper is Alexa Tablet Management: the PC must be on the same network as the tablet, switched on with someone signed in at 3 AM (or it runs when the PC is next on), and have Node.js.

**Flight and Weather Tracker requires a Raspberry Pi running as an ADS-B receiver** (tar1090 feed) on the same network as the tablet, or a free online ADS-B key (built 2026-12-04, not yet tried with a real key or on the tablet; see `flight-tracker/tracker-adsb.example.js`).

A Windows PC on the same network as the tablets. Installs for one user, no admin rights (setting up the nightly job asks once).

## How to start
Download `AlexaTabletManagement-<version>.msi` from the repo's **Releases** page and run it. It starts in the tray at sign-in. The installer is not code-signed, so Windows may warn.

## Files on the PC
| File | Holds |
|---|---|
| `%APPDATA%\FireTabletManager\tablets.json` | your tablet list |
| `%USERPROFILE%\photoframe-tablet-passwords.json` | Remote Admin passwords (plain text, never in git) |
| `%APPDATA%\FireTabletManager\settings.json` | Settings choices |
| `C:\PhotoFrameSync\` | `sync.js`, `album.txt` (the album link, never in git), `frames.json` |

Uninstalling the app leaves these and the nightly job in place. Use **Turn off nightly sync** first if you want it gone.

## Building
GitHub builds on every push that touches the app (`.github/workflows/build.yml`). On a Windows PC: `.\build.ps1 -Version 1.0.0` (needs WiX 3.14).

The app was called KrabbzDev-FireTabletMonitor until 1.0.28. The install folder, program file (`FireTabletManager.exe`), data folder and Windows entries keep the old internal name on purpose, so an upgrade keeps your settings, the saved update key, the nightly job and start with Windows, and the old version can still restart the app after it updates.
