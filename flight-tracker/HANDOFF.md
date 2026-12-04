# Handoff: Fire tablet weather station and overhead flight wall

Owner: Charles Love (ShowTech). Repo goes under github.com/krabbzdev (private): `KrabbzDev-FireTablet-Weather`.
Status as of 2026-11-29: working on the tablet; last round of changes (below) not yet confirmed on the device.

## Goal
Turn an old Amazon Fire HD 10 (7th gen, model SL056ZE, Fire OS 5.7.1.0 = Android 5.1, locked bootloader) into an always-on kiosk: weather plus a live ADS-B plane map, with a big "overhead" card (Porch Radar / Flight Wall style) when a plane is within 2 miles of home.

## Setup (device side)
- ADB works (platform-tools on Charles's Windows PC, tablet shows as `G000N607907709L5`). `pm disable-user` / `pm hide` are blocked for Amazon apps, so debloat is incomplete (optional).
- Fully Kiosk Browser 1.59.2 installed (last Android 5 build, package `de.ozerov.fully`). Start URL: `file:///sdcard/flighttracker.html`.
- Deploy: `adb push "C:\Users\clove.local\Downloads\flighttracker.html" /sdcard/flighttracker.html`, then verify `adb shell ls -l /sdcard/flighttracker.html` (size ~50 KB, current time), then Fully > Load Start URL. If old content shows: Fully > Web Content Settings > clear cache.
- Not done yet: Fully Keep Screen On, Launch on Boot, Auto Reload on Idle (~600 s), Kiosk Mode + PIN + Accessibility service; check whether the JavaScript interface (needed for real brightness control) requires the PLUS license; timed outlet idea; OTA disable (decided, not executed).

## Architecture
One static file, `flighttracker.html`, no server and no build step. Everything is in one IIFE at the bottom.

HARD CONSTRAINT: the Android 5 WebView is old. Write ES5 only: no fetch, let/const, arrow functions, template literals, Math.log2, Path2D, CSS grid or CSS variables. Use XMLHttpRequest, canvas 2D and flexbox with -webkit- prefixes. Check with `node --check` after extracting the script, and grep for `=>|let |const |fetch(`.

### Data sources
| Data | Source |
| --- | --- |
| Weather | Open-Meteo (keyless): current + daily |
| Alerts | api.weather.gov `alerts/active?point=` |
| Aircraft | tar1090 `http://10.3.40.67:8080/data/aircraft.json` (home ADS-B reader, CORS `*`, LAN only) |
| Route + airline | api.adsbdb.com `/v0/callsign/{cs}` |
| Exact make/model | api.adsbdb.com `/v0/aircraft/{hex}` (manufacturer + type, e.g. Cessna 560XL) |
| Photo | api.planespotters.net `/pub/photos/reg/{reg}` (hex if no reg), maker filter; fallback Wikipedia stock photo of the model; credit shown |
| Map tiles | Esri World_Dark_Gray_Base |

Airport-Data.com (used by Porch Radar as a middle fallback) blocks file:// pages (no CORS), so it is not used. Planespotters is rate/UA sensitive; it returned 403 from the cloud sandbox but worked from the browser pane and the tablet.

### Config block (top of the script)
`LAT/LON/TZ` (weather, Clearwater), `ADSB_URL`, `HOME_LAT/HOME_LON` = Congo River Golf, 20060 US Hwy 19 N, Clearwater (27.9545, -82.7307), `OVERHEAD_RADIUS` = 2 (miles), `USE_MILES`, `RANGE_UNITS` = 25, `MAP_SPAN_NM` = 13 (map height; zoomed on Clearwater), `DIM_START` 21 / `DIM_END` 8 / `NIGHT_PCT` 10 / `DAY_PCT` 100.

### Behavior
- Planes refresh every 2 s, weather every 10 min, alerts every 5 min, overhead card redraw 400 ms.
- Distance and bearing are computed from HOME (`annotate()`), not from the antenna (`r_dst` is ignored).
- Normal view: left column (place, clock, temp, conditions, stats), full-height map (right), 5 daily cards (bottom: today + 4 days with high/low range bar and rain %). No hourly cards, no plane list.
- Map labels: callsign + tail number, tag line (airline from callsign prefix map, operator from feed, or "PRIVATE AIRCRAFT" for tail-number callsigns), type + altitude + speed (kt).
- Overhead view (`#right.ovr`): map hidden, card shows airline code tile, callsign flip tiles, operator, big route IATA codes, city names, trip-progress bar with miles to go and minutes, BRAND/TYPE/CODE row, tail number "flying as" line, photo on the right (hidden until found), and an ALT / SPEED / AGE band. HDG and DIST were removed by request.
- NWS alert bar (red) overlays the top when an alert is active.
- Night mode: if `fully.setScreenBrightness` exists (JS interface on) it sets the real backlight; otherwise a black overlay `#dimmer` fakes it.
- Gotcha already hit: the page has an existing `getJSON(url, cb(err,d))`; the photo/aircraft helper is named `xhrJSON(url, cb(d))`. Do not reuse names.

## Previewing without a tablet
Render headless Chrome at 1920x1200: `google-chrome --headless=new --no-sandbox --disable-gpu --hide-scrollbars --window-size=1920,1200 --virtual-time-budget=8000 --screenshot=out.png file:///path/preview.html`. `tools/preview-mock-example.html` is a preview build: it injects a fake `XMLHttpRequest` (sample weather, aircraft incl. ERU894/N894ER and an airliner, route, photo, adsbdb Cessna 560XL) before the main script. To make a preview, insert the mock script block before the real `<script>`. To see the calm view, set `OVERHEAD_RADIUS` tiny; to see the overhead view keep it at 2 with a mock plane about 1 mi from home; to see night mode set `DIM_START = 0, DIM_END = 24`.

## Open items
1. Create the private repo and push (the cloud session could not create repos; Charles creates it empty, then push `main`).
2. Confirm the newest build on the tablet: zoomed map, tail/airline labels, overhead card, 5-day cards, night mode.
3. Finish Fully kiosk setup (see Setup) and decide on PLUS license for real brightness control.
4. Optional ideas: plain-English category line ("single-engine piston trainer"), wider/shorter operator names, weather refresh via NWS station observations (KCLW/KPIE) for more accurate current conditions, proxy for Airport-Data photos, debloat via `pm uninstall -k --user 0`, tablet clock/timezone check.

## Related
- Charles's Porch Radar app (github.com/krabbzdev/KrabbzDev-PorchRadar) is the visual reference; `server.js` there shows its photo chain (Planespotters by reg, Airport-Data, Wikipedia stock).
- Org conventions (ShowTech): private repo per project, README says what it does / where it runs / how to start, no secrets in code (this project has none).
