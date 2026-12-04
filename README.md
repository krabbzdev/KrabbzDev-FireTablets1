# KrabbzDev-FireTablets1

Two Amazon Fire wall tablets in one project: a photo frame and a plane tracker. Both go dark 9 PM to 8 AM, go dark again 1 minute after a touch in those hours, and the hours are set in the app (Settings > Screens).

Start with [HANDOFF.md](HANDOFF.md) (2026-12-04): current state, open items and how the owner wants to work.

## What is here
| Folder | What it does | Imported from |
|---|---|---|
| `photo-frame/` | iCloud shared album slideshow, nightly sync, installer, Tablet Control, paused Cloudflare Worker | `krabbzdev/KrabbzDev-PhotoFrame` @ a0ebd75 |
| `native-app/` | KrabbzDev-FireTabletMonitor, the Windows tray app (MSI under Releases) | new here |
| `manager-app/` | Earlier Claude desktop-app version. Retire once `native-app/` is proven | new here |
| `flight-tracker/` | Weather and live plane map kiosk. Leave it alone unless asked. | `krabbzdev/KrabbzDev-FireTabletProject1` @ d099218 |

The code was copied without its earlier git history, which stays in the two original repos.

## Where it runs
**Shared iCloud Photo Frame needs a helper app on a Windows PC to do the sync.** The tablet cannot fetch the album by itself. The helper is KrabbzDev-FireTabletMonitor: the PC must be on the same network as the tablet, switched on with someone signed in at 3 AM (or it runs when the PC is next on), and have Node.js.

**Flight and Weather Tracker requires a Raspberry Pi running as an ADS-B receiver** (tar1090 feed) on the same network as the tablet, or a free online ADS-B key (built 2026-12-04, not yet tried with a real key or on the tablet; see `flight-tracker/tracker-adsb.example.js`).

| Part | Runs on |
|---|---|
| Photo frame page | Living Room Fire HD 10 (2019, as the tablet reports; earlier notes said Fire Max 11) (10.3.40.146), Fully Kiosk, from `/sdcard/photoframe` |
| Nightly photo sync | Always-on Windows PC, `C:\PhotoFrameSync`, 3 AM |
| Plane tracker | Office Fire HD 10 (10.3.40.150), Fully Kiosk |

## Fully Cloud (optional, not used by this project)
Fully's own web console for managing tablets from outside the home. KrabbzDev-FireTabletMonitor does not need it: it talks to the tablets over the home network.

Setup, from [Fully's how-to](https://cloud.fully-kiosk.com/cloud/howTo):
1. On the tablet, in Fully Kiosk **Remote Administration**, turn on Remote Admin, set a password, and turn on **Remote Admin from Fully Cloud**.
2. Sign in to Fully Cloud, open **Devices**, choose **Add Devices**, and enter the Device ID (under Other Settings) and that password. Or use **Add Device to Fully Cloud** on the tablet.

Cost, from [Fully's docs](https://www.fully-kiosk.com/docs/en/management/fully-cloud-emm), read 2026-12-04:
- Basic features (device info, groups) need a Fully PLUS license on the tablet and no other fee.
- Remote control from anywhere, config push, alerts and the Cloud API are advanced: one free month per device, then a paid subscription (listed as up to 1.18 EUR per device per month).
- The docs say subscriptions are for commercial users only. Check that before relying on it for a home.

## Recommended wall mount (Fire HD 10)
[Fire HD 10 (Gen 9 / 2019) Tablet Wall Mount](https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount) on MakerWorld (3D print, CC BY-NC-SA 4.0).

It is made for the **9th gen (2019)** HD 10. The Office tablet is a **7th gen (2017)**: published body size is the same, but it charges by Micro USB instead of USB-C, so check the cable cut-out. Not test-printed. The Living Room tablet reports itself as the 2019 HD 10, the model this mount is made for.

## How to start
- **Manager app:** see [native-app/README.md](native-app/README.md).
- **After formatting a PC:** see [REBUILD.md](REBUILD.md).
- **Public version plans:** [ROADMAP-PUBLIC.md](ROADMAP-PUBLIC.md).
- **Photo frame:** on the always-on PC, run `INSTALL.bat` from the installer zip (see HANDOFF.md section 3 for what goes in it). By hand: `node sync.js`.
- **Plane tracker:** see [flight-tracker/README.md](flight-tracker/README.md).

## Watch out
- Do **not** run `photo-frame/1-deploy-worker.bat`. The Cloudflare Worker is paused on purpose.
- The folder READMEs predate this import. Where they disagree with HANDOFF.md, HANDOFF.md wins. Where they name the other repo, use the matching folder here.
- The two plane tracker pages differ. `photo-frame/worker/public/tracker.html` has the 9 PM to 8 AM dark hours built in; `flight-tracker/flighttracker.html` does not. Per HANDOFF.md the tablet runs a cached copy with those hours, so do not push the `flight-tracker/` file to it without merging first.
- `photo-frame/worker/test.mjs` uses a made-up album link here. The archived `KrabbzDev-PhotoFrame` repo still holds the real one (owner confirmed 2026-12-04): turn the album's Public Website off and on in iCloud to retire it, then paste the new link into the app.
- No secrets in this repo: no album link, tablet passwords or Worker key.
