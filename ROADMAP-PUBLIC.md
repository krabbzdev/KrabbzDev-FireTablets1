# Public version (planned, not started)

Goal (owner, 2026-12-04): a public product with **Tablet Options**, a list that can grow. The first two:
1. **Shared iCloud Photo Frame**
2. **Flight and Weather Tracker**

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
