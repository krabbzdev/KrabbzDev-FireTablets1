// Run: node worker/test.mjs   (mocks Apple's API; no network, no real album)
import assert from 'node:assert';
import worker, { hostOf, tokenOf, parseGps, cleanSettings, frameCode } from './index.js';

const album = 'https://www.icloud.com/sharedalbum/#B0FAKEFAKEFAKEFAKE';
assert.equal(tokenOf(album), 'B0FAKEFAKEFAKEFAKE');
assert.equal(hostOf(tokenOf(album)), 'p15-sharedstreams.icloud.com');


// Synthetic JPEG whose EXIF says 27 57' 16.2" N, 82 43' 50.4" W (27.9545, -82.7307)
function jpegWithGps() {
  const t = Buffer.alloc(128), w16 = (o, v) => t.writeUInt16BE(v, o), w32 = (o, v) => t.writeUInt32BE(v, o);
  t.write('MM', 0); w16(2, 0x2a); w32(4, 8);
  w16(8, 1); w16(10, 0x8825); w16(12, 4); w32(14, 1); w32(18, 26); // IFD0: GPS pointer
  w16(26, 4);
  const entry = (o, tag, type, count) => { w16(o, tag); w16(o + 2, type); w32(o + 4, count); };
  entry(28, 1, 2, 2); t.write('N', 36);
  entry(40, 2, 5, 3); w32(48, 80);
  entry(52, 3, 2, 2); t.write('W', 60);
  entry(64, 4, 5, 3); w32(72, 104);
  [[27, 1], [57, 1], [162, 10], [82, 1], [43, 1], [504, 10]].forEach(([n, d], k) => { w32(80 + k * 8, n); w32(84 + k * 8, d); });
  const head = Buffer.from([0xff, 0xd8, 0xff, 0xe1, 0, 0]); head.writeUInt16BE(2 + 6 + t.length, 4);
  return new Uint8Array(Buffer.concat([head, Buffer.from('Exif\0\0'), t, Buffer.from([0xff, 0xd9])]));
}
const gps = parseGps(jpegWithGps());
assert.ok(Math.abs(gps.lat - 27.9545) < 1e-4 && Math.abs(gps.lon + 82.7307) < 1e-4);
assert.equal(parseGps(new Uint8Array([0xff, 0xd8, 0xff, 0xd9])), null); // JPEG without EXIF

const calls = [];
globalThis.fetch = async (u, init) => {
  calls.push(u);
  const ok = (o) => new Response(JSON.stringify(o), { status: 200 });
  if (u.includes('icloud-content.com')) { return new Response(jpegWithGps()); }
  if (u.includes('nominatim')) { assert.ok(u.includes('lat=27.95') && u.includes('lon=-82.73')); return ok({ address: { city: 'Clearwater', state: 'Florida', country_code: 'us' } }); }
  if (u.endsWith('/webstream')) {
    return ok({ photos: [
      { photoGuid: 'g1', dateCreated: '2026-11-28T14:03:00Z', caption: 'Beach day', derivatives: { 5000: { checksum: 'big' }, 3000: { checksum: 'c1' }, 342: { checksum: 'small' } } },
      { photoGuid: 'g2', mediaAssetType: 'video', derivatives: { '720p': { checksum: 'v' } } },
      { photoGuid: 'g3', derivatives: { 1024: { checksum: 'c3' } } }] });
  }
  assert.deepEqual(JSON.parse(init.body).photoGuids, ['g1', 'g3']); // video skipped
  return ok({ items: { c1: { url_location: 'cdn', url_path: '/a.jpg' }, c3: { url_location: 'cdn', url_path: '/c.jpg' } },
    locations: { cdn: { scheme: 'https', hosts: ['cdn.example.com'] } } });
};

