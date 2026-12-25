/* test_tx.js - aprs_tx.inc: seri porttan "TX:<bilgi alanı>" -> kendi çağrımızla AFSK paketi + cevap satırı
 *   node test_tx.js ../../ozel_firmware/YA4000S_FREKANS.HEX
 * Not: simülatörün AFSK çözücüsü birden çok yayını tek kayıtta çözerken şaşırabiliyor; kayıt yayınlara bölünüp çözülür. */
'use strict';
const B = require('./board.js'), V = require('./radio_view.js');
globalThis.AFSK = require('./afsk.js'); globalThis.P4000 = require('./p4000.js');
const AFSK = globalThis.AFSK, P = globalThis.P4000;
const { Board, parseHex, FCLK } = B;
const rom = parseHex(require('fs').readFileSync(process.argv[2], 'utf8'));
let fails = 0;
const check = (n, ok, info) => { console.log((ok ? 'ok   ' : 'FAIL ') + n + (info ? '  (' + info + ')' : '')); if (!ok) fails++; };
const KP = '*0#q789p456s123m';
function radio(eeMod) { const b = new Board(rom), ee = B.defaultEeprom(); if (eeMod) eeMod(ee); B.eeFixSums(ee); b.eeprom.mem.set(ee); b.font = V.buildFont(b.rom); return b; }
const lcd = b => V.decodeLcd(b, b.font).text;
function keys(b, seq) { for (const k of seq) { const i = KP.indexOf(k); b.keypad.press(i, true, b); b.run(FCLK * 0.15); b.keypad.press(i, false, b); b.run(FCLK * 0.5); } }
function aprsEkrani(b) { b.run(FCLK * (2.5 + (b.rom[0xE0E1] === 0x5C ? 5.5 : 0))); for (let k = 0; k < 12 && lcd(b) !== 'APRS    '; k++) keys(b, 'm'); keys(b, 's'); }

/* ses kaydını yayınlara (50 ms'den uzun sessizlikle ayrılan parçalar) bölüp her birini ayrı çöz */
function coz(L) {
  const out = []; let st = 0;
  const parca = g => { for (const f of AFSK.decode(g, FCLK)) out.push((f.fcsOk ? '' : '[FCS] ') + f.text); };
  for (let k = 2; k < L.length; k += 2) if (L[k] - L[k - 2] > FCLK * 0.05) { parca(L.slice(st, k)); st = k; }
  if (st < L.length) parca(L.slice(st));
  return out;
}
/* bir telsiz + yardımcılar */
function istasyon(b) {
  const T = { b, seri: [] };
  const ub = b.uartByte.bind(b); b.uartByte = (n, v) => { if (n === 0) T.seri.push(v); return ub(n, v); };
  T.kalan = '';      /* yarım kalan satır bir sonraki okumaya */
  T.satirlar = () => { const s = T.kalan + String.fromCharCode(...T.seri); T.seri = []; const p = s.split('\r\n'); T.kalan = p.pop(); return p.filter(Boolean); };
  T.kayit = () => { const log = [], push = b.pushAudio; b.pushAudio = (buf, v) => { if (buf === b.audio.ta1) log.push(b.now, v); push.call(b, buf, v); };
    return () => { b.pushAudio = push; return coz(log); }; };
  T.yaz = t => b.serialIn(Array.from(t, c => c.charCodeAt(0)));
  T.duyur = (text, ortada) => { const e = AFSK.edges(AFSK.encode(text), {}), t = b.now, sure = e[e.length - 1];
    b.selIn.setEdges(e.map(x => t + Math.round(x * FCLK))); b.inputs.P5 |= 0x80;
    if (ortada) { b.run(FCLK * sure * 0.5); ortada(); b.run(FCLK * (sure * 0.5 + 0.05)); } else b.run(FCLK * (sure + 0.05));
    b.inputs.P5 &= ~0x80; };
  /* satır gönder, sn saniye çalıştır: { tx: çözülen paketler, cevap: TX: cevapları, ig: diğer seri satırları } */
  T.yolla = (satir, sn) => { T.satirlar(); const bitir = T.kayit(); T.yaz(satir); b.run(FCLK * (sn || 4)); const tx = bitir(), s = T.satirlar();
    return { tx, cevap: s.filter(x => x.startsWith('TX:')), ig: s.filter(x => !x.startsWith('TX:')) }; };
  return T;
}
const BAS = 'TA2APL-10>APIZCI,WIDE2-1:';
const temiz = r => r.every(x => !x.startsWith('[FCS]'));
const J = x => JSON.stringify(x);

