# KrabbzDev-FlightFrame1 — handoff (2026-12-04)

## 0. Update, 2026-12-04 (later the same day). Read this first; it overrides what follows where they differ
- This repo, `krabbzdev/KrabbzDev-FireTablets1` (private), replaces `KrabbzDev-PhotoFrame` and `KrabbzDev-FireTabletProject1`. The old two are to be archived, not deleted (not yet done).
- **New:** `native-app/`, a Windows tray app with MSI installer built by GitHub (owner chose "like BusyLightz"). See its README.
- `manager-app/`: a Claude desktop-app artifact built first. It needs the owner's Claude account, so it is being replaced.
- `sync.js` can now send to several photo tablets (`frames.json`, written by the app). Without that file it behaves as before.
- `photo-frame/worker/test.mjs` uses a fake album link here. The old repo still holds the original one; the owner has not said whether it is real.
- The two tracker pages differ: only `photo-frame/worker/public/tracker.html` has the 9 PM to 8 AM dark hours.
- Not verified: the app on the owner's PC, against real tablets, and its nightly-job setup (needs an administrator prompt).
- **Later still, 2026-12-04:** app renamed **KrabbzDev-FireTabletMonitor** (install and data folders keep `FireTabletManager`). Added: modern look with icons, Log in button, tablet type on cards, Settings window, tray menu, auto-update with Update now, screen hours in the app, dark again 1 minute after a touch (both pages, three fallbacks), photo retry, online ADS-B option, coffee link. Old repos are archived. The album link in the old repo is real; owner advised to turn the album's Public Website off and on. Owner ran 1.0.4 on a PC: sync worked, Living Room online, Office needed its password. Touch test failed on 1.0.4 pages; the rewrite is not yet confirmed on the tablets.
- **1.0.7:** sidebar layout (Overview, a page per tablet, Settings in the same window), sync progress bar, switches for descriptions/timer/transitions, quick send of page and settings (`send-tracker.js frame`, file `frame-settings.js` on the tablet). Owner confirmed on 1.0.6: both tablets Online after Log in, Sync now worked (222 photos). The app reports the Living Room tablet as a **Fire HD 10 (2019)**, not a Fire Max 11 as section 1 says.
- Next: [ROADMAP-PUBLIC.md](ROADMAP-PUBLIC.md). Reinstall guide: [REBUILD.md](REBUILD.md).

Everything needed to continue this project on another system. No secrets are in this file. Where a secret lives is stated; the value is not.

## 1. What this is

Two wall tablets managed from the owner's Windows PCs:

| Tablet | Role | Model / OS | Address | Browser |
|---|---|---|---|---|
| **Living Room** | Photo frame | Fire Max 11, Fire OS 9 (Android 9) | 10.3.40.146 | Fully Kiosk 1.59.2 PLUS |
| **Office** | Plane (flight) tracker | Fire HD 10 (KFSUWI), static IP | 10.3.40.150 | Fully Kiosk |

Both go dark 9 PM to 8 AM.

## 2. Current state (what works now)

- **Cloudflare is out of the loop.** The Worker `photoframe` is *paused* (workers.dev route off in the dashboard; returns 404 / error 1042). It was draining free-tier KV credits (about 2,880 writes/day against 1,000 free, from 60-second polling). `worker/wrangler.toml` has `workers_dev = false` so a redeploy will not turn it back on. **Do not run `1-deploy-worker.bat`** — it did that once by accident.
- **Living Room runs entirely from files on the tablet** at `/sdcard/photoframe`. Fully Start URL: `file:///sdcard/photoframe/frame.html`. About 222 photos.
- **Nightly sync, no server, no photos kept on any PC.** `sync.js` runs at 3 AM from the always-on Windows PC (user folder `kathy.local1`, on 10.3.40.x). It pulls the iCloud shared album into memory, builds a zip, serves it once from a temporary HTTP server, and tells the tablet to fetch it via Fully's `loadZipFile`. The tablet reloads its page at 4 AM and shows the new set.
- **Why that PC:** the Mac mini (ShowTech-Clove-Dev1, 10.3.4.9) can reach iCloud but **cannot reach 10.3.40.x**, so it cannot push to the tablets.
- **Flight tracker:** unchanged and "leave it alone" per the owner. It runs from a cached copy of its page (loader page stores the tracker in localStorage), with its 9 PM–8 AM dark schedule baked in.

