#!/usr/bin/env node
/* js'in hesapladıklarını json basar, c# testleri bununla kıyaslar */
'use strict';
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const [simDir, hexPath, refPath] = process.argv.slice(2).map(p => path.resolve(p));
const B = require(path.join(simDir, 'board.js'));
const U = require(path.join(simDir, 'updater.js'));
globalThis.Updater = U; globalThis.Board = B;
const S = require(path.join(simDir, 'seri_istemci.js'));
const hex = a => Buffer.from(a).toString('hex');
const sha = s => crypto.createHash('sha256').update(s).digest('hex');

const m = B.parseHex(fs.readFileSync(hexPath, 'utf8'));
const ref = B.parseHex(fs.readFileSync(refPath, 'utf8'));
const flat = new Uint8Array(0x20000).fill(0xFF); for (const [a, v] of m) if (a < 0x20000) flat[a] = v;
let mapSum = 0; for (const [a, v] of m) mapSum = (mapSum + a * 31 + v) % 1000000007;
const ci = S.checkImage(m, ref);
const ee = B.defaultEeprom();
const badSum = ee.slice(); badSum[0x100] ^= 0x55;
const other = ee.slice(); other[0x58B] ^= 2; B.eeFixSums(other);
const cal = ee.slice(); cal[0x591] = 0x11; B.eeFixSums(cal);
const ce = x => { const r = S.checkEeprom(x, ee); return { ok: r.ok, errors: r.errors, warnings: r.warnings, notes: r.notes, diff: r.diff, ee: r.ee ? hex(r.ee) : null }; };
const chans = []; for (let n = 1; n <= 99; n++) { const c = B.eeChannel(ee, n); if (c) chans.push({ n, rx: c.rx, tx: c.tx, name: c.name, rxTone: c.rxTone, txTone: c.txTone }); }
const ivl = S.parseHeader(Array.from(flat.slice(0x10000, 0x10080)));
console.log(JSON.stringify({
  mapCount: m.size, mapSum,
  romChecksum: U.checkRomChecksum(m),
  blocks128: U.blocks(m, 128).length,
  header: ivl,
  checkImage: { ok: ci.ok, errors: ci.errors, notes: ci.notes, loaderAt: ci.loaderAt, blocks: ci.blocks, header: ci.header },
  kimlik: S.kimlik(flat), romSum: S.romSum(flat),
  srecSha: sha(S.toSrec(flat)), srecLen: S.toSrec(flat).length,
  defaultEeprom: hex(ee), eeSums: B.eeCheckSums(ee), badSums: B.eeCheckSums(badSum),
  checkBadSum: ce(badSum), checkOther: ce(other), checkCal: ce(cal),
  channels: chans,
  frame: U.frame([4, 1, 1, 0, 0x10, 3, 0x10, 0x10]),
  p4FixSums: (() => { const P = require(path.join(simDir, 'p4000.js')); const x = ee.slice(); x[0x54C] ^= 1; x[0x610] = 7; x[0x7E3] = 9; x[0x100] ^= 3; return hex(P.fixSums(x)); })(),
}));
