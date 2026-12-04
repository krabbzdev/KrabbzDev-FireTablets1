# Shared iCloud Photo Frame

A slideshow of an iCloud shared album for an Amazon Fire tablet on the wall, with a place, date and caption on each photo.

- `worker/public/frame.html`: the slideshow page. It runs from a folder on the tablet (`/sdcard/photoframe`), inside Fully Kiosk Browser.
- `sync.js`: copies the album to the tablet. It downloads only photos the tablet does not have yet, holds them in memory, and has the tablet fetch them. No photos are stored on the PC.
- `send-tracker.js`: puts a page and its settings on a tablet without a full photo sync.

## Where it runs
`sync.js` runs on a Windows PC on the same network as the tablet, on the schedule you choose in KrabbzDev-FireTabletMonitor. The app installs these files, runs them and shows the result, so you do not need to run anything by hand.

## How to start
Use the app: add the tablet as a **Shared iCloud Photo Frame**, paste your album's public link, set up the sync, and press **Sync now**. See the [main README](../README.md).

By hand, for testing: `node sync.js <album link>` with a `frames.json` next to it listing your tablet, or `node sync.test.js` to run the tests.
