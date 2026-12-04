# After formatting or replacing a PC

## Reinstall (the sync PC)
1. Sign in to GitHub as krabbzdev, open this repo's **Releases**, download the newest `.msi` and run it.
2. In the app: **Install Node.js** (if asked).
3. **iCloud album link**: in Apple Photos, open the shared album and copy its public link.
4. **Set up nightly sync** (approve the Windows prompt).
5. **Sync now** to test.
6. If a tablet has a Remote Admin password: open **Admin** and save it.
7. Tablets other than Living Room and Office: **Scan for tablets** and add them again.

## What is and is not in git
| Item | In git? | If the PC is wiped |
|---|---|---|
| All app, sync and tracker code, docs, installers | Yes (installers under Releases) | Nothing lost once pushed |
| iCloud album link | No, on purpose | Copy it again from Apple Photos |
| Tablet Remote Admin passwords | No, on purpose | Type them again |
| Added or renamed tablets | No | Scan and add again |
| Nightly job, firewall rule, Node.js | No | Step 2 and 4 above |
| Place-name cache, sync log | No | Rebuilt by the next sync |
| Cloudflare Worker `KEY` and `ALBUM` secrets | No, they live in Cloudflare | Only matter if the Worker is revived |
| `tracker-config.js` (holds the Worker key) | No | Only needed to reinstall the tracker loader |
| Local `git stash` in the old flight tracker clone | No | Lost if that clone is on the wiped machine |
| Earlier git history | In the two old repos only | Keep them (archive, do not delete) |

This list covers this project only. Check other projects and personal files separately.

## If a tablet itself is reset
- **Photo frame:** turn on Fully Remote Administration and the JavaScript interface, Sync now, then set the Start URL to `file:///sdcard/photoframe/frame.html` in Admin.
- **Plane tracker:** its page is a copy saved on the tablet, and the Cloudflare Worker is paused. Copying `photo-frame/worker/public/tracker.html` (the version with dark hours) to `/sdcard/flighttracker.html` with adb should restore it. Not tested.

## Also re-enter after a reinstall
- The update key (Settings > General): make a new fine-grained GitHub token, this repo only, Contents: read-only.
- Settings choices come back only if `%APPDATA%\FireTabletManager\settings.json` was kept; otherwise set screen hours again and press Save.
