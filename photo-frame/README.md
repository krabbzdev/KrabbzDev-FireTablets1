# KrabbzDev Photo Frame

An iCloud Shared Album photo frame for a Fire tablet (Living Room). Photos come from a small Cloudflare Worker; the tablet runs Fully Kiosk Browser. This is the Photo Frame project. The Flight tracker is a separate project (KrabbzDev-FireTabletProject1), but it shares this one Worker for its page and settings, so the Worker keeps its tracker routes (`/tracker`, the `tracker` settings, orders and check-in). Do not remove them.

## The pieces
| Piece | What it does |
|---|---|
| `worker/` | The Cloudflare Worker named `photoframe`. Reads the shared album, serves the slideshow page (`public/frame.html`), keeps the settings, and serves the Frame Manager page. It also serves the Flight tracker (`public/tracker.html`). |
| Living Room tablet | Fully Kiosk Browser. Its Start URL is the Worker link `https://photoframe.loves-domains.workers.dev/f/living-room/<code>`. Nothing is installed on the tablet. |
| Tablet Control | A small program on the PC (`tablet-control.js`) to manage the tablet over the network. |

## Scripts (double-click, in this order of use)
1. `1-deploy-worker.bat`: puts the latest Worker online. Needs Node and a Cloudflare login (done before).
2. `2-tablet-control.bat`: opens Tablet Control at http://localhost:8787. Type the tablet's Fully Remote Admin password once.
3. `3-find-tablets.bat`: scans 10.3.40.x for Fully tablets.
`adb.exe` is not needed for day-to-day use.

## Day to day
- **Change settings** (seconds per photo, dim hours, brightness, screen-off hours, label, message): Frame Manager (two cards: Living Room and Office Plane Tracker) at `https://photoframe.loves-domains.workers.dev/admin?k=<KEY>`. The tablet picks changes up within 20 minutes.
- **Buttons** on the same page (screen dark/wake, reload, clear cache, restart Fully, say something) reach the tablet within a minute.
- **Dark screen** uses Fully's screensaver (set to a black wallpaper, brightness 0), because a true screen off brings back the Fire tablet's lock screen. Needs Fully PLUS with the JavaScript Interface on.
- **Change the page code**: edit `worker/public/frame.html`, then run `1-deploy-worker.bat`. The tablet reloads at 4 AM or with Load Start URL.

## First-time setup (already done for the Living Room)
1. In Photos, share an album and turn on Public Website.
2. In `worker`: `npx wrangler login`, `npx wrangler secret put ALBUM` (the album link), `npx wrangler secret put KEY` (a long random string), then `1-deploy-worker.bat`.
3. In Fully: Start URL = the short link (the Photo Frame Manager shows it with a Copy button). Turn on Javascript Interface and Remote Administration.

## Secrets and privacy
The album link and KEY are Worker secrets, never in this repo. Anyone with the Worker address and the KEY can see the album's photo links, and the short link in Fully is derived from the KEY. Changing the KEY changes the short link. The `/place` lookup sends photo locations (rounded to about 1 km) to OpenStreetMap's Nominatim.

## Tests
`node worker/test.mjs` (mocked Apple API and fake storage, no network).

## Limits
iCloud has no public API; the Worker uses Apple's undocumented shared-album web endpoints, which Apple can change. Shared albums only; videos are skipped.

## Running without the Worker (no Cloudflare)
`4-sync-photos-now.bat` downloads the iCloud album into memory (nothing is saved on the PC), zips it and tells the Living Room tablet (Fully Remote Administration) to fetch the zip from this PC and unpack it to `/sdcard/photoframe`. `5-schedule-photo-sync.bat` repeats that nightly at 3 AM. The tablet's Start URL is then `file:///sdcard/photoframe/frame.html`, which goes dark 9 PM to 8 AM by itself. The PC only needs to be on during the sync.
