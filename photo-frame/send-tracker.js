#!/usr/bin/env node
// Sends the tracker page and its settings to a tracker tablet, into /sdcard (the Start URL is file:///sdcard/flighttracker.html).
// Usage: node send-tracker.js <tablet-ip> <password-id>    Run by the app, which puts the files next to this script.
// With "frame" first, it sends the photo page and its settings to a photo frame instead (no photos, so it takes seconds).
'use strict';
var fs = require('fs'), path = require('path');
var sync = require('./sync.js');

function files(dir) {
  var page = [path.join(dir, 'tracker.html'), path.join(dir, 'worker', 'public', 'tracker.html')].filter(fs.existsSync)[0];
  if (!page) { throw new Error('tracker.html is missing next to send-tracker.js'); }
  return [{ name: 'flighttracker.html', data: fs.readFileSync(page) }, { name: 'tracker-settings.js', data: fs.readFileSync(path.join(dir, 'tracker-settings.js')) }];
}

function frameFiles(dir) {
  var page = [path.join(dir, 'worker', 'public', 'frame.html'), path.join(dir, 'frame.html')].filter(fs.existsSync)[0];
  if (!page) { throw new Error('frame.html is missing next to send-tracker.js'); }
  return [{ name: 'frame.html', data: fs.readFileSync(page) },
    { name: 'frame-settings.js', data: Buffer.from('window.SETTINGS = ' + JSON.stringify(sync.frameSettings(dir)) + ';\n') }];
}

if (require.main === module && process.argv[2] === 'frame') {
  Promise.resolve().then(function () { return sync.push(sync.zip(frameFiles(__dirname)), { ip: process.argv[3], id: process.argv[4] }); })
    .then(function () { console.log('Sent the photo page to ' + process.argv[3]); })
    .catch(function (e) { console.error(e.message); process.exit(1); });
} else if (require.main === module) {
  var ip = process.argv[2], id = process.argv[3];
  if (!ip || !id) { console.error('Usage: node send-tracker.js <tablet-ip> <password-id>'); process.exit(1); }
  Promise.resolve().then(function () { return sync.push(sync.zip(files(__dirname)), { ip: ip, id: id, dirs: ['/sdcard', '/storage/emulated/0'] }); })
    .then(function () { console.log('Sent the tracker page to ' + ip); })
    .catch(function (e) { console.error(e.message); process.exit(1); });
}
module.exports = { files: files, frameFiles: frameFiles };