const b = radio(ee => { P.aprsSet(ee, { cagri: 'ta2apl-10', enlem: '4052.00N', boylam: '03109.00E', yorum: 'x', tablo: '/', kod: '&', aralik: 0 });
  P.aprsAyarSet(ee, { tr: false, dg: false, ig: true }); });
aprsEkrani(b);
check('APRS ekranı', /APRS/.test(lcd(b)), lcd(b));
const S = istasyon(b);

/* ---- temel ---- */
const wx = '@041530z4052.00N/03109.00E_310/004g015t048r000p033P002h54b10132';
const dep = ';290649-01*290649z3419.62N\\02537.15EQM=3.8 AKDENIZ GIRIT ADASI ACIKLARI';
const uzun = '>' + 'x'.repeat(114);   // 115 bayt: sınır
const tamam = (r, bilgi) => r.tx.length === 1 && r.tx[0] === BAS + bilgi && J(r.cevap) === '["TX:OK"]';
const red = (r, c) => r.tx.length === 0 && J(r.cevap) === J(c ? ['TX:' + c] : []);
let r;
r = S.yolla('TX:' + wx + '\r\n');    check('WX paketi + TX:OK', tamam(r, wx), J(r));
r = S.yolla('TX:' + dep + '\n');     check('deprem nesnesi (LF ile) + TX:OK', tamam(r, dep), J(r));
r = S.yolla('TX:' + uzun + '\r\n');  check('115 bayt bilgi alanı', tamam(r, uzun), J(r.cevap));
r = S.yolla('TX:' + uzun + 'y\r\n'); check('116 bayt: gönderilmez, TX:HATA', red(r, 'HATA'), J(r));
r = S.yolla('TX:\r\n');              check('boş satır: TX:HATA', red(r, 'HATA'), J(r));
r = S.yolla('TX:abc\tdef\r\n');       check('kontrol karakteri: TX:HATA', red(r, 'HATA'), J(r));
r = S.yolla('XTX:>a\r\nTA:>b\r\ntx:>c\r\n'); check('başka satırlar: gönderilmez, cevap yok', red(r), J(r));
r = S.yolla('$GPRMC,123519,V,,,,,,,230394,,*00\r\nTX:>sonra\r\n'); check('GPS satırından sonra da çalışır', tamam(r, '>sonra'), J(r));
r = S.yolla('TX:>bir\r\n');          check('art arda tekrar', tamam(r, '>bir'), J(r));
{ S.satirlar(); S.duyur('TA1AA>APRS,WIDE1-1:>igate'); b.run(FCLK * 2); const s = S.satirlar();
  check('alma + IG seri çıkışı bozulmadı', J(s) === J(['TA1AA>APRS,WIDE1-1:>igate']), J(s)); }
r = S.yolla('TX:>son\r\n');          check('almadan sonra yine gönderir', tamam(r, '>son'), J(r));

