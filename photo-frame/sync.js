#!/usr/bin/env node
// Downloads an iCloud Shared Album into memory (nothing is saved on this PC), zips it, and tells the tablet (Fully's Remote Admin, port 2323) to fetch the zip from this PC.
// Usage: node sync.js [shared-album-url-or-token] [--no-push]
// The album link is also read from album.txt (asked once, then saved) or the ALBUM env var. Needs Node 18+ (built-in fetch). No adb, no cloud.
// Uses Apple's undocumented shared-stream web API, so it can break if Apple changes it.
'use strict';
var fs = require('fs');
var path = require('path');
var os = require('os');
var http = require('http');

var MAX_SIDE = 4096;          // biggest derivative to use
var TABLET = process.env.TABLET_IP || '', DEST = 'photoframe'; // DEST is the folder on the tablet (/sdcard/photoframe)
var PW_FILE = process.env.FF_PW_FILE || path.join(os.homedir(), 'photoframe-tablet-passwords.json'); // saved by the app
// Which tablets get the photos: TABLET_IP, else frames.json next to this script (written by the app), else none.
function frames() {
  if (process.env.TABLET_IP) { return [{ ip: process.env.TABLET_IP, id: 'living' }]; }
  try {
    var list = JSON.parse(fs.readFileSync(path.join(__dirname, 'frames.json'), 'utf8').replace(/^\uFEFF/, ''));
    if (Array.isArray(list) && list.length) { return list; }
  } catch (e) { /* no list */ }
  return [];
}
var PW_ID = 'living';
// Dark hours and seconds per photo, from frame-settings.json next to this script (written by the app). Missing or odd = the page's defaults.
function frameSettings(dir) {
  var out = {};
  try {
    var s = JSON.parse(fs.readFileSync(path.join(dir || __dirname, 'frame-settings.json'), 'utf8').replace(/^\uFEFF/, ''));
    var ok = function (v, lo, hi) { return typeof v === 'number' && v % 1 === 0 && v >= lo && v <= hi; };
    if (ok(s.offStart, 0, 23) && ok(s.offEnd, 0, 23)) { out.offStart = s.offStart; out.offEnd = s.offEnd; }
    if (ok(s.seconds, 5, 3600)) { out.seconds = s.seconds; }
    if (ok(s.darkAgain, 10, 3600)) { out.darkAgain = s.darkAgain; }
    ['labels', 'timer', 'transitions'].forEach(function (k) { if (typeof s[k] === 'boolean') { out[k] = s[k]; } });
  } catch (e) { /* no file: defaults */ }
  return out;
}

// Download each photo; the ones that fail (Apple sometimes answers 401) get fresh links and another go, up to 3 rounds.
// want = [{ guid, checksum }]; returns { got: { guid: Buffer }, failed: [{ guid, why }] }.
// Lines starting with @progress are for the app's progress bar: percent, then what is happening.
function progress(pct, text) { console.log('@progress ' + Math.round(pct) + ' ' + text); }

// fetch that gives up after ms milliseconds. Without this a stalled connection waits forever: the nightly run sat at "Reading the album" until Windows killed it (code 267014).
function fetchT(url, opts, ms) {
  opts = Object.assign({}, opts || {}, { signal: AbortSignal.timeout(ms || 30000) });
  return fetch(url, opts).catch(function (e) {
    if (e && (e.name === 'TimeoutError' || e.name === 'AbortError')) { var t = new Error('no answer from ' + new URL(url).host + ' after ' + Math.round((ms || 30000) / 1000) + ' seconds'); t.cause = { code: 'ETIMEDOUT' }; throw t; }
    throw e;
  });
}

