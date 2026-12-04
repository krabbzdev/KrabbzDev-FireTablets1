# KrabbzDev-FireTabletMonitor

**Turn old Amazon Fire tablets into wall displays, and run them from one Windows app.**

Hang a Fire tablet on the wall and it becomes a photo frame that shows your iCloud shared album, or a live flight and weather board. KrabbzDev-FireTabletMonitor sits in the Windows tray, keeps the photos fresh, turns the screens off at night, and tells you when something stops working.

[![Buy me a coffee](https://img.shields.io/badge/Buy%20me%20a%20coffee-FFDD00?style=for-the-badge&logo=buymeacoffee&logoColor=black)](https://buymeacoffee.com/krabbzdev)

![Overview: a tile for each tablet and the photo sync state](docs/images/overview.png)

*Screenshots show demo tablets.*

## What you can do with it

| Tablet Option | What the tablet shows | What it needs |
|---|---|---|
| **Shared iCloud Photo Frame** | A slideshow of an iCloud shared album, with place, date and caption on each photo | This app on a Windows PC, to copy the album to the tablet |
| **Flight and Weather Tracker** | Weather, a live map of planes nearby, and a big card when one flies overhead | A Raspberry Pi ADS-B receiver on your network, or an online plane data service |
| **Other** | Any page you already run in Fully Kiosk | Nothing extra |

More Tablet Options can be added over time.

## What the app does

- **Watches every tablet.** Online or offline, battery, what is on screen, and the type of tablet.
- **Controls them.** Screen dark, wake, reload, screenshot, restart, and every Fully Kiosk setting.
- **Syncs the photos.** Only new photos are downloaded and sent. On a schedule you choose (every 4 hours by default, or once a day), with a progress bar and a tray warning if a sync fails or stops running.
- **Turns screens off at night.** Off at 9 PM, on at 8 AM by default. Touch a dark screen and it goes dark again after a minute.
- **Lives in the tray.** Right-click for each tablet's state, Sync now, all screens dark or awake, and updates.
- **Updates itself** from this project's Releases.

### A page for each tablet

A photo frame's page holds its controls, the photo sync, the sync schedule and the slideshow options (seconds per photo, descriptions, countdown timer, transitions).

![A photo frame's page with the sync progress bar](docs/images/photo-frame.png)

A tracker's page sets the location, where the plane data comes from, and what the screen shows (weather panel, forecast, airport markers, plane cards and the big overhead card, and what is on them). Every tablet page has a live preview of the tablet's screen.

![A flight tracker's page](docs/images/tracker.png)

### Screen hours

![Settings: screen hours](docs/images/settings-screens.png)

## What you need

- An Amazon Fire tablet. Tested on a Fire HD 10 (2017) and a Fire HD 10 (2019).
- [Fully Kiosk Browser](https://www.fully-kiosk.com/) on the tablet, with a PLUS license (a one-time purchase per tablet). The app talks to Fully's Remote Administration.
- A Windows 10 or 11 PC on the same network as the tablets.
- For the photo frame: [Node.js](https://nodejs.org/) on that PC (the app can install it) and an iCloud shared album with **Public Website** turned on.
- For the flight tracker: a source of plane data. Pick it on the tracker's page in the app:

  | Plane data from | Key | Refresh | Notes |
  |---|---|---|---|
  | Your own Raspberry Pi ADS-B receiver (tar1090) | none | every 2 seconds | Best picture. Works without the internet |
  | [adsb.fi](https://adsb.fi/) | none | every 10 seconds | Personal, non-commercial use |
  | [FlyItaly ADSB](https://flyitalyadsb.com/) | free key | every 10 seconds | Key goes in `tracker-adsb.js` on the tablet |
  | [OpenSky Network](https://opensky-network.org/) | none | every 4 minutes | Its free allowance is small, so planes jump rather than glide |

  The three online choices are new and have had little testing on real tablets.

## Install

1. Open [Releases](../../releases/latest) and download the `.msi`.
2. Run it. It installs for your Windows user only and needs no administrator rights.
3. The app starts in the tray. Double-click the tablet-on-fire icon to open it.

The installer is not code-signed, so Windows may show a warning the first time.

## First setup

1. **On each tablet,** open Fully Kiosk settings > **Remote Administration**, turn it on and set a password.
2. **In the app,** the setup wizard opens the first time: it finds the tablet on your network, asks for a name and its Tablet Option, and logs in. **Add tablet** runs it again for the next one.
3. Use **Rename** on a tablet's page if you want a different name. Press **Log in** and type that Remote Admin password. It is kept on your PC only.
4. **Photo frame:** on its page press **iCloud album link** and paste the album's public link, then **More > Set up nightly sync**, then **Sync now**.
5. **Flight tracker:** on its page fill in **Location** (search for your town for the weather, and your address for the map centre), pick where the plane data comes from, then press **Update this tablet**.
6. **Settings > Screens:** choose the off and on hours, then **Save and send to tablets**.

Only one PC should run the photo sync. It has to be switched on, with you signed in, at the scheduled time; if it was off, the sync runs when it is next on.

## Give each tablet a fixed address

The app finds each tablet by its network address (its IP address). Routers hand these out for a while and can give a tablet a different one later, for example after a power cut. When that happens the tablet shows as **Offline** in the app even though it is working.

The fix is to make the address permanent, once:

1. Open your router's settings page or app and find the list of connected devices.
2. Find the tablet and choose the option usually called **DHCP reservation**, **static lease**, **fixed IP** or **always use this address**.
3. Save. The tablet now keeps the same address for good.

This is often called giving the device a *static IP*. Doing it on the router is easier and safer than typing a fixed address into the tablet itself.

## Looking after the tablet's battery

A wall tablet is plugged in all day, and a battery held at 100% for months wears out early and can swell. A few habits help:

- **Use a low-power charger.** A small 5 W charger keeps the battery cooler than a fast charger.
- **Put the charger on a smart plug.** Let the tablet run down and charge it in a band, for example on below 30% and off above 80%, instead of holding it full. The app shows each tablet's battery level; switching the plug is done by your smart home system.
- **Keep the screen off when nobody is looking.** Use the screen hours in the app. Fully Kiosk can also wake the screen on motion, using the tablet's camera.

## Optional: Fire Toolbox

[Fire Toolbox](https://liliputing.com/hack-your-amazon-fire-tablet-with-fire-toolbox-v10/) is a separate, third-party Windows tool that can remove lock-screen ads and Amazon apps and change the launcher on Fire tablets. This project does not need it and is not connected to it. It can make a wall tablet tidier, but it changes the tablet's software, so read its notes for your model first and use it at your own risk.

## Optional: Fully Cloud

Fully's own web console for managing tablets from outside your home. This app does not need it; it talks to the tablets over your own network. See [Fully's how-to](https://cloud.fully-kiosk.com/cloud/howTo). Basic features need only the PLUS license; remote control from anywhere is a paid subscription after a free month.

## Wall mount

For the Fire HD 10 (2019), this [3D-printable wall mount](https://makerworld.com/en/models/684985-fire-hd-10-gen-9-2019-tablet-wall-mount) on MakerWorld works well as a starting point. The 2017 model has the same body size but a Micro USB port, so check the cable cut-out.

## Where things are kept on your PC

| Place | Holds |
|---|---|
| `%APPDATA%\FireTabletManager\` | Your tablet list and settings |
| `%USERPROFILE%\photoframe-tablet-passwords.json` | The tablets' Remote Admin passwords |
| `C:\PhotoFrameSync\` | The sync script and your album link |

**Backup and restore:** Settings > General has **Back up now** and **Restore**. A backup is one file with your tablets, settings, tablet passwords and album link. The app also saves one automatically each month in `%APPDATA%\FireTabletManager\backups\` and keeps the newest 12. Keep backup files private.

None of these are in this repo. No photos are stored on the PC: the sync passes them straight to the tablet.

## What is in this repo

| Folder | What it is |
|---|---|
| `native-app/` | The Windows app (C#) and its installer. [More detail](native-app/README.md) |
| `photo-frame/` | The photo frame page and the sync script |
| `flight-tracker/` | The flight and weather page. [More detail](flight-tracker/README.md) |

GitHub builds the installer on every change (`.github/workflows/build.yml`). To build on a Windows PC: `native-app\build.ps1 -Version 1.0.0` (needs WiX 3.14).

Also here: [REBUILD.md](REBUILD.md), for after you reinstall or replace a PC.

## Good to know

- The tracker starts out showing the City of Tampa, Florida. Set your own town and address on the tracker's page in the app (**Location**), then press **Update this tablet**.
- The online plane data choices are new and have had little testing on real tablets.

## License

[Beer-Ware](LICENSE): use it, change it and share it however you like, as long as you keep the license notice and credit KrabbzDev. If you think it's worth it, you can buy me a beer.

## Support

Found a problem or have an idea? [Open an issue](../../issues/new). If the app saves you some time, you can [buy me a coffee](https://buymeacoffee.com/krabbzdev).