### Features on the Living Room page (`worker/public/frame.html`)
- Random transition per photo (fade, slides, zooms, wipe, spin; never repeats the last one).
- Countdown pill, lower right, showing seconds until the next photo. (The owner wanted a countdown, not a clock.)
- Place / date / caption labels per photo. Place from EXIF GPS via Nominatim reverse lookup (cached in `places.json`), date from the album, caption from the album.
- 30 s per photo by default. Reload at 4 AM.
- Off hours baked in for the file:// copy: `offStart 21`, `offEnd 8`, using Fully's screensaver (black wallpaper, brightness 0).
- **Newest change (2026-12-03/04):** if the screen is touched during off hours, it goes dark again within 10 seconds. In `applyDim()`: when off, `screenIsOff` is true and `fully.isInScreensaver()` is false, call `startScreensaver()` again. Committed as `8726d7d`. **Not yet confirmed on the tablet.** If Fully 1.59.2 does not support `isInScreensaver`, the touch will still keep it on and a different method is needed (for example the Fully event `onScreensaverStop` bound with `fully.bind`).

## 3. Where things are

**Repo:** `github.com/krabbzdev/KrabbzDev-PhotoFrame` (private). Local copy on the Mac mini: `/System/Volumes/Data/showtech/KrabbzDev1/KrabbzDev-PhotoFrame/`. Push using the krabbzdev token supplied per command (never stored in a file or committed). Commits end with `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>`.

| Path | Purpose |
|---|---|
| `sync.js` | Nightly sync (iCloud album → zip → tablet). Exports `hostOf, tokenOf, pick, zip, push, parseGps`. |
| `worker/public/frame.html` | Living Room page (the file copied to the tablet inside the zip). |
| `worker/public/tracker.html`, `worker/index.js`, `worker/wrangler.toml` | Old Cloudflare Worker and tracker page. Worker is paused. |
| `installer/setup.ps1`, `INSTALL.bat`, `READ-ME.txt` | One-click installer for the always-on PC (**added to the repo in this handoff**; previously only inside the zip). |
| `4-sync-photos-now.bat` | Runs `node sync.js` once. |
| `5-schedule-photo-sync.bat` + `schedule-photo-sync.ps1` | Registers the 3 AM scheduled task. |
| `2-tablet-control.bat`, `tablet-control.html/.js`, `3-find-tablets.bat`, `find-tablets.ps1` | Tablet Control tool (reload page, etc.) and tablet finder. |
| `README.md` | Includes the "Running without the Worker" section. |
| `.gitignore` | Ignores `album.txt`, `places.json`, `config.js`, `photos/`, `photoframe-tablet-passwords.json`. |

**Other repo (untouched):** `krabbzdev/KrabbzDev-FireTabletProject1` — the Flight tracker (`flighttracker.html`, `loader.html`). `stash@{0}` there is an abandoned local rework; do not pop it unless asked.

**Secrets (values deliberately not recorded):**
- **iCloud shared album link:** in `album.txt` next to `sync.js` on the always-on PC (`C:\PhotoFrameSync\album.txt`), and in the installer zip. Also the Worker secret `ALBUM`. If needed again, ask the owner to paste it. About 222 photos.
- **Tablet Remote Admin password (Living Room):** in `%USERPROFILE%\photoframe-tablet-passwords.json` on the PC, as `{"living": "..."}`. The installer prompts for it if the file is missing. Never entered by Claude.
- **Worker `KEY` secret** and KV namespace `SETTINGS`: Cloudflare dashboard. Only matters if the Worker is ever revived.

**Always-on PC (installed state):**
- Folder `C:\PhotoFrameSync`.
- Scheduled task `PhotoFrameSync`, daily 3 AM, `StartWhenAvailable`, runs only while a user is logged in.
- Firewall rule `PhotoFrameSync` (node.exe inbound, LocalSubnet) so the tablet can fetch the zip unattended.
- Node installed via `winget install -e --id OpenJS.NodeJS.LTS` if missing.

