// Preview-only fake XMLHttpRequest. Injected in place of <!--MOCK--> by tools/make-preview.sh.
// URL hash switches: #calm (no plane overhead), #night (force dim), #alert (show NWS bar).
(function () {
  var h = location.hash, calm = h.indexOf('calm') > -1;
  window.WX_OVERRIDE = {};
  if (h.indexOf('night') > -1) { window.WX_OVERRIDE.DIM_START = 0; window.WX_OVERRIDE.DIM_END = 24; }
  var HL = 27.9545, HO = -82.7307, now = new Date();
  function day(i) { var d = new Date(now.getTime() + i * 86400000); return d.getFullYear() + '-' + ('0' + (d.getMonth() + 1)).slice(-2) + '-' + ('0' + d.getDate()).slice(-2); }
  var svg = 'data:image/svg+xml,' + encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="800" height="1000"><rect width="800" height="1000" fill="#2b6cb0"/><rect y="600" width="800" height="400" fill="#4a5568"/><text x="400" y="500" font-size="60" fill="#fff" text-anchor="middle">SAMPLE PHOTO</text></svg>');
  var data = [
    [/open-meteo/, function () {
      return { current: { temperature_2m: 78.4, apparent_temperature: 82, relative_humidity_2m: 71, weather_code: 2, wind_speed_10m: 9, wind_direction_10m: 120, surface_pressure: 1015 },
        daily: { time: [0, 1, 2, 3, 4].map(day), weather_code: [2, 61, 95, 1, 0], temperature_2m_max: [82, 80, 79, 83, 85], temperature_2m_min: [68, 69, 70, 66, 64],
          uv_index_max: [8, 7, 4, 8, 9], precipitation_probability_max: [20, 70, 85, 10, 0], sunrise: [day(0) + 'T07:01', 0, 0, 0, 0], sunset: [day(0) + 'T17:38', 0, 0, 0, 0] } };
    }],
    [/api\.weather\.gov/, function () { return { features: h.indexOf('alert') > -1 ? [{ properties: { headline: 'Tornado Watch issued until 8:00 PM EST by NWS Tampa Bay' } }] : [] }; }],
    [/aircraft\.json/, function () {
      var la = calm ? 0.05 : 0.01, lo = calm ? 0.05 : 0.01;
      return { now: now.getTime() / 1000, aircraft: [
        { hex: 'a0b1c2', flight: 'ERU894  ', r: 'N894ER', t: 'C56X', alt_baro: 3200, gs: 215, track: 80, lat: HL + la, lon: HO + lo, seen: 0.4 },
        { hex: 'a1d2e3', flight: 'AAL1234 ', r: 'N845NN', t: 'B738', alt_baro: 12000, gs: 320, track: 200, lat: HL + 0.09, lon: HO - 0.1, seen: 1.1 },
        { hex: 'a3f4a5', flight: 'N172SP  ', r: 'N172SP', t: 'C172', alt_baro: 2500, gs: 105, track: 310, lat: HL - 0.05, lon: HO + 0.05, seen: 0.7 }] };
    }],
    [/callsign\/ERU894/, function () { return { response: { flightroute: { airline: { name: 'Execujet', iata: null, icao: 'ERU' },
      origin: { iata_code: 'OPF', municipality: 'Miami', latitude: 25.907, longitude: -80.2784 }, destination: { iata_code: 'PIE', municipality: 'St. Petersburg', latitude: 27.9102, longitude: -82.6874 } } } }; }],
    [/callsign\/AAL1234/, function () { return { response: { flightroute: { airline: { name: 'American Airlines', iata: 'AA', icao: 'AAL' },
      origin: { iata_code: 'DFW', municipality: 'Dallas', latitude: 32.8998, longitude: -97.0403 }, destination: { iata_code: 'TPA', municipality: 'Tampa', latitude: 27.9755, longitude: -82.5332 } } } }; }],
    [/adsbdb\.com\/v0\/aircraft\/a0b1c2/, function () { return { response: { aircraft: { manufacturer: 'Cessna', type: '560XL Citation Excel', icao_type: 'C56X', registration: 'N894ER' } } }; }],
    [/adsbdb\.com\/v0\/aircraft\//, function () { return { response: { aircraft: { manufacturer: 'Boeing', type: '737-800', icao_type: 'B738', registration: 'N845NN' } } }; }],
    [/planespotters/, function () { return { photos: [{ thumbnail_large: { src: svg }, photographer: 'Sample Photographer' }] }; }]
  ];
  function Fake() { this.readyState = 0; this.status = 0; this.responseText = ''; }
  Fake.prototype.open = function (m, u) { this.u = u; };
  Fake.prototype.send = function () {
    var self = this, r = null, i;
    for (i = 0; i < data.length; i++) { if (data[i][0].test(self.u)) { r = data[i][1](); break; } }
    setTimeout(function () {
      self.status = r ? 200 : 404; self.responseText = r ? JSON.stringify(r) : ''; self.readyState = 4;
      if (self.onreadystatechange) { self.onreadystatechange(); }
    }, 20);
  };
  window.XMLHttpRequest = Fake;
}());