async function download(host, token, want, delayMs, onPhoto) {
  var got = {}, left = want, why = {};
  for (var round = 1; round <= 3 && left.length; round++) {
    if (round > 1) {
      console.log('Trying ' + left.length + ' photo(s) again with fresh links (round ' + round + ' of 3)');
      await new Promise(function (r) { setTimeout(r, (delayMs === undefined ? 5000 : delayMs) * (round - 1)); });
    }
    var urls;
    try { urls = await post(host, token, 'webasseturls', { photoGuids: left.map(function (w) { return w.guid; }) }); }
    catch (e) { if (round === 1) { throw e; } continue; }
    var items = urls.data.items || {}, locs = urls.data.locations || {}, again = [];
    for (var i = 0; i < left.length; i++) {
      var it = items[left[i].checksum];
      if (!it) { why[left[i].guid] = 'no link from Apple'; again.push(left[i]); continue; }
      try {
        var loc = locs[it.url_location];
        var r = await fetchT(loc.scheme + '://' + loc.hosts[0] + it.url_path, {}, 90000);
        if (!r.ok) { throw new Error('HTTP ' + r.status); }
        got[left[i].guid] = Buffer.from(await r.arrayBuffer());
        if (onPhoto) { onPhoto(Object.keys(got).length, want.length); }
      } catch (e) { why[left[i].guid] = e.message; again.push(left[i]); }
    }
    left = again;
  }
  return { got: got, failed: left.map(function (w) { return { guid: w.guid, why: why[w.guid] }; }) };
}
var B62 = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz';

