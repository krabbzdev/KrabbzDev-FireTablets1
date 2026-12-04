#!/usr/bin/env node
// Sends the tracker page and its settings to a tracker tablet, into /sdcard (the Start URL is file:///sdcard/flighttracker.html).
// Usage: node send-tracker.js <tablet-ip> <password-id>    Run by Fire Tablet Manager, which puts the files next to this script.
'use strict';
var fs = require('fs'), path = require('path');
var sync = require('./sync.js');

function files(dir) {
  var page = [path.join(dir, 'tracker.html'), path.join(dir, 'worker', 'public', 'tracker.html')].filter(fs.existsSync)[0];
  if (!page) { throw new Error('tracker.html is missing next to send-tracker.js'); }
  return [{ name: 'flighttracker.html', data: fs.readFileSync(page) }, { name: 'tracker-settings.js', data: fs.readFileSync(path.join(dir, 'tracker-settings.js')) }];
}

if (require.main === module) {
  var ip = process.argv[2], id = process.argv[3];
  if (!ip || !id) { console.error('Usage: node send-tracker.js <tablet-ip> <password-id>'); process.exit(1); }
  Promise.resolve().then(function () { return sync.push(sync.zip(files(__dirname)), { ip: ip, id: id, dirs: ['/sdcard', '/storage/emulated/0'] }); })
    .then(function () { console.log('Sent the tracker page to ' + ip); })
    .catch(function (e) { console.error(e.message); process.exit(1); });
}
module.exports = { files: files };