**Delivered zip (the owner's working copy):** `PhotoFrameSyncInstaller.zip` — latest build with the album link baked in. Rebuild from `installer/` plus `sync.js`, `worker/public/frame.html` and `album.txt`:
```
installer/INSTALL.bat, setup.ps1, READ-ME.txt
sync.js
album.txt                      (from the owner; not in git)
worker/public/frame.html
```
Windows batch files need CRLF line endings.

## 4. Fully Kiosk Remote Admin facts that bit us

- REST on port 2323, path style: `http://<tablet>:2323/loadZipFile?password=...&type=json&dir=...&url=...` (same shape for `/deleteFolder`, etc.).
- `loadZipFile?url=&dir=` downloads and unzips; the URL must be HTTP and reachable by the tablet. There is **no file-upload command**.
- `dir=photoframe` fails with `{"status":"Error","statustext":"Output folder is not writable"}`. **`dir=/sdcard/photoframe` works.** HTTP 200 does not mean success; read the JSON status. `push()` tries `photoframe`, `/sdcard/photoframe`, `/storage/emulated/0/photoframe` and fails loudly if none works.
- `/deleteFolder` was not the cause and was removed.
- Setting brightness while the screensaver runs wakes it; the page avoids that (`lastPct`).

## 5. Limits and known gaps

- Apple shared albums max 5,000 items. The sync zip has no zip64: practical ceiling about 4 GB / ~1,500 photos at ≤4096 px. The whole album is held in RAM during a sync. Lower the picked size if the album passes ~1,000.
- **5 photos were skipped once with HTTP 401** (expired Apple links). Each sync re-downloads everything, and a later test had no 401s. A retry-on-401 was offered but **not built**.
- A touch wake after 9 PM: fix shipped, unverified (see above).
- Tablet reliability at 8 AM without Cloudflare (both tablets waking): not yet observed.

## 6. Open items and unverified

1. Confirm on the Living Room: labels, countdown, transitions look right; the 5 skipped photos arrived; touch-after-9 PM goes dark again.
2. Confirm the latest `INSTALL.bat` run on the always-on PC ended with "All done. Photos sync every night at 3 AM from this PC."
3. The **first PC** still has an older `PhotoFrameSync` scheduled job. Remove with:
   `powershell -Command "Unregister-ScheduledTask -TaskName PhotoFrameSync -Confirm:$false"` (owner was given this; not confirmed done).
4. Morning check: zero Cloudflare usage; both tablets awake at 8 AM.
5. Optional, only if asked: retry-on-401; update Fully (1.59.2, needs owner OK); set a Remote Admin password on the Office tablet.

## 7. How the owner wants to work (preferences)

- Deliver changes as **one zip or file** via SendUserFile. No `update.bat`, no token handoff, no stream of separate files. The owner has said repeatedly that re-transferring files is painful; send a single consolidated package.
- Say plainly what was and was not verified. Do not claim a feature is in a file without checking (an earlier "No, sync.js doesn't have the timer" answer wrongly confused sync.js with frame.html; the installer carries both).
- Do not make the owner touch the tablets. Do not restructure the Flight tracker.
- No photos stored on any PC. PC reliance only for the nightly sync, only on the always-on PC.
- Never paste, log or commit the album link, passwords or the Worker key. Claude never enters passwords.
- Confirm before anything that changes a client system or sends outside the company. End each reply with any still-open questions (org rule).
- Org context: ShowTech Solutions (Tampa). This is a personal side project; org rules on secrets (Azure Key Vault `charlesdevs001.vault.azure.net` for secrets in business apps), private repos, and README-per-repo still apply.

## 8. Quick commands

Run once, by hand, on the always-on PC (no scheduling):
```
cd C:\PhotoFrameSync
node sync.js
```
Reinstall everything: unzip `PhotoFrameSyncInstaller.zip`, run `INSTALL.bat`, then in Tablet Control click **Reload start page** for the Living Room.

Local check of the page syntax on any machine: `node -e "require('./sync.js')"` (loads the exports without running a sync).