function tokenOf(s) { var m = /#([^#\s]+)\s*$/.exec(s.trim()); return m ? m[1] : s.trim(); }
function b62(s) { var n = 0, i; for (i = 0; i < s.length; i++) { n = n * 62 + B62.indexOf(s.charAt(i)); } return n; }
function hostOf(token) {
  var part = token.charAt(0) === 'A' ? b62(token.charAt(1)) : b62(token.substr(1, 2));
  return 'p' + (part < 10 ? '0' + part : part) + '-sharedstreams.icloud.com';
}

async function post(host, token, endpoint, body) {
  for (var tries = 0; tries < 3; tries++) {
    var res = await fetchT('https://' + host + '/' + token + '/sharedstreams/' + endpoint,
      { method: 'POST', headers: { 'Content-Type': 'text/plain' }, body: JSON.stringify(body) }, 45000);
    if (res.status === 330) { // Apple says: use another host
      var j = await res.json(); host = j['X-Apple-MMe-Host']; continue;
    }
    if (!res.ok) { throw new Error(endpoint + ' failed: HTTP ' + res.status); }
    return { host: host, data: await res.json() };
  }
  throw new Error(endpoint + ': too many redirects');
}

// Pick the largest still-image derivative up to MAX_SIDE (or the smallest one if all are bigger).
function pick(photo) {
  if (photo.mediaAssetType === 'video') { return null; }
  var keys = Object.keys(photo.derivatives || {}).filter(function (k) { return /^\d+$/.test(k); })
    .map(Number).sort(function (a, b) { return a - b; });
  if (!keys.length) { return null; }
  var ok = keys.filter(function (k) { return k <= MAX_SIDE; });
  var k = String(ok.length ? ok[ok.length - 1] : keys[0]);
  return photo.derivatives[k].checksum;
}


// ---- Captions: place (from the photo's GPS), date taken, album caption ----
function gpsFromTiff(dv) {
  var le = dv.getUint16(0) === 0x4949, u16 = function (o) { return dv.getUint16(o, le); }, u32 = function (o) { return dv.getUint32(o, le); };
  var find = function (ifd, tag) { var n = u16(ifd); for (var k = 0; k < n; k++) { var e = ifd + 2 + k * 12; if (u16(e) === tag) { return e; } } return -1; };
  var gp = find(u32(4), 0x8825); // GPS IFD pointer
  if (gp < 0) { return null; }
  var g = u32(gp + 8), la = find(g, 2), lo = find(g, 4);
  if (la < 0 || lo < 0) { return null; }
  var rat = function (e) { var o = u32(e + 8); return [0, 1, 2].reduce(function (sum, k) { return sum + u32(o + k * 8) / u32(o + k * 8 + 4) / Math.pow(60, k); }, 0); };
  var ref = function (tag) { var e = find(g, tag); return e < 0 ? '' : String.fromCharCode(dv.getUint8(e + 8)); };
  var lat = rat(la) * (ref(1) === 'S' ? -1 : 1), lon = rat(lo) * (ref(3) === 'W' ? -1 : 1);
  return isFinite(lat) && isFinite(lon) && (lat || lon) ? { lat: lat, lon: lon } : null;
}
function parseGps(b) { // b = a JPEG (Buffer)
  try {
    if (b[0] !== 0xff || b[1] !== 0xd8) { return null; }
    for (var i = 2; i + 10 < b.length && b[i] === 0xff; i += 2 + ((b[i + 2] << 8) | b[i + 3])) {
      var len = (b[i + 2] << 8) | b[i + 3];
      if (b[i + 1] === 0xe1 && String.fromCharCode(b[i + 4], b[i + 5], b[i + 6], b[i + 7]) === 'Exif') {
        return gpsFromTiff(new DataView(b.buffer, b.byteOffset + i + 10, len - 8));
      }
    }
  } catch (e) { /* EXIF cut off or malformed: no location */ }
  return null;
}
// What each tablet already has, so photos are not downloaded and sent again. No photos are kept here, only their names.
// { photos: { guid: { k: checksum, p: place } }, tablets: { ip: [guid] } }
var SYNCED_FILE = path.join(__dirname, 'synced.json');
function readSynced(file) {
  try { var m = JSON.parse(fs.readFileSync(file || SYNCED_FILE, 'utf8')); if (m && m.photos && m.tablets) { return m; } } catch (e) { /* first run */ }
  return { photos: {}, tablets: {} };
}
// Which photos must be downloaded: any that some tablet lacks, or that changed in the album.
function missing(guids, wanted, synced, ips) {
  return guids.filter(function (g) {
    var known = synced.photos[g];
    if (!known || known.k !== wanted[g]) { return true; }
    return ips.some(function (ip) { return (synced.tablets[ip] || []).indexOf(g) < 0; });
  });
}
var PLACES_FILE = path.join(__dirname, 'places.json'), places = {}; try { places = JSON.parse(fs.readFileSync(PLACES_FILE, 'utf8')); } catch (e) { /* first run */ }
var lastLookup = 0;
async function placeName(gps) { // coordinates are rounded to ~1 km before they leave this PC; answers are remembered in places.json
  var key = gps.lat.toFixed(2) + ',' + gps.lon.toFixed(2);
  if (places[key] !== undefined) { return places[key]; }
  var wait = lastLookup + 1100 - Date.now(); if (wait > 0) { await new Promise(function (r) { setTimeout(r, wait); }); } // the place service allows 1 request a second
  lastLookup = Date.now();
  try {
    var res = await fetchT('https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=10&lat=' + gps.lat.toFixed(2) + '&lon=' + gps.lon.toFixed(2), { headers: { 'User-Agent': 'AlexaTabletManagement/1.0' } }, 15000);
    if (!res.ok) { return ''; } // not remembered: try again next time
    var a = (await res.json()).address || {};
    places[key] = [a.city || a.town || a.village || a.hamlet || a.county, a.country_code === 'us' ? a.state : a.country].filter(Boolean).join(', ');
    return places[key];
  } catch (e) { return ''; }
}

var CRC = []; (function () { for (var n = 0; n < 256; n++) { var c = n; for (var k = 0; k < 8; k++) { c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; } CRC[n] = c >>> 0; } })();
function crc32(b) { var c = 0xFFFFFFFF; for (var i = 0; i < b.length; i++) { c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); } return (c ^ 0xFFFFFFFF) >>> 0; }

