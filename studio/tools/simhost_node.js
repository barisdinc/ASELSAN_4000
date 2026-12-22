#!/usr/bin/env node
/* testler için simülatör. her satır bir json istek, bir json cevap */
'use strict';
const fs = require('fs'), path = require('path'), readline = require('readline');
const [simDir, webDir] = process.argv.slice(2).map(p => path.resolve(p));
globalThis.__studioSimDir = simDir;
const { SimCore } = require(path.join(webDir, 'studio_sim_core.js'));
const sim = new SimCore();
const rl = readline.createInterface({ input: process.stdin });
rl.on('line', line => {
  let r;
  try {
    const q = JSON.parse(line);
    switch (q.c) {
      case 'boot': r = sim.boot(fs.readFileSync(q.hex, 'utf8'), q.ee || null); break;
      case 'bootStep': r = { f: sim.bootStep(q.s) }; break;
      case 'io': r = sim.io(q.w || '', q.ms, !!q.stop); break;
      case 'eeprom': r = { ee: sim.eeprom() }; break;
      case 'flash': r = { fl: sim.flash() }; break;
      case 'poke': sim.b.eeprom.mem[q.a] = q.v; r = {}; break;
      default: r = { err: 'bilinmeyen komut ' + q.c };
    }
  } catch (e) { r = { err: String(e && e.stack || e) }; }
  process.stdout.write(JSON.stringify(r) + '\n');
});