/* ---- zor durumlar ---- */
/* kanal meşgulken bekler, boşalınca gönderir; cevap gönderimden sonra */
{ b.inputs.P5 |= 0x80; b.run(FCLK * 0.3); const r1 = S.yolla('TX:>mesgul\r\n');
  b.inputs.P5 &= ~0x80; const bitir = S.kayit(); b.run(FCLK * 4); const tx2 = bitir(), c2 = S.satirlar();
  check('kanal meşgulken göndermez, cevap da yok', r1.tx.length === 0 && r1.cevap.length === 0, J(r1));
  check('kanal boşalınca gönderir, sonra TX:OK', J(tx2) === J([BAS + '>mesgul']) && J(c2) === '["TX:OK"]', J(tx2) + J(c2)); }
/* paket alınırken gelen satır */
{ S.satirlar(); const bitir = S.kayit(); S.duyur('TA1BB>APRS,WIDE1-1:>alirken', () => S.yaz('TX:>ortada\r\n')); b.run(FCLK * 5);
  const tx = bitir(), s = S.satirlar(), c = s.filter(x => x.startsWith('TX:')), ig = s.filter(x => !x.startsWith('TX:'));
  check('alma sırasında satır: paketler sağlam', temiz(tx) && tx.every(x => x === BAS + '>ortada'), J(tx));
  check('alma sırasında satır: cevap gönderimle tutarlı', (tx.length === 1 && J(c) === '["TX:OK"]') || (tx.length === 0 && J(c) === '["TX:MESGUL"]'), J(tx) + J(c));
  check('alma sırasında satır: IG satırı ya tam ya hiç', ig.length === 0 || J(ig) === J(['TA1BB>APRS,WIDE1-1:>alirken']), J(ig)); }
/* art arda hızlı iki satır: ilki OK, ikincisi MESGUL */
r = S.yolla('TX:>ilk\r\nTX:>ikinci\r\n', 6);
check('hızlı iki satır: ilki gider, ikincisi TX:MESGUL', J(r.tx) === J([BAS + '>ilk']) && r.cevap.includes('TX:OK') && r.cevap.includes('TX:MESGUL') && r.cevap.length === 2, J(r));
/* satır toplanırken PTT tuşu */
{ S.satirlar(); const bitir = S.kayit(); S.yaz('TX:>yarim'); b.run(FCLK * 0.2); b.inputs.P4 = 0x7F; b.run(FCLK * 1.4); b.inputs.P4 = 0xFF; b.run(FCLK * 0.5);
  S.yaz('kalan\r\n'); b.run(FCLK * 4); const tx = bitir(), c = S.satirlar().filter(x => x.startsWith('TX:'));
  check('toplarken PTT: paketler sağlam, konum paketi gider, satır MESGUL', temiz(tx) && tx.some(x => x.startsWith('TA2APL-10>APIZCI,WIDE2-2:!4052.00N/03109.00E&')) && J(c) === '["TX:MESGUL"]', J(tx) + J(c)); }
/* uzun deneme: 30 satır, aralarda alınan paketler */
{ let gid = 0, bozuk = 0, alinan = 0, igs = []; const sorun = [];
  for (let i = 0; i < 30; i++) {
    const r = S.yolla('TX:>soak' + i + '\r\n'); igs.push(...r.ig);
    if (tamam(r, '>soak' + i)) gid++; else sorun.push(i + ':' + J(r));
    bozuk += r.tx.filter(x => x.startsWith('[FCS]')).length;
    if (i % 3 === 0) { S.duyur('TA1C' + String.fromCharCode(65 + (i % 26)) + '>APRS:>rx' + i); b.run(FCLK * 2); alinan++; igs.push(...S.satirlar()); }
  }
  check('uzun deneme: bozuk paket yok', bozuk === 0, bozuk + ' bozuk');
  check('uzun deneme: 30 satırın hepsi gitti, hepsine TX:OK', gid === 30, gid + '/30 ' + sorun.slice(0, 2).join(' '));
  check('uzun deneme: alınan paketlerin hepsi IG\'ye çıktı', igs.length === alinan && igs.every(x => /^TA1C.>APRS:>rx\d+$/.test(x)), igs.length + '/' + alinan); }