const env = { KEY: 'secret', ALBUM: album };
const ctx = { waitUntil() {} };
let r = await worker.fetch(new Request('https://w.example/photos.json?k=wrong'), env, ctx);
assert.equal(r.status, 404);
r = await worker.fetch(new Request('https://w.example/photos.json?k=secret'), env, ctx);
assert.equal(r.status, 200);
assert.equal(r.headers.get('access-control-allow-origin'), '*');
assert.equal(r.headers.get('cache-control'), 'no-store');
assert.deepEqual(await r.json(), { photos: [
  { u: 'https://cdn.example.com/a.jpg', d: '2026-11-28T14:03:00Z', c: 'Beach day' },
  { u: 'https://cdn.example.com/c.jpg', d: '', c: '' }], settings: {} });
r = await worker.fetch(new Request('https://w.example/place?k=secret&u=' + encodeURIComponent('https://cvws.icloud-content.com/B/abc/x.jpg')), env, ctx);
assert.deepEqual(await r.json(), { place: 'Clearwater, Florida' });
r = await worker.fetch(new Request('https://w.example/place?k=secret&u=' + encodeURIComponent('https://evil.example/x.jpg')), env, ctx);
assert.equal(r.status, 400); // only Apple hosts are fetched
r = await worker.fetch(new Request('https://w.example/place?k=wrong&u=x'), env, ctx);
assert.equal(r.status, 404);

// Remote settings: clamping, per-tablet override of "all", key check, no KV = no settings
assert.deepEqual(cleanSettings({ seconds: '99999', dimStart: '20', dayPct: '', nightPct: 0, showLabel: false, message: '  hi  ', evil: 1 }),
  { seconds: 600, dimStart: 20, nightPct: 1, showLabel: false, message: 'hi' });