// Minimal zip writer (no compression: JPEGs are already compressed). files = [{ name, data: Buffer }]
function zip(files) {
  var parts = [], central = [], off = 0;
  files.forEach(function (f) {
    var name = Buffer.from(f.name, 'utf8'), crc = crc32(f.data), h = Buffer.alloc(30);
    h.writeUInt32LE(0x04034b50, 0); h.writeUInt16LE(20, 4); h.writeUInt16LE(0x0800, 6); h.writeUInt16LE(0, 8); h.writeUInt16LE(0, 10); h.writeUInt16LE(0x21, 12);
    h.writeUInt32LE(crc, 14); h.writeUInt32LE(f.data.length, 18); h.writeUInt32LE(f.data.length, 22); h.writeUInt16LE(name.length, 26); h.writeUInt16LE(0, 28);
    var c = Buffer.alloc(46);
    c.writeUInt32LE(0x02014b50, 0); c.writeUInt16LE(20, 4); c.writeUInt16LE(20, 6); c.writeUInt16LE(0x0800, 8); c.writeUInt16LE(0, 10); c.writeUInt16LE(0, 12); c.writeUInt16LE(0x21, 14);
    c.writeUInt32LE(crc, 16); c.writeUInt32LE(f.data.length, 20); c.writeUInt32LE(f.data.length, 24); c.writeUInt16LE(name.length, 28); c.writeUInt32LE(off, 42);
    parts.push(h, name, f.data); central.push(c, name); off += 30 + name.length + f.data.length;
  });
  var cd = Buffer.concat(central), end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0); end.writeUInt16LE(files.length, 8); end.writeUInt16LE(files.length, 10); end.writeUInt32LE(cd.length, 12); end.writeUInt32LE(off, 16);
  return Buffer.concat(parts.concat([cd, end]));
}

function myIp() { // this PC's address on the tablet's network
  var all = [].concat.apply([], Object.keys(os.networkInterfaces()).map(function (k) { return os.networkInterfaces()[k]; })).filter(function (a) { return a.family === 'IPv4' && !a.internal; });
  var pre = TABLET.split('.').slice(0, 3).join('.') + '.', same = all.filter(function (a) { return a.address.indexOf(pre) === 0; })[0];
  return (same || all[0]).address;
}

// Serve the zip, ask the tablet to download and unpack it (trying the folder in the forms Fully accepts), wait until it has the whole file.
function push(zipBuf, to) { // to = { ip, id, dirs } to send somewhere other than the photo folder
  if (to) { TABLET = to.ip; PW_ID = to.id; }
  var pw; try { pw = JSON.parse(fs.readFileSync(PW_FILE, 'utf8'))[PW_ID]; } catch (e) { /* none */ }
  var q = pw ? 'password=' + encodeURIComponent(pw) + '&' : ''; // no saved password: the tablet has none set
  var DIRS = (to && to.dirs) || ['/sdcard/' + DEST, '/storage/emulated/0/' + DEST, DEST], fetched = false, srv;
  var sent = new Promise(function (ok) { srv = http.createServer(function (req, res) {
    res.writeHead(200, { 'Content-Type': 'application/zip', 'Content-Length': zipBuf.length });
    res.end(zipBuf, function () { fetched = true; ok(); });
  }); });
  var wait = function (ms) { return new Promise(function (r) { setTimeout(r, ms); }); };
  return new Promise(function (resolve, reject) {
    var timer = setTimeout(function () { srv.close(); reject(new Error('The tablet never downloaded the zip (is it on, and is Remote Administration on?)')); }, 300000);
    srv.listen(0, '0.0.0.0', async function () {
      var url = 'http://' + myIp() + ':' + srv.address().port + '/photoframe.zip', last = '', tried = [];
      try {
        for (var i = 0; i < DIRS.length; i++) {
          var r = await fetchT('http://' + TABLET + ':2323/loadZipFile?' + q + 'type=json&dir=' + encodeURIComponent(DIRS[i]) + '&url=' + encodeURIComponent(url), {}, 30000);
          last = (await r.text()).slice(0, 160);
          var accepted = r.ok && !/"status"\s*:\s*"Error"/i.test(last);
          // A folder the tablet turns down is normal (the next spelling is tried), so only the outcome is reported.
          if (accepted) { console.log('The tablet is fetching the files into ' + DIRS[i] + '.'); }
          else { tried.push('Folder "' + DIRS[i] + '": HTTP ' + r.status + ' ' + last); }
          if (accepted) {
            var patience; await Promise.race([sent, new Promise(function (r) { patience = setTimeout(r, 120000); })]); clearTimeout(patience); // or the script lingers
            await wait(3000); // let it finish unpacking
            clearTimeout(timer); srv.close();
            if (!fetched) { return reject(new Error('The tablet said OK but never downloaded the file.')); }
            return resolve(DIRS[i]);
          }
        }
        throw new Error('The tablet refused the files every way I tried:\n' + tried.join('\n') + '\nLook at the tablet screen: if it asks for permission to access files, tap Allow, then run this again.');
      } catch (e) { clearTimeout(timer); srv.close(); reject(e.cause ? new Error('Cannot reach the tablet at ' + TABLET + ': ' + e.message) : e); }
    });
  });
}

