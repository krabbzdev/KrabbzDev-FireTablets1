# Fire Tablet Manager (Windows)

A tray app for the Fire tablets, built like BusyLightz: C#, no installs needed to run it, MSI installer built by GitHub.

## What it does
- Each tablet: status, screenshot, screen dark/wake, reload, restart kiosk, and full Fully Kiosk admin.
- Add, edit, remove and scan for tablets (port 2323).
- **Tablet Options** per tablet: Shared iCloud Photo Frame, Flight and Weather Tracker, Other. The list is `TabletOption.All` in `src/Core.cs`.
- Watches the nightly photo sync: tray light, and a pop-up when it fails, is off, or has not run for 26 hours.
- Sync now, iCloud shared album link, set up or turn off the 3 AM job, install Node.js.

## Where it runs
**Shared iCloud Photo Frame needs a helper app on a Windows PC to do the sync.** The tablet cannot fetch the album by itself. The helper is Fire Tablet Manager: the PC must be on the same network as the tablet, switched on with someone signed in at 3 AM (or it runs when the PC is next on), and have Node.js.

**Flight and Weather Tracker requires a Raspberry Pi running as an ADS-B receiver** (tar1090 feed) on the same network as the tablet. Online ADS-B instead of a Pi is not built or tested.

A Windows PC on the same network as the tablets. Installs for one user, no admin rights (setting up the nightly job asks once).

## How to start
Download `FireTabletManager-<version>.msi` from the repo's **Releases** page and run it. It starts in the tray at sign-in. The installer is not code-signed, so Windows may warn.

## Files on the PC
| File | Holds |
|---|---|
| `%APPDATA%\FireTabletManager\tablets.json` | your tablet list |
| `%USERPROFILE%\photoframe-tablet-passwords.json` | Remote Admin passwords (plain text, never in git) |
| `C:\PhotoFrameSync\` | `sync.js`, `album.txt` (the album link, never in git), `frames.json` |

Uninstalling the app leaves these and the nightly job in place. Use **Turn off nightly sync** first if you want it gone.

## Building
GitHub builds on every push that touches the app (`.github/workflows/build.yml`). On a Windows PC: `.\build.ps1 -Version 1.0.0` (needs WiX 3.14). No auto-update.