const kv = new Map();
env.SETTINGS = { get: async (k) => kv.get(k) ?? null, put: async (k, v) => { kv.set(k, v); } };
const post = (q, o) => worker.fetch(new Request('https://w.example/settings?k=secret' + q, { method: 'POST', body: JSON.stringify(o) }), env, ctx);
assert.deepEqual(await (await post('', { seconds: 20, dayPct: 70 })).json(), { seconds: 20, dayPct: 70 });
await post('&id=kitchen', { seconds: 45 });
r = await worker.fetch(new Request('https://w.example/photos.json?k=secret&id=kitchen'), env, ctx);
assert.deepEqual((await r.json()).settings, { seconds: 45, dayPct: 70 });
r = await worker.fetch(new Request('https://w.example/photos.json?k=secret&id=den'), env, ctx);
assert.deepEqual((await r.json()).settings, { seconds: 20, dayPct: 70 });
r = await worker.fetch(new Request('https://w.example/settings?k=wrong', { method: 'POST', body: '{}' }), env, ctx);
assert.equal(r.status, 404);
r = await worker.fetch(new Request('https://w.example/admin?k=secret'), env, ctx);
assert.ok((await r.text()).includes('Frame Manager') && r.headers.get('content-type').startsWith('text/html'));
// /frame: served from the assets binding, behind the key check; unknown paths are 404
env.ASSETS = { fetch: async (rq) => (new URL(rq.url).pathname === '/frame.html' ? new Response('<html>frame</html>') : new Response('no', { status: 404 })) };
r = await worker.fetch(new Request('https://w.example/frame?k=secret&id=x'), env, ctx);
assert.equal(await r.text(), '<html>frame</html>');
assert.ok(r.headers.get('content-type').startsWith('text/html') && r.headers.get('cache-control') === 'no-store');
assert.equal((await worker.fetch(new Request('https://w.example/frame?k=wrong'), env, ctx)).status, 404);
r = await worker.fetch(new Request('https://w.example/tracker?k=secret'), env, ctx);
assert.equal(r.headers.get('access-control-allow-origin'), '*'); assert.equal(r.headers.get('cache-control'), 'no-store');
assert.equal((await worker.fetch(new Request('https://w.example/tracker?k=wrong'), env, ctx)).status, 404);
assert.equal((await worker.fetch(new Request('https://w.example/config.js?k=secret'), env, ctx)).status, 404);
// short link: right code serves the page with the feed injected; wrong code or other tablet name = 404
env.ASSETS = { fetch: async () => new Response('<head><!--FEED--></head>') };
const code = await frameCode('secret', 'living-room');
r = await worker.fetch(new Request(`https://w.example/f/living-room/${code}`), env, ctx);
assert.equal(await r.text(), '<head><script>window.FEED="https://w.example/photos.json?k=secret&id=living-room";</script></head>');
assert.equal((await worker.fetch(new Request(`https://w.example/f/office/${code}`), env, ctx)).status, 404);
assert.equal((await worker.fetch(new Request('https://w.example/f/living-room/0000000000'), env, ctx)).status, 404);
r = await worker.fetch(new Request('https://w.example/settings?k=secret&id=living-room'), env, ctx);
assert.equal((await r.json()).link, `https://w.example/f/living-room/${code}`);
assert.equal((await (await worker.fetch(new Request('https://w.example/settings?k=secret'), env, ctx)).json()).link, undefined);
// orders: set, read back, unknown rejected, key checked, CORS open
r = await worker.fetch(new Request('https://w.example/cmd?k=secret&id=living-room', { method: 'POST', body: JSON.stringify({ a: 'screenOff' }) }), env, ctx);
let cmd = await r.json(); assert.equal(cmd.a, 'screenOff'); assert.ok(cmd.n > 0); assert.equal(r.headers.get('access-control-allow-origin'), '*');
assert.deepEqual((await (await worker.fetch(new Request('https://w.example/cmd?k=secret&id=living-room'), env, ctx)).json()).a, 'screenOff');
assert.deepEqual(await (await worker.fetch(new Request('https://w.example/cmd?k=secret&id=tracker'), env, ctx)).json(), {});
assert.equal((await worker.fetch(new Request('https://w.example/cmd?k=secret&id=tracker', { method: 'POST', body: JSON.stringify({ a: 'rm -rf' }) }), env, ctx)).status, 400);
assert.equal((await worker.fetch(new Request('https://w.example/cmd?k=wrong&id=tracker'), env, ctx)).status, 404);
r = await worker.fetch(new Request('https://w.example/cmd?k=secret&id=tracker', { method: 'POST', body: JSON.stringify({ a: 'speak', t: '  Dinner is ready  ' }) }), env, ctx);
assert.deepEqual([(await r.json()).t], ['Dinner is ready']);
assert.equal((await worker.fetch(new Request('https://w.example/cmd?k=secret&id=tracker', { method: 'POST', body: JSON.stringify({ a: 'speak', t: ' ' }) }), env, ctx)).status, 400);
r = await worker.fetch(new Request('https://w.example/status?k=secret&id=tracker', { method: 'POST', body: JSON.stringify({ battery: '81', wifi: -52, ip: '10.3.40.150<script>' }) }), env, ctx);
let st = await r.json(); assert.deepEqual([st.battery, st.wifi, st.ip], [81, -52, '10.3.40.150']); assert.ok(st.at > 0);
assert.deepEqual(await (await worker.fetch(new Request('https://w.example/status?k=secret&id=other'), env, ctx)).json(), {});
// plane tracker: name "tracker", radius/range clamped, miles=false kept, readable cross-origin, no photo-frame link
await post('&id=tracker', { radius: '99', range: '25', miles: false, dimStart: '22' });
r = await worker.fetch(new Request('https://w.example/settings?k=secret&id=tracker'), env, ctx);
assert.deepEqual(await r.json(), { radius: 10, range: 25, miles: false, dimStart: 22 });
assert.equal(r.headers.get('access-control-allow-origin'), '*');
await post('&id=tracker', { offStart: '23', offEnd: '99' });
assert.deepEqual(await (await worker.fetch(new Request('https://w.example/settings?k=secret&id=tracker'), env, ctx)).json(), { offStart: 23, offEnd: 23 });
delete env.SETTINGS;
r = await worker.fetch(new Request('https://w.example/photos.json?k=secret'), env, ctx);
assert.deepEqual((await r.json()).settings, {});
console.log('worker OK');