async function main() {
  var args = process.argv.slice(2), push_ = args.indexOf('--no-push') < 0;
  var input = args.filter(function (a) { return a.charAt(0) !== '-'; })[0] || process.env.ALBUM ||
    (fs.existsSync(path.join(__dirname, 'album.txt')) && fs.readFileSync(path.join(__dirname, 'album.txt'), 'utf8').split('\n')[0]);
  if (!input && process.stdin.isTTY) { // first run: ask once, remember it
    input = await new Promise(function (ok) { var rl = require('readline').createInterface({ input: process.stdin, output: process.stdout }); rl.question('Paste the iCloud shared album link: ', function (a) { rl.close(); ok(a.trim()); }); });
    if (input) { fs.writeFileSync(path.join(__dirname, 'album.txt'), input + '\n'); }
  }
  if (!input) { console.error('Give the shared album link: node sync.js <url>'); process.exit(1); }
  var token = tokenOf(input), host = hostOf(token);

  progress(2, 'Reading the album');
  var stream = await post(host, token, 'webstream', { streamCtag: null });
  host = stream.host;
  var photos = stream.data.photos || [], wanted = {}, guids = [];
  var meta = {};
  photos.forEach(function (p) { var c = pick(p); if (c) { wanted[p.photoGuid] = c; guids.push(p.photoGuid); meta[p.photoGuid] = { d: p.dateCreated || '', c: p.caption || '' }; } });
  if (!guids.length) { console.error('No photos found in that album.'); process.exit(1); }
  if (photos.length > guids.length) { console.log('The album has ' + photos.length + ' items. ' + (photos.length - guids.length) + ' are videos or have no picture to show, so ' + guids.length + ' photos are used.'); }

  var list = frames(), ips = list.map(function (t) { return t.ip; });
  if (push_ && !list.length) { console.error('No photo frame tablet is set up. Add one in the app and choose Shared iCloud Photo Frame.'); process.exit(1); }
  var synced = args.indexOf('--full') >= 0 || !push_ ? { photos: {}, tablets: {} } : readSynced();
  var need = missing(guids, wanted, synced, ips);
  if (need.length < guids.length) { console.log((guids.length - need.length) + ' photos are already on the tablet. ' + need.length + ' new to download.'); }
  var result = need.length ? await download(host, token, need.map(function (g) { return { guid: g, checksum: wanted[g] }; }), undefined,
    function (n, total) { progress(5 + 75 * n / total, 'Downloading ' + (total < guids.length ? 'new ' : '') + 'photo ' + n + ' of ' + total); }) : { got: {}, failed: [] };
  var files = [], names = []; // everything stays in memory: nothing is written to this PC
  for (var i = 0; i < guids.length; i++) {
    var data = result.got[guids[i]], kept = need.indexOf(guids[i]) < 0 ? synced.photos[guids[i]] : null;
    if (!data && !kept) { continue; }
    var name = guids[i].replace(/[^A-Za-z0-9-]/g, '') + '.jpg', m = meta[guids[i]], place;
    if (data) { var gps = parseGps(data); place = gps ? await placeName(gps) : ''; files.push({ name: name, data: data, guid: guids[i] }); synced.photos[guids[i]] = { k: wanted[guids[i]], p: place }; }
    else { place = kept.p || ''; }
    names.push({ u: name, d: m.d, c: m.c, p: place, g: guids[i] }); // u = file, d = date taken, c = caption, p = place
  }
  var onTablet = names.map(function (n) { return n.g; });
  names.forEach(function (n) { delete n.g; });
  result.failed.forEach(function (x) { console.error('skip ' + x.guid.replace(/[^A-Za-z0-9-]/g, '') + '.jpg: ' + x.why); });
  if (result.failed.length) { console.error(result.failed.length + ' of ' + guids.length + ' photo(s) still failed after 3 tries.'); }
  if (!names.length) { throw new Error('No photos could be downloaded; leaving the tablet as it is.'); }
  var photoFiles = files.slice();
  try { fs.writeFileSync(PLACES_FILE, JSON.stringify(places)); } catch (e) { /* cache only */ }
  files.push({ name: 'photos.js', data: Buffer.from('window.PHOTOS = ' + JSON.stringify(names) + ';\nwindow.SETTINGS = ' + JSON.stringify(frameSettings()) + ';\n') });
  files.push({ name: 'frame.html', data: fs.readFileSync(path.join(__dirname, 'worker', 'public', 'frame.html')) });
  var extras = files.slice(photoFiles.length);
  console.log(photoFiles.length + ' photos downloaded (in memory only), ' + names.length + ' in the slideshow');
  progress(82, 'Packing ' + photoFiles.length + ' photos');
  if (!push_) { return; }
  var failed = 0;
  for (var f = 0; f < list.length; f++) {
    TABLET = list[f].ip; PW_ID = list[f].id;
    try {
      progress(85 + 14 * f / list.length, 'Sending to tablet ' + (f + 1) + ' of ' + list.length);
      var has = synced.tablets[TABLET] || [];
      var send = photoFiles.filter(function (x) { return has.indexOf(x.guid) < 0 || need.indexOf(x.guid) >= 0; });   // only what this tablet lacks
      var where = await push(zip(send.concat(extras)));
      synced.tablets[TABLET] = onTablet;
      try { fs.writeFileSync(SYNCED_FILE, JSON.stringify(synced)); } catch (e) { /* next sync sends everything again */ }
      console.log('Done. ' + send.length + ' new photo(s) sent to ' + TABLET + ' in ' + where + '. It shows them within 10 minutes (or reload the start page).');
    } catch (e) { failed++; console.error(TABLET + ': ' + e.message); }
  }
  progress(100, 'Finished');
  if (failed) { throw new Error(failed + ' of ' + list.length + ' photo tablet(s) did not get the photos.'); }
}

