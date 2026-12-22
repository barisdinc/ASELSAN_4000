/* p4000.js ile uygulama arasındaki köprü. kopya uygulamada durur, burası çizer, değişeni haber verir */
(function () {
  'use strict';
  const P = window.P4000, B = window.Board;
  const el = document.getElementById('p4'), empty = document.getElementById('empty');
  const hex2 = v => (v < 16 ? '0' : '') + v.toString(16);
  const toHex = a => { let s = ''; for (const v of a) s += hex2(v); return s; };
  const fromHex = s => { const r = new Uint8Array(s.length >> 1); for (let i = 0; i < r.length; i++) r[i] = parseInt(s.substr(2 * i, 2), 16); return r; };
  const toB64 = a => { let s = ''; for (const v of a) s += String.fromCharCode(v); return btoa(s); };
  const fromB64 = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
  const post = m => { try { window.chrome.webview.postMessage(m); } catch (e) { } };
  let work = null;
  P.injectCss(document);

  function render(editable) {
    empty.hidden = !!work;
    if (!work) { el.innerHTML = ''; return; }
    P.render(el, work, { editable, onChange: () => post({ t: 'change', hex: toHex(work) }) });
  }

  window.studio = {
    show(hex, editable) { work = hex ? fromHex(hex) : null; render(editable !== false); return true; },
    get() { return work ? toHex(work) : ''; },
    theme(t) { document.documentElement.setAttribute('data-theme', t); return true; },
    toP40(hex) { return toB64(P.toP40(fromHex(hex))); },
    p40Base(b64) { return P.p40Base(fromB64(b64)); },
    fromP40(b64, baseHex, setBase) {
      try { const r = P.fromP40(fromB64(b64), fromHex(baseHex), { setBase: !!setBase }); return { ee: toHex(r.ee), warnings: r.warnings, base: r.base }; }
      catch (e) { return { error: e.message }; }
    },
    target(workHex, eeHex) {
      const w = fromHex(workHex);
      const t = P.fromP40(P.toP40(w), fromHex(eeHex)).ee;
      if (P.aprsGecerli(w)) t.set(w.slice(P.APRS0, P.APRS0 + P.APRS_UZ + 2), P.APRS0);
      if (P.hizGecerli(w)) t.set(w.slice(P.HIZ0, P.HIZ0 + P.HIZ_UZ), P.HIZ0);
      return toHex(P.fixSums(t));
    },
    bandRange(hex) { return P.tabanSinir(fromHex(hex)); },
    rebase(hex, base) {
      const w = fromHex(hex), r = P.rebase(w, base);
      return r.ok ? { ee: toHex(w), count: r.sozcuk } : { errors: r.hatalar };
    },
    fixSums(hex) { return toHex(P.fixSums(fromHex(hex))); },
    defaultEeprom() { return toHex(B.defaultEeprom()); },
  };
  post({ t: 'ready' });
})();
