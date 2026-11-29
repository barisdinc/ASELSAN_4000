/* arac_ui.js - simülatördeki "Araç (GPS)" sekmesi: yol boyunca giden araç, seri porta (UART0) bağlı GPS gibi
 * saniyede bir (simülasyon zamanı) NMEA gönderir; telsizin gönderdiği APRS paketleri çözülüp haritada gösterilir. */
(function () {
'use strict';
const $ = id => document.getElementById(id), A = window.AracSim, FCLK = window.Board.FCLK;
let arac = null, yol = null, calisiyor = false, oncekiT = 0, sonNmea = 0, t0ms = Date.now(), tahta = null, sonCumle = '', cizT = 0;
let paketler = [], taLog = [], taSon = 0, noktalar = [], sec = false, hazirla = 0;
const sn = t => t / FCLK, tr = (v, n) => v.toFixed(n).replace('.', ',');
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');

/* ---------------- harita (Leaflet yoksa SVG çizim) */
let harita = null, izYol = null, izArac = null, izNokta = null, katPaket = null;
function haritaKur() {
  if (harita || !$('tab-arac').classList.contains('active')) return;
  if (!window.L) { svgCiz(); return; }
  harita = L.map('aracHarita');
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 18, attribution: '© OpenStreetMap · rota OSRM' }).addTo(harita);
  katPaket = L.layerGroup().addTo(harita); izNokta = L.layerGroup().addTo(harita);
  harita.on('click', e => { if (!sec) return; noktalar.push([e.latlng.lat, e.latlng.lng]); L.circleMarker(e.latlng, { radius: 6, color: '#b7791f' }).addTo(izNokta); $('aracRotaBul').disabled = noktalar.length < 2; durumYaz(noktalar.length + ' nokta seçildi'); });
  yolCiz(true); paketler.forEach(paketCiz);
}
function yolCiz(ortala) {
  if (!yol) return;
  if (!harita) { svgCiz(); return; }
  if (izYol) izYol.remove();
  izYol = L.polyline(yol.nokta, { color: '#2f6fdb', weight: 4, opacity: .65 }).addTo(harita);
  if (!izArac) izArac = L.marker([0, 0], { icon: L.divIcon({ className: '', html: '<div id="aracOk">▲</div>', iconSize: [24, 24], iconAnchor: [12, 12] }), zIndexOffset: 1000 }).addTo(harita);
  if (ortala) harita.fitBounds(izYol.getBounds(), { padding: [20, 20] });
  aracCiz();
}
function aracCiz() {
  if (!arac) return;
  if (!harita) { svgCiz(); return; }
  izArac.setLatLng([arac.lat, arac.lon]);
  const ok = $('aracOk'); if (ok) ok.style.transform = 'rotate(' + arac.yon.toFixed(0) + 'deg)';
  if ($('aracTakip').checked && calisiyor && !harita.getBounds().pad(-0.2).contains([arac.lat, arac.lon])) harita.panTo([arac.lat, arac.lon], { animate: false });
}
function paketCiz(p) { if (harita && p.k) L.circleMarker(p.k, { radius: 6, color: '#c8372d', fillOpacity: .8 }).bindPopup('#' + p.no + ' · ' + tr(p.t, 1) + ' s<br><code>' + esc(p.s) + '</code>').addTo(katPaket); }
function svgCiz() {                                        // internetsiz: yalnız yol, araç ve paketler
  if (!yol || !arac) return;
  const W = 800, H = 340, la = yol.nokta.map(q => q[0]), lo = yol.nokta.map(q => q[1]), kx = Math.cos(la[0] * Math.PI / 180);
  const a0 = Math.min(...la), a1 = Math.max(...la), o0 = Math.min(...lo), o1 = Math.max(...lo), k = Math.min((W - 30) / Math.max(1e-6, (o1 - o0) * kx), (H - 30) / Math.max(1e-6, a1 - a0));
  const xy = q => [(15 + (q[1] - o0) * kx * k).toFixed(1), (H - 15 - (q[0] - a0) * k).toFixed(1)], c = (q, r, f) => { const [x, y] = xy(q); return '<circle cx="' + x + '" cy="' + y + '" r="' + r + '" fill="' + f + '"/>'; };
  $('aracHarita').innerHTML = '<svg viewBox="0 0 ' + W + ' ' + H + '" style="width:100%;height:100%"><polyline fill="none" stroke="var(--accent)" stroke-width="3" points="' + yol.nokta.map(q => xy(q).join(',')).join(' ') + '"/>' +
    paketler.filter(p => p.k).map(p => c(p.k, 5, 'var(--bad)')).join('') + c([arac.lat, arac.lon], 7, 'var(--good)') + '</svg>';
}

