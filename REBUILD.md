# After reinstalling or replacing a PC

## The quick way: restore a backup
1. Download the newest `.msi` from this repo's **Releases** and run it.
2. In the app, open **Settings > General > Restore** and choose your backup file.
3. On the PC that runs the photo sync: open the photo frame's page, choose **More > Set up nightly sync** and approve the Windows prompt, then press **Sync now**.

The app saves a backup once a month in `%APPDATA%\FireTabletManager\backups\`. That folder is lost if the disk is wiped, so use **Back up now** now and then and keep the file somewhere else. Backup files hold your tablet passwords and album link: keep them private.

## Without a backup
1. Install the app. The setup wizard opens: add each tablet again and type its Remote Admin password.
2. Photo frame: paste the iCloud album's public link, **Set up nightly sync**, **Sync now**.
3. Flight tracker: set **Location** and where the plane data comes from, then **Update this tablet**.
4. **Settings > Screens**: choose the hours, then **Save and send to tablets**.

## What lives where
| Item | In this repo? | If the PC is wiped |
|---|---|---|
| The app, the pages, the sync script, installers (under Releases) | Yes | Nothing lost |
| Your tablets, settings, tablet passwords, album link | No, on your PC only | Restore a backup, or enter them again |
| The sync job, firewall rule, Node.js | No | Set up nightly sync again |

## If a tablet itself is reset
Install Fully Kiosk Browser, turn on Remote Administration and set a password, then:
- **Photo frame:** press **Sync now**, then set the Start URL to `file:///sdcard/photoframe/frame.html` in **Admin**.
- **Flight tracker:** press **Update this tablet**, then set the Start URL to `file:///sdcard/flighttracker.html` in **Admin**.