/* APRS menüsünden çıkıp girince */
{ S.yaz('TX:>menu\r\n'); keys(b, 'm'); b.run(FCLK * 3); const ek = lcd(b);
  for (let k = 0; k < 12 && lcd(b) !== 'APRS    '; k++) keys(b, 'm'); keys(b, 's'); b.run(FCLK * 4); S.satirlar();
  const r = S.yolla('TX:>geri\r\n'); check('menüden çıkıp dönünce gönderir', r.tx.length >= 1 && temiz(r.tx) && r.tx[r.tx.length - 1] === BAS + '>geri' && r.cevap.includes('TX:OK'), ek + ' ' + J(r)); }

/* digipeater ve otomatik beacon (10 s) açıkken: MESGUL alan satır tekrar gönderilince hepsi gider */
{ const c = radio(ee => { P.aprsSet(ee, { cagri: 'ta2apl-10', enlem: '4052.00N', boylam: '03109.00E', yorum: 'oto', tablo: '/', kod: '&', aralik: 10 });
    P.aprsAyarSet(ee, { tr: true, dg: true, ig: true }); });
  aprsEkrani(c); const C = istasyon(c);
  let tx = 0, oto = 0, digi = 0, bozuk = 0, mesgul = 0, cevapsiz = 0; const diger = [], igs = [], t0 = c.now;
  const bitir = C.kayit();
  for (let i = 0; i < 12; i++) {
    let ok = false;
    for (let deneme = 0; deneme < 4 && !ok; deneme++) {
      C.yaz('TX:>g' + i + '\r\n'); let c1 = [];
      for (let t = 0; t < 40 && !c1.length; t++) { c.run(FCLK * 0.1); const s = C.satirlar(); igs.push(...s.filter(x => !x.startsWith('TX:'))); c1 = s.filter(x => x.startsWith('TX:')); }
      if (J(c1) === '["TX:OK"]') ok = true; else if (J(c1) === '["TX:MESGUL"]') { mesgul++; c.run(FCLK * 1); } else cevapsiz++;
    }
    if (i % 2 === 0) C.duyur('TA1D' + String.fromCharCode(65 + i) + '>APRS,WIDE2-2:>d' + i);
    c.run(FCLK * 3); igs.push(...C.satirlar().filter(x => !x.startsWith('TX:')));
  }
  for (const f of bitir()) {
    if (f.startsWith('[FCS]')) bozuk++;
    else if (/^TA2APL-10>APIZCI,WIDE2-1:>g\d+$/.test(f)) tx++;
    else if (f.startsWith('TA2APL-10>APATAR,WIDE2-2:!4052.00N/03109.00E&oto')) oto++;
    else if (/^TA1D.>APRS,TA2APL-10\*,WIDE2-1:>d\d+$/.test(f)) digi++;
    else diger.push(f);
  }
  check('digi + beacon açıkken: bozuk ya da beklenmedik paket yok', bozuk === 0 && diger.length === 0, bozuk + ' bozuk ' + J(diger.slice(0, 2)));
  check('digi + beacon açıkken: tekrar denemeyle 12 satırın hepsi gitti', tx === 12 && cevapsiz === 0, tx + '/12, ' + mesgul + ' MESGUL, ' + cevapsiz + ' cevapsız');
  const sn = (c.now - t0) / FCLK, bek = Math.floor(sn / 10);
  check('digi + beacon açıkken: digi ve beacon (10 s) da çalışıyor', digi === 6 && oto >= bek - 1, 'digi ' + digi + '/6, beacon ' + oto + ' (' + sn.toFixed(0) + ' s, ~' + bek + ' beklenir)');
  check('digi + beacon açıkken: IG satırları cevaplarla karışmadı', igs.length === 6 && igs.every(x => /^TA1D.>APRS,WIDE2-2:>d\d+$/.test(x)), J(igs.slice(0, 3))); }

console.log(fails ? fails + ' HATA' : 'hepsi geçti');
process.exit(fails ? 1 : 0);
