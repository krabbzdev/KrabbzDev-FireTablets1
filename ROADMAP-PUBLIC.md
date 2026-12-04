# Public version (planned, not started)

Goal (owner, 2026-12-04): a public product with **Tablet Options**, a list that can grow. The first two:
1. **Shared iCloud Photo Frame** (needs a helper app on a Windows PC, see below)
2. **Flight and Weather Tracker** (needs a Raspberry Pi, see below)

## iCloud needs a Windows helper
**Shared iCloud Photo Frame needs a helper app on a Windows PC to do the sync.** The tablet cannot fetch the album by itself. The helper is Fire Tablet Manager: the PC must be on the same network as the tablet, switched on with someone signed in at 3 AM (or it runs when the PC is next on), and have Node.js. Say this up front in the public README and setup guide.

## Flight tracker needs a Raspberry Pi
**Flight and Weather Tracker requires a Raspberry Pi running as an ADS-B receiver** (tar1090 feed) on the same network as the tablet. Online ADS-B instead of a Pi is not built or tested. The page reads the Pi's `aircraft.json` every 2 seconds. Say this up front in the public README and setup guide.

**Could it use online ADS-B instead?** Possibly, with a code change. Web search on 2026-12-04, third-party pages, nothing tried:
- adsb.fi: free, no key, personal non-commercial use, 1 request per second ([source](https://github.com/cpaczek/skylight)).
- adsb.lol: free, no key today; one report says about 500 requests a day per address ([source](https://argosatlas.com/en/blog/airplanes-live/)). Too few for frequent refresh.
- airplanes.live: reported feeder-only since August 2026 (same source).
- ADS-B Exchange: paid.

Before building it: read each provider's own terms, and test that the old Android 5 tablet can call it from a `file://` page.

## Wall mount (recommended)
Link to the [MakerWorld model](https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount); do not bundle its files (CC BY-NC-SA 4.0 is non-commercial). Fit notes are in the main README.

## Fully Cloud
Optional for users who want control away from home; terms and cost are in the main README. The app does not use it or its API.

## Do not make this repo public
Its files and history hold home network addresses, the home map location, a Windows user name, and a Cloudflare Worker short link derived from its key. Start a **new public repo with clean history**.

## Needed first
- No built-in tablet addresses: scan or add.
- Tracker settings (location, ADS-B address, radius, dark hours) chosen by the user, not written into the page.
- Photo page settings (dark hours, seconds per photo) chosen by the user.
- Remove the Cloudflare Worker and its tracker routes.
- Check the terms of the data sources the pages call (Apple's undocumented album endpoints, Nominatim, map tiles, aircraft and photo services) before sharing.
- License, privacy note, setup guide for Fully Kiosk (PLUS features).
- Code signing is optional; without it Windows warns on install.

## Open decision
One app with all Tablet Options (recommended), or separate downloads.