// A failed run (network down, Apple or the tablet briefly away) is tried again after a pause, up to 3 times in all.
// Photos already sent are remembered in synced.json, so each try only does what is left.
async function withRetries(run, tries, pauseMs, say) {
  for (var attempt = 1; ; attempt++) {
    try { return await run(); }
    catch (e) {
      if (attempt >= tries) { throw e; }
      var wait = pauseMs * attempt;
      say('Attempt ' + attempt + ' of ' + tries + ' failed: ' + describe(e) + '. Trying again in ' + Math.round(wait / 1000) + ' seconds.');
      await new Promise(function (r) { setTimeout(r, wait); });
    }
  }
}
function describe(e) {
  var c = e.cause; // Node's fetch hides the real reason (DNS, TLS, proxy, firewall) in e.cause
  return e.message + (c ? ' (' + (c.code || c.message) + (c.hostname ? ' ' + c.hostname : '') + ')' : '');
}

if (require.main === module) {
  withRetries(main, process.argv.indexOf('--no-retry') >= 0 ? 1 : 3, 60000, function (m) { console.error(m); }).catch(function (e) {
    console.error(describe(e));
    process.exit(1);
  });
}
module.exports = { hostOf: hostOf, tokenOf: tokenOf, pick: pick, zip: zip, push: push, parseGps: parseGps, download: download, fetchT: fetchT, withRetries: withRetries, frameSettings: frameSettings, missing: missing, readSynced: readSynced };
