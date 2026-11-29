/* arac.js - yol boyunca hareket eden araç ve GPS alıcısı (DOM'suz; arac_ui.js ve test_arac.js kullanır).
 *   const a = new Arac(yol);          yol: { nokta: [[lat, lon], ...], hiz: [km/h, parça başına] }
 *   a.ilerle(dt)                      dt saniye (simülasyon zamanı) ilerlet
 *   a.lat, a.lon, a.v (m/s), a.yon (derece)
 *   nmea(a, ms, gecerli)              $GPRMC + $GPGGA (saniyede bir gönderilir)
 * Hız: parçanın yol hızı x çarpan (ya da sabit hız); viraj için yanal ivme sınırı, duracağı / yavaşlayacağı
 * yere önceden fren. Rotanın sonunda: 'dur', 'geri' (aynı yoldan döner), 'bastan' (başa ışınlanır). */
(function (g) {
'use strict';
const R = 6371000, RAD = Math.PI / 180;
const IVME = 1.6, FREN = 2.2, YANAL = 2.5, EN_YAVAS = 3;      // m/s², m/s², m/s², m/s (viraj tabanı)
function mesafe(a, b) {
  const x = Math.sin((b[0] - a[0]) * RAD / 2) ** 2 + Math.cos(a[0] * RAD) * Math.cos(b[0] * RAD) * Math.sin((b[1] - a[1]) * RAD / 2) ** 2;
  return 2 * R * Math.asin(Math.min(1, Math.sqrt(x)));
}
function yon(a, b) {
  const y = Math.sin((b[1] - a[1]) * RAD) * Math.cos(b[0] * RAD);
  const x = Math.cos(a[0] * RAD) * Math.sin(b[0] * RAD) - Math.sin(a[0] * RAD) * Math.cos(b[0] * RAD) * Math.cos((b[1] - a[1]) * RAD);
  return (Math.atan2(y, x) / RAD + 360) % 360;
}
function polylineCoz(s) {
  const out = []; let i = 0, la = 0, lo = 0;
  const oku = () => { let v = 0, k = 0, b; do { b = s.charCodeAt(i++) - 63; v |= (b & 31) << k; k += 5; } while (b >= 32); return v & 1 ? ~(v >> 1) : v >> 1; };
  while (i < s.length) { la += oku(); lo += oku(); out.push([la / 1e5, lo / 1e5]); }
  return out;
}
/* rotalar.js kaydı -> yol */
function rotaYol(r) { return { ad: r.ad, nokta: polylineCoz(r.cizgi), hiz: Array.from(r.hiz, c => (c.charCodeAt(0) - 48) * 5) }; }
/* OSRM yanıtı -> yol */
function osrmYol(j, ad) {
  if (!j || j.code !== 'Ok' || !j.routes || !j.routes[0]) throw new Error('yol bulunamadı');
  const r = j.routes[0], nokta = r.geometry.coordinates.map(c => [c[1], c[0]]);
  let hiz = [].concat(...r.legs.map(l => l.annotation.speed)).map(v => Math.max(10, Math.min(150, v * 3.6)));
  if (hiz.length !== nokta.length - 1) hiz = nokta.slice(1).map(() => 50);
  return { ad, nokta, hiz };
}
class Arac {
  constructor(yol, o) {
    o = o || {};
    this.sonu = o.sonu || 'geri'; this.carpan = o.carpan || 1; this.sabit = o.sabit || 0;
    this.dur = false; this.kur(yol);
  }
  kur(yol) {
    const p = [], h = [];                                   // üst üste binen noktaları at
    yol.nokta.forEach((q, i) => { if (!p.length || mesafe(p[p.length - 1], q) > 0.2) { if (p.length) h.push(yol.hiz[i - 1]); p.push(q); } });
    if (p.length < 2) throw new Error('rota çok kısa');
    this.ham = p; this.hamHiz = h; this.ters = false; this.toplam = 0; this.yol = 0; this.v = 0; this.bitti = false;
    this.yuru(p, h);
  }
  yuru(p, h) {
    this.p = p; this.h = h; this.s = [0];
    for (let i = 1; i < p.length; i++) this.s.push(this.s[i - 1] + mesafe(p[i - 1], p[i]));
    this.uz = this.s[this.s.length - 1];
    this.viraj = p.map((q, i) => {                          // köşenin güvenli hızı
      if (!i || i === p.length - 1) return Infinity;
      let d = Math.abs(yon(p[i - 1], q) - yon(q, p[i + 1])); if (d > 180) d = 360 - d;
      if (d < 8) return Infinity;
      const l = Math.min(this.s[i] - this.s[i - 1], this.s[i + 1] - this.s[i], 60);
      return Math.max(EN_YAVAS, Math.sqrt(YANAL * Math.max(l, 8) / (2 * Math.tan(Math.min(d, 170) * RAD / 2))));
    });
    this.x = 0; this.i = 0; this.konumla();
  }
  konumla() {
    const a = this.p[this.i], b = this.p[this.i + 1], l = this.s[this.i + 1] - this.s[this.i], t = l ? Math.min(1, (this.x - this.s[this.i]) / l) : 0;
    this.lat = a[0] + (b[0] - a[0]) * t; this.lon = a[1] + (b[1] - a[1]) * t; this.yon = yon(a, b);
  }
  parcaHiz(i) { return (this.sabit || this.h[i] * this.carpan) / 3.6; }
  /* şu an izin verilen hız: parça hızı ve ilerideki her sınıra (viraj, yavaş parça, son) frenle inilebilecek hız */
  hedef() {
    if (this.dur || this.bitti) return 0;
    let v = this.parcaHiz(this.i);
    const bak = this.v * this.v / (2 * FREN) + this.v + 20;
    for (let k = this.i + 1; k < this.p.length; k++) {
      const d = this.s[k] - this.x; if (d > bak) break;
      let sinir = k === this.p.length - 1 ? (this.sonu === 'bastan' ? Infinity : 0) : Math.min(this.viraj[k], this.parcaHiz(k));
      if (sinir < Infinity) v = Math.min(v, Math.sqrt(sinir * sinir + 2 * FREN * 0.85 * Math.max(0, d)));
    }
    return v;
  }
  ilerle(dt) {
    for (let kalan = dt; kalan > 1e-9;) { const d = Math.min(0.1, kalan); kalan -= d; this.adim(d); }
  }
  adim(dt) {
    const h = this.hedef();
    this.v = h > this.v ? Math.min(h, this.v + IVME * dt) : Math.max(h, this.v - FREN * 1.6 * dt);
    if (this.bitti) { this.v = 0; return; }
    const kalan = this.uz - this.x;
    if (!this.dur && this.sonu !== 'bastan' && this.v < 0.5 && kalan > 0.5) this.v = 0.5;   // son metrelerde sürün
    const d = Math.min(this.v * dt, kalan); this.x += d; this.toplam += d;
    while (this.i < this.p.length - 2 && this.x >= this.s[this.i + 1]) this.i++;
    this.konumla();
    if (this.uz - this.x <= 0.5) this.sonda();
  }
  sonda() {
    if (this.sonu === 'dur') { this.bitti = true; this.v = 0; return; }
    if (this.sonu === 'bastan') { const v = this.v; this.yuru(this.ham, this.hamHiz); this.v = v; return; }
    this.ters = !this.ters; this.v = 0;
    this.yuru(this.ters ? this.ham.slice().reverse() : this.ham, this.ters ? this.hamHiz.slice().reverse() : this.hamHiz);
  }
}
/* ---------------------------------------------------------------- GPS alıcısı */
function koord(v, enlem) {
  let m = Math.round(Math.abs(v) * 600000); const d = Math.floor(m / 600000); m -= d * 600000;     // 0,0001 dakika
  return String(d).padStart(enlem ? 2 : 3, '0') + (m / 10000).toFixed(4).padStart(7, '0') + ',' + (enlem ? (v < 0 ? 'S' : 'N') : (v < 0 ? 'W' : 'E'));
}
function cumle(s) { let c = 0; for (const ch of s) c ^= ch.charCodeAt(0); return '$' + s + '*' + c.toString(16).toUpperCase().padStart(2, '0') + '\r\n'; }
function nmea(a, ms, gecerli) {
  const t = new Date(ms), iki = n => String(n).padStart(2, '0');
  const saat = iki(t.getUTCHours()) + iki(t.getUTCMinutes()) + iki(t.getUTCSeconds()) + '.00', gun = iki(t.getUTCDate()) + iki(t.getUTCMonth() + 1) + iki(t.getUTCFullYear() % 100);
  if (!gecerli) return cumle('GPRMC,' + saat + ',V,,,,,,,' + gun + ',,,N') + cumle('GPGGA,' + saat + ',,,,,0,00,99.99,,,,,,');
  const k = koord(a.lat, true) + ',' + koord(a.lon, false);
  return cumle('GPRMC,' + saat + ',A,' + k + ',' + (a.v * 3.6 / 1.852).toFixed(2) + ',' + a.yon.toFixed(1) + ',' + gun + ',,,A') +
    cumle('GPGGA,' + saat + ',' + k + ',1,08,1.0,100.0,M,0.0,M,,');
}
/* "...:!4050.63N/03109.39E>..." -> [lat, lon] ya da null */
function paketKonum(s) {
  const m = /:[!=](\d\d)(\d\d\.\d\d)([NS]).(\d{3})(\d\d\.\d\d)([EW])/.exec(s); if (!m) return null;
  return [(+m[1] + m[2] / 60) * (m[3] === 'S' ? -1 : 1), (+m[4] + m[5] / 60) * (m[6] === 'W' ? -1 : 1)];
}
const api = { Arac, mesafe, yon, polylineCoz, rotaYol, osrmYol, nmea, koord, paketKonum };
if (typeof module !== 'undefined' && module.exports) module.exports = api; else g.AracSim = api;
})(typeof globalThis !== 'undefined' ? globalThis : this);
