/* test_arac.js - araç / GPS benzetimi (arac.js, rotalar.js) ve firmware'le birlikte sürüş.
 *   jsc test_arac.js -- ../../ozel_firmware/YA4000S_FREKANS_YATOLYE.HEX      (make test-arac) */
'use strict';
const isNode = typeof process !== 'undefined' && process.versions && process.versions.node;
let B, A, R, P, AF, hexText, out;
if (isNode) { B = require('./board.js'); A = require('./arac.js'); R = require('./rotalar.js'); P = require('./p4000.js'); AF = require('./afsk.js'); hexText = require('fs').readFileSync(process.argv[2], 'utf8'); out = s => console.log(s); }
else { for (const f of ['m7700.js', 'board.js', 'arac.js', 'rotalar.js', 'p4000.js', 'afsk.js']) load(f); B = globalThis.Board; A = globalThis.AracSim; R = globalThis.ROTALAR; P = globalThis.P4000; AF = globalThis.AFSK;
  const a = typeof scriptArgs !== 'undefined' ? scriptArgs : arguments; hexText = readFile(a[0]); out = s => print(s); }
let fails = 0;
function check(n, ok, i) { out((ok ? 'ok   ' : 'FAIL ') + n + (i ? '  (' + i + ')' : '')); if (!ok) fails++; }

for (const r of R) {
  const y = A.rotaYol(r), a = new A.Arac(y, { sonu: 'dur' });
  let vmax = 0, ivme = 0, fren = 0, t = 0, kacak = 0, ov = 0;
  const viraj = () => { for (let k = a.i + 1; k < a.p.length && a.s[k] - a.x < 1; k++) if (a.v > a.viraj[k] + 1.5 || a.v > a.parcaHiz(k) + 2.5) kacak++; };
  while (!a.bitti && t < 20000) { a.ilerle(0.1); t += 0.1; vmax = Math.max(vmax, a.v); ivme = Math.max(ivme, (a.v - ov) / 0.1); if (!a.bitti) fren = Math.max(fren, (ov - a.v) / 0.1); ov = a.v; viraj(); }
  check('rota ' + r.kimlik + ': sonuna varır, hız yol sınırında, ivme / fren makul, viraja hızlı girmez', a.bitti && vmax * 3.6 <= Math.max(...y.hiz) + 0.1 && vmax * 3.6 > 45 && ivme < 5.1 && kacak === 0 && fren < 6,
    (a.uz / 1000).toFixed(1) + ' km, ' + (t / 60).toFixed(0) + ' dk, en çok ' + (vmax * 3.6).toFixed(0) + ' km/h, ' + kacak + ' kaçak, ivme ' + ivme.toFixed(1) + ' fren ' + fren.toFixed(1));
}
{
  const y = { ad: 'x', nokta: [[40, 30], [40.01, 30], [40.01, 30.01]], hiz: [72, 36] }, a = new A.Arac(y, {});
  for (let i = 0; i < 400; i++) a.ilerle(1);
  check('yol sonunda geri döner', a.toplam > a.uz * 1.1 && Math.abs(a.lat - 40.005) < 0.006, a.toplam.toFixed(0) + ' / ' + a.uz.toFixed(0));
  const s = new A.Arac(y, { sabit: 100 }); for (let i = 0; i < 25; i++) s.ilerle(1); check('sabit hız: 100 km/h', Math.abs(s.v * 3.6 - 100) < 0.5, (s.v * 3.6).toFixed(1));
  s.dur = true; for (let i = 0; i < 20; i++) s.ilerle(1); const x = s.x; s.ilerle(5); check('durdurulan araç yerinde kalır', s.v === 0 && s.x === x);
  const n = A.nmea({ lat: 40.8438333, lon: 31.1565, v: 25, yon: 90 }, Date.UTC(2026, 10, 29, 12, 34, 56), true).split('\r\n');
  const sag = c => { let k = 0; for (const ch of c.slice(1, c.indexOf('*'))) k ^= ch.charCodeAt(0); return parseInt(c.slice(-2), 16) === k; };
  check('NMEA: RMC / GGA biçimi ve sağlaması', n[0].startsWith('$GPRMC,123456.00,A,4050.6300,N,03109.3900,E,48.60,90.0,291126,,,A*') && sag(n[0]) && sag(n[1]), n[0]);
  check('NMEA: 59,99999 dakika taşar, güney / batı', A.koord(39.99999999, true) === '4000.0000,N' && A.koord(-33.5, true) === '3330.0000,S' && A.koord(-5.25, false) === '00515.0000,W');
  check('NMEA: uydu yok', /^\$GPRMC,\d+\.00,V,,,,,,,/.test(A.nmea({}, 0, false)));
  const j = A.osrmYol({ code: 'Ok', routes: [{ geometry: { coordinates: [[30, 40], [30.01, 40], [30.02, 40]] }, legs: [{ annotation: { speed: [10] } }, { annotation: { speed: [20] } }] }] }, 'o');
  check('OSRM yanıtı -> yol', j.nokta[1][1] === 30.01 && j.hiz.join() === '36,72');
  check('paket konumu', JSON.stringify(A.paketKonum('TA7W-7>APIZCI,WIDE2-2:!4030.00S/03015.00W>x')) === '[-40.5,-30.25]');
}
/* firmware ile: Düzce - Bolu yolunda tracker; APRS ekranı yok, arka plan */
{
  const { Board, parseHex, FCLK } = B, b = new Board(parseHex(hexText)), ee = B.defaultEeprom();
  P.aprsSet(ee, { cagri: 'ta7w-7', aralik: 600, kod: '>', yorum: 'arac' }); P.hizSet(ee, { mesafe: 5, kademe: P.HIZ_ORNEK }); P.aprsAyarSet(ee, { tr: true, dg: false, ig: false });
  B.eeFixSums(ee); b.eeprom.mem.set(ee);
  let log = [], son = 0; const pk = [], push = b.pushAudio; b.pushAudio = (bf, v) => { if (bf === b.audio.ta1) { log.push(b.now, v); son = b.now; } push.call(b, bf, v); };
  const a = new A.Arac(A.rotaYol(R.find(r => r.kimlik === 'duzce')), {}); b.run(FCLK * 8);
  for (let i = 0; i < 1100; i++) { a.ilerle(1); b.serialIn(Array.from(A.nmea(a, i * 1000, true), c => c.charCodeAt(0))); b.run(FCLK);
    if (log.length && b.now - son > FCLK * 0.25) { for (const f of AF.decode(log, FCLK)) if (f.fcsOk) pk.push({ t: b.now / FCLK, k: A.paketKonum(f.text), a: [a.lat, a.lon], v: a.v * 3.6 }); log = []; } }
  const sapma = pk.map(p => A.mesafe(p.k, p.a)), ara = pk.slice(1).map((p, i) => p.t - pk[i].t);
  check('firmware + araç: paketler aracın o anki yerinden (≤ 300 m), aralıklar hıza göre', pk.length >= 6 && sapma.every(d => d < 300) && ara.every(d => d > 85 && d < 220) && ara.some(d => d > 140) && ara.some(d => d < 130),
    sapma.map(d => d.toFixed(0) + ' m').join(' ') + ' | ' + ara.map(d => d.toFixed(0) + ' s').join(' ') + ' | ' + pk.map(p => p.v.toFixed(0)).join(' ') + ' km/h');
}
if (fails) throw new Error(fails + ' test başarısız'); else out('tüm araç testleri geçti');