/* ---------------- rota */
function durumYaz(s) { $('aracDurum').textContent = s; }
function yolKur(y) {
  yol = y; arac = new A.Arac(y, { sonu: $('aracSonu').value }); hizAl();
  yolCiz(true); gosterge(true);
  durumYaz(y.ad + ' · ' + tr(arac.uz / 1000, 1) + ' km');
}
function hizAl() {
  if (!arac) return;
  const m = $('aracHizTur').value;
  arac.sabit = m === 'sabit' ? +$('aracHiz').value : 0; arac.carpan = m === 'sabit' ? 1 : +m;
  $('aracHiz').disabled = m !== 'sabit'; $('aracHizV').textContent = m === 'sabit' ? $('aracHiz').value + ' km/h' : '';
  arac.sonu = $('aracSonu').value; arac.bitti = false;
}
window.ROTALAR.forEach((r, i) => { const o = document.createElement('option'); o.value = i; o.textContent = r.ad; $('aracRota').appendChild(o); });
$('aracRota').onchange = () => { if ($('aracRota').value !== 'ozel') yolKur(A.rotaYol(window.ROTALAR[+$('aracRota').value])); };
['aracHizTur', 'aracHiz', 'aracSonu'].forEach(id => $(id).oninput = hizAl);
$('aracSec').onclick = () => {
  if (!harita) return durumYaz('Haritadan seçim için internet (Leaflet) gerekir; hazır rotalar internetsiz çalışır.');
  sec = !sec; noktalar = []; izNokta.clearLayers(); $('aracRotaBul').disabled = true;
  $('aracSec').textContent = sec ? 'Seçimi bırak' : 'Haritadan rota seç';
  durumYaz(sec ? 'Haritada sırayla başlangıç, (ara noktalar) ve varışa tıklayın, sonra Rotayı bul.' : '');
};
$('aracRotaBul').onclick = async () => {
  $('aracRotaBul').disabled = true; durumYaz('rota aranıyor…');
  try {
    const u = 'https://router.project-osrm.org/route/v1/driving/' + noktalar.map(q => q[1].toFixed(5) + ',' + q[0].toFixed(5)).join(';') + '?overview=full&geometries=geojson&annotations=speed';
    const y = A.osrmYol(await (await fetch(u)).json(), 'Seçilen rota');
    let o = $('aracRota').querySelector('[value=ozel]'); if (!o) { o = document.createElement('option'); o.value = 'ozel'; o.textContent = 'Haritadan seçilen rota'; $('aracRota').appendChild(o); }
    $('aracRota').value = 'ozel'; sec = false; $('aracSec').textContent = 'Haritadan rota seç'; izNokta.clearLayers(); yolKur(y);
  } catch (e) { durumYaz('Rota bulunamadı: ' + e.message); $('aracRotaBul').disabled = noktalar.length < 2; }
};

