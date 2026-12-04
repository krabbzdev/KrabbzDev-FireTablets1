// Run: node sync.test.js   (mocks Apple; no network, no real album)
'use strict';
var assert = require('assert'), fs = require('fs'), os = require('os'), path = require('path');
var sync = require('./sync.js');

(async function () {
  var rounds = 0, tries = {};
  global.fetch = async function (url) {
    if (url.indexOf('/webasseturls') > 0) {
      rounds++;
      return { status: 200, ok: true, json: async function () {
        return { locations: { x: { scheme: 'https', hosts: ['photos.test'] } }, items: { a: { url_location: 'x', url_path: '/a' + rounds }, b: { url_location: 'x', url_path: '/b' + rounds }, c: { url_location: 'x', url_path: '/c' + rounds } } };
      } };
    }
    var key = url.split('/').pop().charAt(0);
    tries[key] = (tries[key] || 0) + 1;
    var ok = key === 'a' || (key === 'b' && tries.b > 1); // b works on the second try, c never
    return { status: ok ? 200 : 401, ok: ok, arrayBuffer: async function () { return new Uint8Array([1, 2, 3]).buffer; } };
  };
  var r = await sync.download('h.test', 'tok', [{ guid: 'A', checksum: 'a' }, { guid: 'B', checksum: 'b' }, { guid: 'C', checksum: 'c' }], 0);
  assert.deepStrictEqual(Object.keys(r.got).sort(), ['A', 'B']);
  assert.deepStrictEqual(r.failed, [{ guid: 'C', why: 'HTTP 401' }]);
  assert.strictEqual(rounds, 3);
  assert.deepStrictEqual(tries, { a: 1, b: 2, c: 3 }); // a good photo is never fetched twice

  var dir = fs.mkdtempSync(path.join(os.tmpdir(), 'fs-'));
  assert.deepStrictEqual(sync.frameSettings(dir), {});
  fs.writeFileSync(path.join(dir, 'frame-settings.json'), '﻿{"offStart":23,"offEnd":6,"seconds":45}');
  assert.deepStrictEqual(sync.frameSettings(dir), { offStart: 23, offEnd: 6, seconds: 45 });
  fs.writeFileSync(path.join(dir, 'frame-settings.json'), '{"offStart":99,"offEnd":6,"seconds":"<script>"}');
  assert.deepStrictEqual(sync.frameSettings(dir), {});
  // only new or changed photos, or ones a tablet lacks, are downloaded
  var seen = { photos: { a: { k: '1' }, b: { k: '2' }, c: { k: '3' } }, tablets: { '10.0.0.1': ['a', 'b', 'c'], '10.0.0.2': ['a'] } };
  assert.deepStrictEqual(sync.missing(['a', 'b', 'c', 'd'], { a: '1', b: 'changed', c: '3', d: '4' }, seen, ['10.0.0.1']), ['b', 'd']);
  assert.deepStrictEqual(sync.missing(['a', 'c'], { a: '1', c: '3' }, seen, ['10.0.0.1', '10.0.0.2']), ['c']);
  assert.deepStrictEqual(sync.readSynced(path.join(dir, 'nope.json')), { photos: {}, tablets: {} });
  // send-tracker: a fake tablet that fetches the file it is told to load
  var http = require('http'), send = require('./send-tracker.js');
  fs.writeFileSync(path.join(dir, 'tracker.html'), '<html>tracker</html>');
  fs.writeFileSync(path.join(dir, 'tracker-settings.js'), 'window.TRACKER_LOCAL = {};');
  assert.deepStrictEqual(send.files(dir).map(function (f) { return f.name; }), ['flighttracker.html', 'tracker-settings.js']);
  fs.writeFileSync(path.join(dir, 'frame.html'), '<html>frame</html>');
  fs.writeFileSync(path.join(dir, 'frame-settings.json'), '{"offStart":22,"offEnd":7,"labels":false,"timer":"no"}');
  var ff = send.frameFiles(dir);
  assert.deepStrictEqual(ff.map(function (f) { return f.name; }), ['frame.html', 'frame-settings.js']);
  assert.strictEqual(String(ff[1].data), 'window.SETTINGS = {"offStart":22,"offEnd":7,"labels":false};\n');
  var asked;
  global.fetch = async function (url) {
    asked = new URL(url);
    await new Promise(function (ok, bad) { http.get(asked.searchParams.get('url').replace(/\/\/[^:]+:/, '//127.0.0.1:'), function (res) { res.resume(); res.on('end', ok); }).on('error', bad); });
    return { ok: true, status: 200, text: async function () { return '{"status":"OK"}'; } };
  };
  var where = await sync.push(sync.zip(send.files(dir)), { ip: '10.9.9.9', id: 'nobody', dirs: ['/sdcard'] });
  assert.strictEqual(where, '/sdcard');
  assert.strictEqual(asked.host, '10.9.9.9:2323');
  assert.strictEqual(asked.searchParams.get('dir'), '/sdcard');
  console.log('sync tests passed');
}()).catch(function (e) { console.error(e); process.exit(1); });
