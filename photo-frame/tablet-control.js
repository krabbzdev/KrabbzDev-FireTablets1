// Tablet Control: a local app (runs on your PC, nothing leaves your network) to manage the Living Room photo frame tablet.
// Start it with 2-tablet-control.bat, then open http://localhost:8787. Needs Node (already used by 1-deploy-worker.bat), no installs.
// The browser talks to this script; this script talks to Fully's built-in Remote Administration (port 2323) and adds the tablet's password.
const http = require('http'), fs = require('fs'), os = require('os'), path = require('path');
const PORT = Number(process.env.FF_PORT) || 8787;
const TABLETS = process.env.FF_TABLETS ? JSON.parse(process.env.FF_TABLETS) : [
  { id: 'living', name: 'Living Room (Photos)', ip: '10.3.40.146', port: 2323, startUrl: 'https://photoframe.loves-domains.workers.dev/f/living-room/275ad9bc52' },
];
const PW_FILE = process.env.FF_PW_FILE || path.join(os.homedir(), 'photoframe-tablet-passwords.json'); // plain text, in your user folder (not Google Drive)
const ALLOWED = new Set(['getDeviceInfo', 'listSettings', 'setBooleanSetting', 'setStringSetting', 'screenOn', 'screenOff', 'forceSleep',
  'loadStartUrl', 'loadUrl', 'clearCache', 'clearWebstorage', 'clearCookies', 'resetWebview', 'restartApp', 'toForeground',
  'textToSpeech', 'stopTextToSpeech', 'setAudioVolume', 'setOverlayMessage', 'getScreenshot', 'startScreensaver', 'stopScreensaver', 'lockKiosk', 'unlockKiosk']);
let passwords = {}; try { passwords = JSON.parse(fs.readFileSync(PW_FILE, 'utf8')); } catch (e) { /* none saved yet */ }
const pageFile = path.join(__dirname, 'tablet-control.html'); // read on every request, so a replaced page shows up on refresh

const send = (res, code, body, type) => { res.writeHead(code, { 'Content-Type': type || 'application/json', 'Cache-Control': 'no-store' }); res.end(body); };
const json = (res, code, o) => send(res, code, JSON.stringify(o));

http.createServer((req, res) => {
  const hostOk = /^(localhost|127\.0\.0\.1):\d+$/.test(req.headers.host || '');   // blocks other sites from reaching this local app
  if (!hostOk || (req.headers.origin && !/^http:\/\/(localhost|127\.0\.0\.1):\d+$/.test(req.headers.origin))) { return json(res, 403, { error: 'forbidden' }); }
  const url = new URL(req.url, 'http://localhost');
  if (url.pathname === '/') { return send(res, 200, fs.readFileSync(pageFile), 'text/html;charset=utf-8'); }
  if (url.pathname === '/api/config') { return json(res, 200, TABLETS.map((t) => ({ id: t.id, name: t.name, ip: t.ip, startUrl: t.startUrl || '', tracker: !!t.tracker, hasPassword: !!passwords[t.id] }))); }
  if (url.pathname === '/api/password' && req.method === 'POST') {
    let b = ''; req.on('data', (d) => { b += d; if (b.length > 1000) { req.destroy(); } });
    return req.on('end', () => {
      try { const o = JSON.parse(b); if (!TABLETS.some((t) => t.id === o.id) || typeof o.password !== 'string') { throw 0; }
        passwords[o.id] = o.password; fs.writeFileSync(PW_FILE, JSON.stringify(passwords), { mode: 0o600 }); json(res, 200, { ok: true });
      } catch (e) { json(res, 400, { error: 'bad request' }); }
    });
  }
  const m = /^\/api\/t\/([a-z0-9_-]+)\/([A-Za-z]+)$/.exec(url.pathname);
  const tablet = m && TABLETS.find((t) => t.id === m[1]);
  if (!tablet || !ALLOWED.has(m[2])) { return json(res, 404, { error: 'unknown tablet or command' }); }
  if (!passwords[tablet.id]) { return json(res, 401, { error: 'no password saved for this tablet' }); }
  url.searchParams.set('password', passwords[tablet.id]);
  const up = http.request({ host: tablet.ip, port: tablet.port || 2323, path: '/' + m[2] + url.search, method: 'GET', timeout: 8000 }, (r) => {
    res.writeHead(r.statusCode, { 'Content-Type': r.headers['content-type'] || 'text/plain', 'Cache-Control': 'no-store' }); r.pipe(res);
  });
  up.on('timeout', () => up.destroy(new Error('timeout')));
  up.on('error', (e) => json(res, 502, { error: 'cannot reach ' + tablet.ip + ' (' + e.message + ')' }));
  up.end();
}).on('error', (e) => {
  console.log(e.code === 'EADDRINUSE'
    ? 'Tablet Control is already running in another window, and that old copy is what your browser shows. Close that window (or run: taskkill /f /im node.exe), then start this again.'
    : 'Could not start: ' + e.message);
  process.exit(1);
}).listen(PORT, '127.0.0.1', () => console.log('Tablet Control is running at http://localhost:' + PORT + '  (close this window to stop it)'));
