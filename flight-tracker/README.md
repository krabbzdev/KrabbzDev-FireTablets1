# KrabbzDev's FireTabletProject1

An always-on kiosk for an old Amazon Fire HD 10 (7th gen, Fire OS 5.7.1.0 / Android 5.1): weather, a live ADS-B plane map, and a big "overhead" flight card when a plane is within 2 miles of home.

## What it does
One static file, `flighttracker.html` (no server, no build step). It shows current weather and a 5-day forecast, NWS alerts, a live plane map from a home tar1090 feed, and a full-screen card (route, airline, aircraft type, photo) for planes overhead. Dims at night.

## Where it runs
**Flight and Weather Tracker requires a Raspberry Pi running as an ADS-B receiver** (tar1090 feed) on the same network as the tablet, or a free online ADS-B key (built 2026-12-04, not yet tried with a real key or on the tablet; see `flight-tracker/tracker-adsb.example.js`). See [online ADS-B notes](../ROADMAP-PUBLIC.md#flight-tracker-needs-a-raspberry-pi).

On the Fire tablet, inside Fully Kiosk Browser (start URL `file:///sdcard/flighttracker.html`). It needs the home network to reach the ADS-B feed.

## Recommended wall mount
[Fire HD 10 (Gen 9 / 2019) Tablet Wall Mount](https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount) on MakerWorld (3D print, CC BY-NC-SA 4.0).

It is made for the **9th gen (2019)** HD 10. The Office tablet is a **7th gen (2017)**: published body size is the same, but it charges by Micro USB instead of USB-C, so check the cable cut-out. Not test-printed. It does not fit the Fire Max 11.

## How to start
1. `adb push flighttracker.html /sdcard/flighttracker.html`
2. `adb shell ls -l /sdcard/flighttracker.html` (about 50 KB, current time)
3. In Fully Kiosk: Load Start URL (clear cache if old content shows)

Full details, constraints (ES5 only), config, and open items are in [HANDOFF.md](HANDOFF.md).

## Status
`flighttracker.html` is in this repo (uploaded build, confirmed as the newest on 2026-11-29). `tools/mock.js` and `tools/make-preview.sh` build a preview with sample data (`sh tools/make-preview.sh`, then open `tools/preview.html` with `#calm`, `#night` or `#alert` on the end). The original `tools/preview-mock-example.html` was not available and is replaced by these.

## Second tablet: Fire Max 11 (model KFMAWI, Fire OS 8 / Android 9)
Set up on 2026-11-29 as an iCloud photo frame (see the KrabbzDev-PhotoFrame repo).
- **ADB:** Developer Options > ADB Debugging on, USB in File transfer mode, tap Allow on the "Allow USB debugging?" prompt. `adb devices` shows `unauthorized` until you allow it. Run adb from the platform-tools folder.
- **Fully Kiosk:** use the current APK from fully-kiosk.com (1.59.2 was only for the Android 5 tablet). Install with `adb install`.
- **Debloat:** `tools/debloat.bat` (dry run by default; `apply` to remove). It uninstalls for the current user with `pm uninstall -k --user 0`, and falls back to `pm disable-user` for protected apps. On this tablet most apps were removed or disabled. `com.amazon.csapp` (Help) and `com.amazon.kindle.kso` (lock-screen offers) are protected and stay. Bring an app back with `adb shell pm install-existing --user 0 <package>`.
- **Ads:** the lock-screen ads come from `kindle.kso`. The only reliable removal is Amazon's paid "remove Special Offers" option on the account. Not done.
- **Not blocked:** system updates (decision pending).
- **Fully PLUS** (one-time license) is needed for real screen on/off and brightness control from a page.

## Remote settings (optional)
Dim hours, brightness, overhead radius, count range and miles/nm can be changed from the Cloudflare admin page (tablet name `tracker`, see KrabbzDev-PhotoFrame). The tablet needs `tracker-config.js` next to `flighttracker.html` (`adb push tracker-config.js /sdcard/tracker-config.js`; git-ignored because it holds the Worker key). Without it, the values at the top of `flighttracker.html` are used.

## Starter page (no more file copies for page changes)
`loader.html` is a tiny page. Save it on the tablet as `/sdcard/flighttracker.html` (Start URL stays `file:///sdcard/flighttracker.html`). It reads `tracker-config.js`, fetches the real page from the Worker (`/tracker?k=...`), and keeps a copy for when the Wi-Fi or Worker is down. It runs from `file://`, so the local ADS-B reader still works. The real page is `flighttracker.html` in this repo; the Worker serves a copy of it from `KrabbzDev-PhotoFrame/worker/public/tracker.html`, so after editing `flighttracker.html` copy it there and run `1-deploy-worker.bat`. The page reloads itself at 4 AM to pick up a new copy (or use Load Start URL).
