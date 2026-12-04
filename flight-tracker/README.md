# Flight and Weather Tracker

One page, `flighttracker.html`, for an Amazon Fire tablet on the wall: the time, current weather and a 5-day forecast, weather alerts, a live map of planes nearby, and a big card when one flies overhead. It is written for old tablets too (it runs on Fire OS 5, Android 5.1).

## Where it runs
On the tablet, inside Fully Kiosk Browser, from a file on the tablet (Start URL `file:///sdcard/flighttracker.html`). The app puts it there: open the tablet's page in KrabbzDev-FireTabletMonitor and press **Update this tablet**.

## How to set it up
Everything is chosen on the tablet's page in the app:

- **Location:** your city or town for the weather, and your address for the map centre. Until you choose, it shows the City of Tampa, Florida.
- **Plane data from:** your own Raspberry Pi ADS-B receiver (tar1090), or an online service: adsb.fi, FlyItaly ADSB (free key in `tracker-adsb.js`, see `tracker-adsb.example.js`) or OpenSky.
- **What to show:** the weather panel, forecast, overhead card, distance rings, airport markers and what is on each plane card and the big overhead card.
- **Screen hours:** Settings > Screens in the app.

`photo-frame/worker/public/tracker.html` is the copy the installer ships; keep the two files the same.

## Credits
Weather: Open-Meteo and the US National Weather Service. Airports: OurAirports (public domain). Map tiles: Esri. Routes: adsbdb. Plane data: your receiver or the service you choose.
