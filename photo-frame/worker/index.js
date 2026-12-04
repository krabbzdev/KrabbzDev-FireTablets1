// Cloudflare Worker: turns an iCloud Shared Album into a JSON list of photo URLs for frame.html.
// GET /photos.json?k=KEY[&id=tablet]  ->  { photos: [{u, d, c}], settings: {...} }   (also /f/<name>/<code>, /frame, /place, /settings, /admin)
// Secrets: ALBUM (shared album link) and KEY (random string). Uses Apple's undocumented shared-stream API.
const MAX_SIDE = 4096; // biggest photo size to use (Apple offers a few sizes; this takes the largest up to here)
const B62 = '0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz';

export function tokenOf(s) { const m = /#([^#\s]+)\s*$/.exec(s.trim()); return m ? m[1] : s.trim(); }
const b62 = (s) => [...s].reduce((n, c) => n * 62 + B62.indexOf(c), 0);
export function hostOf(token) {
  const part = token[0] === 'A' ? b62(token[1]) : b62(token.substr(1, 2));
  return 'p' + String(part).padStart(2, '0') + '-sharedstreams.icloud.com';
}

async function post(host, token, endpoint, body) {
  for (let tries = 0; tries < 3; tries++) {
    const res = await fetch(`https://${host}/${token}/sharedstreams/${endpoint}`,
      { method: 'POST', headers: { 'Content-Type': 'text/plain' }, body: JSON.stringify(body) });
    if (res.status === 330) { host = (await res.json())['X-Apple-MMe-Host']; continue; } // Apple says: use another host
    if (!res.ok) { throw new Error(`${endpoint} failed: HTTP ${res.status}`); }
    return { host, data: await res.json() };
  }
  throw new Error(`${endpoint}: too many redirects`);
}

// Largest still-image derivative up to MAX_SIDE (or the smallest one if all are bigger); videos are skipped.
export function pick(photo) {
  if (photo.mediaAssetType === 'video') { return null; }
  const keys = Object.keys(photo.derivatives || {}).filter((k) => /^\d+$/.test(k)).map(Number).sort((a, b) => a - b);
  if (!keys.length) { return null; }
  const ok = keys.filter((k) => k <= MAX_SIDE);
  return photo.derivatives[String(ok.length ? ok[ok.length - 1] : keys[0])].checksum;
}

export async function listPhotos(album) {
  const token = tokenOf(album);
  const stream = await post(hostOf(token), token, 'webstream', { streamCtag: null });
  const wanted = {}, meta = {};
  for (const p of stream.data.photos || []) { const c = pick(p); if (c) { wanted[p.photoGuid] = c; meta[p.photoGuid] = { d: p.dateCreated || '', c: p.caption || '' }; } }
  const guids = Object.keys(wanted);
  if (!guids.length) { throw new Error('no photos in album'); }
  const urls = (await post(stream.host, token, 'webasseturls', { photoGuids: guids })).data;
  const out = [];
  for (const g of guids) {
    const it = (urls.items || {})[wanted[g]];
    const loc = it && (urls.locations || {})[it.url_location];
    if (loc) { out.push({ u: `${loc.scheme}://${loc.hosts[0]}${it.url_path}`, ...meta[g] }); } // u = photo URL, d = date taken, c = caption
  }
  return out;
}


// ---- Photo location: read GPS from the start of the JPEG (EXIF), then turn it into a place name ----
const PLACE_HOSTS = /(^|\.)(icloud-content\.com|icloud\.com|cdn-apple\.com)$/; // only fetch photos from Apple, never arbitrary URLs

function gpsFromTiff(dv) {
  const le = dv.getUint16(0) === 0x4949, u16 = (o) => dv.getUint16(o, le), u32 = (o) => dv.getUint32(o, le);
  const find = (ifd, tag) => { const n = u16(ifd); for (let k = 0; k < n; k++) { const e = ifd + 2 + k * 12; if (u16(e) === tag) { return e; } } return -1; };
  const gp = find(u32(4), 0x8825); // GPS IFD pointer
  if (gp < 0) { return null; }
  const g = u32(gp + 8), la = find(g, 2), lo = find(g, 4);
  if (la < 0 || lo < 0) { return null; }
  const rat = (e) => { const o = u32(e + 8); return [0, 1, 2].reduce((sum, k) => sum + u32(o + k * 8) / u32(o + k * 8 + 4) / 60 ** k, 0); };
  const ref = (tag) => { const e = find(g, tag); return e < 0 ? '' : String.fromCharCode(dv.getUint8(e + 8)); };
  const lat = rat(la) * (ref(1) === 'S' ? -1 : 1), lon = rat(lo) * (ref(3) === 'W' ? -1 : 1);
  return Number.isFinite(lat) && Number.isFinite(lon) && (lat || lon) ? { lat, lon } : null;
}

export function parseGps(b) { // b = first bytes of a JPEG
  try {
    if (b[0] !== 0xff || b[1] !== 0xd8) { return null; }
    for (let i = 2; i + 10 < b.length && b[i] === 0xff; i += 2 + ((b[i + 2] << 8) | b[i + 3])) {
      const len = (b[i + 2] << 8) | b[i + 3];
      if (b[i + 1] === 0xe1 && String.fromCharCode(b[i + 4], b[i + 5], b[i + 6], b[i + 7]) === 'Exif') {
        return gpsFromTiff(new DataView(b.buffer, b.byteOffset + i + 10, len - 8));
      }
    }
  } catch (e) { /* EXIF cut off or malformed: no location */ }
  return null;
}

async function readFirst(res, n) { // read only the first n bytes, then stop downloading
  const r = res.body.getReader(), out = new Uint8Array(n);
  let got = 0;
  while (got < n) {
    const { done, value } = await r.read();
    if (done) { break; }
    const take = Math.min(value.length, n - got);
    out.set(value.subarray(0, take), got); got += take;
  }
  r.cancel();
  return out.subarray(0, got);
}

async function placeName({ lat, lon }) { // coordinates rounded to ~1 km before leaving the Worker
  const res = await fetch(`https://nominatim.openstreetmap.org/reverse?format=jsonv2&zoom=10&lat=${lat.toFixed(2)}&lon=${lon.toFixed(2)}`,
    { headers: { 'User-Agent': 'KrabbzDev-PhotoFrame/1.0' } });
  if (!res.ok) { return ''; }
  const a = (await res.json()).address || {};
  return [a.city || a.town || a.village || a.hamlet || a.county, a.country_code === 'us' ? a.state : a.country].filter(Boolean).join(', ');
}

async function place(url, ctx, headers) {
  let u;
  try { u = new URL(url.searchParams.get('u')); } catch (e) { return new Response('Bad link', { status: 400 }); }
  if (u.protocol !== 'https:' || !PLACE_HOSTS.test(u.hostname)) { return new Response('Bad link', { status: 400 }); }
  const cache = typeof caches !== 'undefined' ? caches.default : null;
  const cacheKey = new Request(url.origin + '/place-cache/' + encodeURIComponent(u.origin + u.pathname));
  let res = cache && (await cache.match(cacheKey));
  if (!res) {
    let name = '';
    try {
      const photo = await fetch(u.href, { headers: { Range: 'bytes=0-262143' } });
      const gps = parseGps(await readFirst(photo, 262144));
      name = gps ? await placeName(gps) : '';
    } catch (e) { /* no location is fine */ }
    res = new Response(JSON.stringify({ place: name }), { headers: { ...headers, 'Cache-Control': 'public, max-age=2592000' } });
    if (cache) { ctx.waitUntil(cache.put(cacheKey, res.clone())); }
  }
  return res;
}

// ---- Remote settings: stored in Cloudflare KV (binding SETTINGS), edited on /admin, sent to the frame inside the photo list ----
// Key "all" applies to every tablet; key "t:<id>" overrides it for one tablet (the frame adds &id=<id> to its feed address).
const LIMITS = { seconds: [5, 600], dimStart: [0, 23], dimEnd: [0, 23], nightPct: [1, 100], dayPct: [1, 100], offStart: [0, 23], offEnd: [0, 23], radius: [1, 10], range: [5, 100] }; // radius and range are for the plane tracker (tablet name "tracker")
const idOf = (url) => { const id = (url.searchParams.get('id') || '').toLowerCase(); return /^[a-z0-9_-]{1,20}$/.test(id) ? id : ''; };
const keyOf = (id) => (id ? 't:' + id : 'all');

export function cleanSettings(o) { // only known fields, in range; anything else is dropped
  const out = {};
  for (const [k, [lo, hi]] of Object.entries(LIMITS)) {
    const n = Number(o && o[k]);
    if (o && o[k] !== '' && o[k] != null && Number.isFinite(n)) { out[k] = Math.min(hi, Math.max(lo, Math.round(n))); }
  }
  if (o && o.showLabel === false) { out.showLabel = false; } // shortcut: a tablet can hide the label but not re-show it if "all" hides it
  if (o && o.miles === false) { out.miles = false; } // plane tracker: nautical miles instead of miles
  if (o && typeof o.message === 'string' && o.message.trim()) { out.message = o.message.trim().slice(0, 120); }
  return out;
}

async function stored(env, id) { // what is saved for one key; {} if nothing or KV is not set up
  try { return (env.SETTINGS && JSON.parse((await env.SETTINGS.get(keyOf(id))) || '{}')) || {}; } catch (e) { return {}; }
}

async function statusRoute(req, url, env) { // tablets check in here about once a minute; the admin page shows it
  const id = idOf(url) || 'all', headers = { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', 'Access-Control-Allow-Origin': '*' };
  if (!env.SETTINGS) { return new Response(JSON.stringify({ error: 'KV namespace SETTINGS is not set up' }), { status: 500, headers }); }
  if (req.method === 'POST') {
    let b; try { b = await req.json(); } catch (e) { return new Response('Bad JSON', { status: 400 }); }
    const num = (x) => (Number.isFinite(Number(x)) && x !== '' && x != null ? Math.round(Number(x)) : undefined);
    await env.SETTINGS.put('status:' + id, JSON.stringify({ at: Date.now(), battery: num(b && b.battery), wifi: num(b && b.wifi), ip: String((b && b.ip) || '').replace(/[^0-9.]/g, '').slice(0, 45) || undefined }));
  }
  return new Response((await env.SETTINGS.get('status:' + id)) || '{}', { headers });
}

const CMDS = ['screenOff', 'screenOn', 'reload', 'clearCache', 'restart', 'speak'];
async function cmdRoute(req, url, env) { // one pending order per tablet; the tablet runs each new "n" once
  const id = idOf(url) || 'all', headers = { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', 'Access-Control-Allow-Origin': '*' };
  if (!env.SETTINGS) { return new Response(JSON.stringify({ error: 'KV namespace SETTINGS is not set up' }), { status: 500, headers }); }
  if (req.method === 'POST') {
    let body; try { body = await req.json(); } catch (e) { return new Response('Bad JSON', { status: 400 }); }
    if (!CMDS.includes(body && body.a)) { return new Response('Unknown command', { status: 400 }); }
    const t = typeof body.t === 'string' ? body.t.trim().slice(0, 120) : '';
    if (body.a === 'speak' && !t) { return new Response('Nothing to say', { status: 400 }); }
    await env.SETTINGS.put('cmd:' + id, JSON.stringify({ n: Date.now(), a: body.a, t: t || undefined }));
  }
  return new Response((await env.SETTINGS.get('cmd:' + id)) || '{}', { headers });
}

async function settingsRoute(req, url, env) {
  const id = idOf(url), headers = { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', 'Access-Control-Allow-Origin': '*' }; // CORS: the plane tracker page runs from file:// on its tablet
  if (!env.SETTINGS) { return new Response(JSON.stringify({ error: 'KV namespace SETTINGS is not set up' }), { status: 500, headers }); }
  if (req.method === 'POST') {
    let body; try { body = await req.json(); } catch (e) { return new Response('Bad JSON', { status: 400 }); }
    await env.SETTINGS.put(keyOf(id), JSON.stringify(cleanSettings(body)));
  }
  const link = id && id !== 'tracker' && env.KEY ? `${url.origin}/f/${id}/${await frameCode(env.KEY, id)}` : undefined;
  return new Response(JSON.stringify({ ...(await stored(env, id)), link }), { headers }); // link is not a setting; JSON drops it when undefined
}

const ADMIN_HTML = `<!DOCTYPE html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Frame Manager</title>
<style>
:root{--bg:#f4f7fb;--card:#fff;--text:#12243a;--muted:#5b6b7e;--line:#d5deea;--pri:#0048FE;--sec:#033C74}
@media(prefers-color-scheme:dark){:root{--bg:#0c1622;--card:#14233a;--text:#e8eef6;--muted:#9fb0c4;--line:#2a3d57;--pri:#6CC4F5;--sec:#6CC4F5}}
body{margin:0;background:var(--bg);color:var(--text);font:16px/1.4 system-ui,sans-serif}
main{max-width:1000px;margin:0 auto;padding:16px}
h1{font-size:22px;color:var(--sec);margin:8px 0 16px}@media(prefers-color-scheme:dark){h1{color:var(--pri)}}
#grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,360px),1fr));gap:16px;align-items:start}
.card{background:var(--card);border-radius:16px;box-shadow:0 2px 10px rgba(0,0,0,.08);padding:20px}
h2{font-size:18px;margin:0}.sub{color:var(--muted);font-size:14px;margin:2px 0 4px}
label{display:block;font-weight:600;margin-top:14px}small{display:block;color:var(--muted);font-weight:400}
input[type=number],input[type=text]{width:100%;box-sizing:border-box;padding:10px;border:1px solid var(--line);border-radius:10px;background:var(--bg);color:var(--text);font:inherit;margin-top:4px}
label.ck{font-weight:400}
button{margin-top:18px;padding:12px 20px;border:0;border-radius:10px;background:var(--pri);color:#fff;font:600 16px system-ui;cursor:pointer}
button.alt{background:var(--line);color:var(--text);margin-left:8px}
#msg{position:sticky;top:0;z-index:9;margin:0 0 12px;padding:12px 16px;border-radius:12px;background:var(--pri);color:#fff;font-weight:600;display:none}
.url{margin-top:16px;padding-top:4px;border-top:1px solid var(--line)}
</style></head><body><main>
<h1>Frame Manager</h1>
<div id="msg"></div>
<div id="grid"></div>
<p style="color:var(--muted)">Living Room picks up changes within 20 minutes. The Office Plane Tracker picks them up within 5. A blank box means the built-in default (shown in grey). Screen off uses Fully's screensaver (PLUS, with the JavaScript Interface on). Set the screensaver to a black wallpaper at brightness 0 in Tablet Control. Both hours must be filled in.</p>
</main><script>
var K=new URLSearchParams(location.search).get('k')||'';
function DIM(ds,dp){return [['dimStart','Dim starts at (hour, 0-23)',ds],['dimEnd','Dim ends at (hour, 0-23)','8'],['nightPct','Night brightness %','10'],['dayPct','Day brightness %',dp],['offStart','Screen off from (hour, 0-23)','never'],['offEnd','Screen back on at (hour, 0-23)','never']]}
var FRAMES=[
 {id:'living-room',title:'Living Room',sub:'Photo frame',num:[['seconds','Seconds per photo','30']].concat(DIM('20','80')),ck:[['showLabel','Show the place, date and caption label']],txt:[['message','Message on screen (up to 120 characters)','none']],link:true},
 {id:'tracker',title:'Office Plane Tracker',sub:'Weather and planes',num:DIM('21','100').concat([['radius','Overhead radius (1-10)','2'],['range','Count planes within (5-100)','25']]),ck:[['miles','Use miles (untick for nautical miles)']],txt:[],link:false}
];
function $(i){return document.getElementById(i)}
function say(t){var m=$('msg');m.textContent=t;m.style.display='block';window.scrollTo(0,0)}
function api(f,body){return fetch('/settings?k='+encodeURIComponent(K)+'&id='+f.id,body?{method:'POST',body:JSON.stringify(body)}:{}).then(function(r){return r.json()})}
function fill(f,s){
 f.num.concat(f.txt).forEach(function(x){$(f.id+'-'+x[0]).value=s[x[0]]==null?'':s[x[0]]});
 f.ck.forEach(function(x){$(f.id+'-'+x[0]).checked=s[x[0]]!==false});
 if(f.link){$(f.id+'-link').value=s.link||''}
}
function build(f){
 var h='<div class="card"><h2>'+f.title+'</h2><div class="sub">'+f.sub+'</div><div class="sub" id="'+f.id+'-status">Checking...</div>';
 f.num.forEach(function(x){h+='<label>'+x[1]+'<input id="'+f.id+'-'+x[0]+'" type="number" placeholder="'+x[2]+'"></label>'});
 f.txt.forEach(function(x){h+='<label>'+x[1]+'<input id="'+f.id+'-'+x[0]+'" type="text" maxlength="120" placeholder="'+x[2]+'"></label>'});
 f.ck.forEach(function(x){h+='<label class="ck"><input id="'+f.id+'-'+x[0]+'" type="checkbox" checked> '+x[1]+'</label>'});
 h+='<button id="'+f.id+'-save">Save '+f.title+'</button>';
 h+='<div class="url"><label>Do it now<small>The tablet checks about once a minute.</small></label><button class="alt" style="margin-left:0" data-id="'+f.id+'" data-a="screenOff">Screen off now</button><button class="alt" data-id="'+f.id+'" data-a="screenOn">Screen on now</button><button class="alt" data-id="'+f.id+'" data-a="reload">Reload page</button><button class="alt" data-id="'+f.id+'" data-a="clearCache">Clear cache</button><button class="alt" data-id="'+f.id+'" data-a="restart">Restart Fully</button></div><div class="url"><label>Say it out loud<small>The tablet speaks this (up to 120 characters).</small><input id="'+f.id+'-say" type="text" maxlength="120"></label><button class="alt" style="margin-left:0" data-id="'+f.id+'" data-a="speak">Say it</button></div>';
 if(f.link){h+='<div class="url"><label>Start URL for this tablet<small>Paste it into Fully (Settings > Web Content Settings > Start URL).</small><input id="'+f.id+'-link" type="text" readonly></label><button class="alt" style="margin-left:0" id="'+f.id+'-copy">Copy Start URL</button></div>'}
 return h+'</div>';
}
$('grid').innerHTML=FRAMES.map(build).join('');
document.addEventListener('click',function(e){var b=e.target,a=b.getAttribute&&b.getAttribute('data-a');if(!a)return;var id=b.getAttribute('data-id'),o={a:a};
 if(a==='speak'){o.t=$(id+'-say').value;if(!o.t.trim()){say('Type something to say first.');return}}
 say('Sending to '+id+'...');
 fetch('/cmd?k='+encodeURIComponent(K)+'&id='+id,{method:'POST',body:JSON.stringify(o)}).then(function(r){if(!r.ok)throw 0;say('Sent. The tablet will do it within a minute.')}).catch(function(){say('Could not send.')})});
function showStatus(f){fetch('/status?k='+encodeURIComponent(K)+'&id='+f.id).then(function(r){return r.json()}).then(function(s){var el=$(f.id+'-status');if(!s.at){el.textContent='No check-in yet (needs the new page on the tablet)';return}
  var m=Math.round((Date.now()-s.at)/60000);el.textContent=(m<20?'Online':'Offline?')+' - last seen '+(m<1?'just now':m+' min ago')+(s.battery!=null?' - battery '+s.battery+'%':'')+(s.ip?' - '+s.ip:'')+(s.wifi!=null?' - Wi-Fi '+s.wifi:'')}).catch(function(){})}
FRAMES.forEach(function(f){
 showStatus(f);setInterval(function(){showStatus(f)},30000);
 $(f.id+'-save').onclick=function(){say('Saving '+f.title+'...');var o={};
  f.num.concat(f.txt).forEach(function(x){o[x[0]]=$(f.id+'-'+x[0]).value});
  f.ck.forEach(function(x){o[x[0]]=$(f.id+'-'+x[0]).checked});
  api(f,o).then(function(s){fill(f,s);say('Saved '+f.title+'.')}).catch(function(){say('Save failed for '+f.title+'.')})};
 if(f.link){$(f.id+'-copy').onclick=function(){var i=$(f.id+'-link');i.select();i.setSelectionRange(0,999);var ok=false;try{ok=document.execCommand('copy')}catch(e){}
  if(navigator.clipboard&&!ok){navigator.clipboard.writeText(i.value);ok=true}say(ok?'Start URL copied.':'Press and hold the address to copy it.')}}
 api(f).then(function(s){fill(f,s)}).catch(function(){say('Could not load '+f.title+'.')});
});
</script></body></html>`;

// Short link for a tablet's Start URL: /f/<tablet-name>/<10 hex>. The code is derived from KEY, so nothing extra is stored.
export async function frameCode(key, id) {
  const h = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(key + ':frame:' + id));
  return [...new Uint8Array(h).slice(0, 5)].map((x) => x.toString(16).padStart(2, '0')).join('');
}

export default {
  async fetch(req, env, ctx) {
    const url = new URL(req.url);
    const short = /^\/f\/([a-z0-9_-]{1,20})\/([0-9a-f]{10})$/.exec(url.pathname);
    if (short) { // shortcut: 40-bit code, fine for a photo frame; the page gets the full feed address (with KEY) injected
      if (!env.KEY || short[2] !== (await frameCode(env.KEY, short[1]))) { return new Response('Not found', { status: 404 }); }
      const page = await env.ASSETS.fetch(new Request(url.origin + '/frame.html'));
      const feed = JSON.stringify(url.origin + '/photos.json?k=' + env.KEY + '&id=' + short[1]);
      const html = (await page.text()).replace('<!--FEED-->', '<script>window.FEED=' + feed + ';</script>');
      return new Response(html, { status: page.status, headers: { 'Content-Type': 'text/html;charset=utf-8', 'Cache-Control': 'no-store' } });
    }
    if (!env.KEY || url.searchParams.get('k') !== env.KEY) { return new Response('Not found', { status: 404 }); }
    const headers = { 'Access-Control-Allow-Origin': '*', 'Content-Type': 'application/json' };
    if (url.pathname === '/place') { return place(url, ctx, headers); }
    if (url.pathname === '/settings') { return settingsRoute(req, url, env); }
    if (url.pathname === '/cmd') { return cmdRoute(req, url, env); }
    if (url.pathname === '/status') { return statusRoute(req, url, env); }
    if (url.pathname === '/tracker') { // the plane tracker page; its starter page on the tablet (file://) fetches this, so CORS is open
      const page = await env.ASSETS.fetch(new Request(url.origin + '/tracker.html'));
      return new Response(page.body, { status: page.status, headers: { 'Content-Type': 'text/html;charset=utf-8', 'Cache-Control': 'no-store', 'Access-Control-Allow-Origin': '*' } });
    }
    if (url.pathname === '/frame') { // the photo frame page itself, so the tablet never needs files pushed to it
      const page = await env.ASSETS.fetch(new Request(url.origin + '/frame.html'));
      return new Response(page.body, { status: page.status, headers: { 'Content-Type': 'text/html;charset=utf-8', 'Cache-Control': 'no-store' } });
    }
    if (url.pathname === '/admin') { return new Response(ADMIN_HTML, { headers: { 'Content-Type': 'text/html;charset=utf-8', 'Cache-Control': 'no-store' } }); }
    if (url.pathname !== '/photos.json') { return new Response('Not found', { status: 404 }); }
    // No caching of the list: Apple's photo links expire within about an hour, so every request gets fresh links (2 calls to Apple).
    try {
      const settings = { ...(await stored(env, '')), ...(idOf(url) ? await stored(env, idOf(url)) : {}) }; // tablet's own values override "all"
      return new Response(JSON.stringify({ photos: await listPhotos(env.ALBUM), settings }), { headers: { ...headers, 'Cache-Control': 'no-store' } });
    } catch (e) {
      return new Response(JSON.stringify({ error: e.message }), { status: 502, headers });
    }
  },
};