/* ---------------- çalıştırma */
$('aracBasla').onclick = () => { calisiyor = !calisiyor; $('aracBasla').textContent = calisiyor ? 'GPS bağlantısını kes' : 'GPS\'i bağla ve sür'; oncekiT = 0; if (calisiyor && arac.bitti) yolKur(yol); };
$('aracDur').onclick = () => { arac.dur = !arac.dur; $('aracDur').textContent = arac.dur ? 'Yola devam' : 'Aracı durdur'; };
$('aracTemizle').onclick = () => { paketler = []; if (katPaket) katPaket.clearLayers(); paketListe(); };
$('aracHazirla').onclick = () => {
  const b = window.sim.board, P = window.P4000; if (!b) return;
  const ee = b.eeprom.mem, a = P.aprsGet(ee), z = P.hizGet(ee);
  if (!confirm('Simülatördeki EEPROM: APRS TR açık, DG ve IG kapalı' + (a.aralik ? '' : ', aralık 300 s') + (z.kademe.length ? '' : ', örnek hız kademeleri') + '; telsiz yeniden başlatılır. Devam?')) return;
  trackerAyarla(ee); window.sim.boot(true); window.sim.eepromKaydet();
};
function trackerAyarla(ee) {
  const P = window.P4000, a = P.aprsGet(ee), z = P.hizGet(ee);
  P.aprsSet(ee, { aralik: a.aralik || 300, kod: a.gecerli ? a.kod : '>' });
  if (!z.kademe.length) P.hizSet(ee, { mesafe: z.mesafe, kademe: P.HIZ_ORNEK });
  P.aprsAyarSet(ee, { tr: true, dg: false, ig: false });
}
/* app.js ana döngüsünden, her 5 ms'lik simülasyon diliminde */
function tik(b, guncelleme) {
  if (b !== tahta) {                                        // yeni kart: zaman sıfırdan, gönderilen sesi dinle
    tahta = b; oncekiT = 0; sonNmea = 0; taLog = [];
    const push = b.pushAudio;
    b.pushAudio = function (buf, v) { if (buf === b.audio.ta1) { taLog.push(b.now, v); taSon = b.now; if (taLog.length > 60000) taLog.splice(0, 30000); } return push.call(b, buf, v); };
  }
  if (taLog.length && b.now - taSon > FCLK * 0.25) {         // gönderim bitti: paketi çöz
    const l = taLog; taLog = [];
    if (l.length > 2000) for (const f of window.AFSK.decode(l, FCLK)) if (f.fcsOk) paketGeldi(f.text, l[0]);
  }
  if (!calisiyor || !arac || guncelleme) { oncekiT = 0; return; }
  if (!oncekiT) { oncekiT = b.now; sonNmea = b.now; return; }
  if (b.now - sonNmea < FCLK) return;
  sonNmea += FCLK; arac.ilerle((b.now - oncekiT) / FCLK); oncekiT = b.now;
  const m = $('gpsSinyal').value;
  if (m === 'yok') { sonCumle = '(GPS sessiz)'; return; }
  sonCumle = A.nmea(arac, t0ms + sn(b.now) * 1000, m === 'var');
  if (b.uart[0].rxq.length < 400) b.serialIn(Array.from(sonCumle, c => c.charCodeAt(0)));
}
function paketGeldi(s, t) {
  const k = A.paketKonum(s), o = paketler[paketler.length - 1], p = { no: (o ? o.no : 0) + 1, t: sn(t), s, k, v: arac && calisiyor ? arac.v * 3.6 : null };
  if (o) { p.dt = p.t - o.t; p.dd = k && o.k ? A.mesafe(k, o.k) / 1000 : null; }
  paketler.push(p); if (paketler.length > 300) paketler.shift();
  paketCiz(p); paketListe();
}
function paketListe() {
  $('aracPaket').innerHTML = paketler.slice(-60).reverse().map(p => '<tr><td>' + p.no + '</td><td>' + tr(p.t, 1) + '</td><td>' + (p.dt >= 0 ? tr(p.dt, 1) : '—') + '</td><td>' + (p.dd != null ? tr(p.dd, 2) : '—') + '</td><td>' + (p.v === null ? '—' : p.v.toFixed(0)) + '</td><td class="mono">' + esc(p.s) + '</td></tr>').join('');
  $('aracPaketN').textContent = paketler.length;
}
/* telsizin içi: AT V0-36 ve sonrası (ROM başlığı) */
function telsiz(b) {
  const r = b.rom, u = a => b.ram[a] | b.ram[a + 1] << 8, ok = r[0x10009] === 0x41 && r[0x1000A] === 0x54 && (r[0x10001] > 0 || r[0x10002] >= 36) && r[0x1948B] === 0x5C;
  if (!ok) return [['Telsiz', 'AT V0-36 ya da sonrası değil; hız / mesafe gösterilmez']];
  const f = b.ram[0x56F], gecerli = !!(b.ram[0x56E] & 2), hz = u(0x5A4), tr_ = b.ram[0x4ED] & 1, ar = u(0x4F0), acildi = u(0x5F8) === 0xA55A;
  if (!acildi) return [['Telsiz', 'açılıyor']];
  const o = [['GPS konumu', gecerli ? 'geçerli (' + b.ram[0x4EF] + ' s önce)' : 'yok'], ['APRS TR / DG / IG', [1, 2, 4].map(x => b.ram[0x4ED] & x ? '*' : '-').join(' / ')],
    ['Asıl aralık', ar ? ar + ' s' : 'kapalı: otomatik gönderim yok'], ['Hıza göre aralık', tr_ ? (hz ? hz + ' s' : 'kademe yok, asıl aralık') : 'APRS TR kapalı'],
    ['Sayaç', u(0x4F2) + ' s' + (f & 8 ? ' (ilk paket)' : '') + (f & 4 ? ' · mesafe doldu' : '') + (b.ram[0x131] === 1 ? ' · 30 s boşluk bekleniyor' : '')]];
  if (gecerli && f & 1) {
    const i24 = a => b.ram[a] | b.ram[a + 1] << 8 | b.ram[a + 2] << 16, e = a => (i24(a) - 540000) / 6000, l = a => (i24(a) - 1080000) / 6000;
    o.push(['Son paketten uzaklık', tr(A.mesafe([e(0x7D5), l(0x7D8)], [e(0x7DB), l(0x7DE)]) / 1000, 2) + ' km (telsizin hesabındaki konumlar)']);
  }
  return o;
}
function gosterge(zorla) {
  const b = window.sim && window.sim.board; if (!b || !$('tab-arac').classList.contains('active')) return;
  const t = performance.now(); if (!zorla && t - cizT < 200) return; cizT = t;
  haritaKur(); if (!arac) return;
  const kv = [['Hız', '<span class="toneout">' + (arac.v * 3.6).toFixed(0) + ' km/h</span>'], ['Konum', arac.lat.toFixed(5) + ', ' + arac.lon.toFixed(5) + ' · yön ' + arac.yon.toFixed(0) + '°'],
    ['Yol', tr(arac.x / 1000, 2) + ' / ' + tr(arac.uz / 1000, 2) + ' km' + (arac.ters ? ' (dönüş)' : '') + (arac.bitti ? ' · varıldı' : '')], ['Yolun hızı', (arac.parcaHiz(arac.i) * 3.6).toFixed(0) + ' km/h']].concat(telsiz(b).map(x => [x[0], esc(x[1])]));
  $('aracKv').innerHTML = kv.map(x => '<div>' + x[0] + '</div><div>' + x[1] + '</div>').join('');
  $('aracNmea').textContent = calisiyor ? sonCumle : '(GPS bağlı değil)';
  aracCiz();
}
function goster() { haritaKur(); if (harita) { harita.invalidateSize(); if (izYol && !calisiyor) harita.fitBounds(izYol.getBounds(), { padding: [20, 20] }); } gosterge(true); }
window.AracUI = { tik, gosterge, goster, trackerAyarla, get paketler() { return paketler; }, get arac() { return arac; } };
yolKur(A.rotaYol(window.ROTALAR[0]));
/* index.html#tab=arac&aractest=1: tracker ayarla, GPS'i bağla, 150 s sür; sonuç body data-test */
if (/aractest=1/.test(location.hash)) setTimeout(() => {
  window.confirm = () => true; $('aracHazirla').click(); $('aracBasla').click();
  const b = window.sim.board;
  for (let i = 0; i < 150 * 200; i++) { b.run(FCLK / 200); tik(b, false); }
  gosterge(true);
  const kv = $('aracKv').textContent, ok = paketler.length >= 1 && paketler.every(p => p.k) && /GPS konumugeçerli/.test(kv) && /\* \/ - \/ -/.test(kv) && $('aracPaket').rows.length === paketler.length;
  document.body.dataset.test = (ok ? 'bitti ' : 'hata ') + paketler.length + ' | ' + kv;
}, 200);
})();
