/* simülatör sayfasına eklenir, sayfanın kendisine dokunmaz.
 * tema uygulamadan gelsin, uzman sekmeleri gizlensin, hazır olunca haber versin diye */
(function () {
  'use strict';
  const st = Object.assign({ theme: 'dark', expert: false }, window.__studio || {});
  const EXPERT_TABS = ['serial', 'io', 'dbg'];
  const post = m => { try { window.chrome.webview.postMessage(m); } catch (e) { } };

  function apply() {
    const root = document.documentElement;
    if (!root) return;
    root.setAttribute('data-theme', st.theme);
    root.classList.add('studio');
    root.classList.toggle('studio-basit', !st.expert);
    if (!st.expert) {
      const act = document.querySelector('#tabs button.active');
      if (act && EXPERT_TABS.includes(act.dataset.tab)) { const rf = document.querySelector('#tabs button[data-tab=rf]'); if (rf) rf.click(); }
    }
  }
  window.studioHost = { set(o) { Object.assign(st, o || {}); apply(); } };
  try { window.chrome.webview.addEventListener('message', e => window.studioHost.set(e.data)); } catch (e) { }
  apply();
  if (!document.documentElement) { const mo = new MutationObserver(() => { if (document.documentElement) { mo.disconnect(); apply(); } }); mo.observe(document, { childList: true }); }

  document.addEventListener('DOMContentLoaded', () => {
    const css = document.createElement('style');
    css.textContent =
      'html.studio #themeBtn, html.studio header a[href="yukle.html"], html.studio header a[href="eeprom.html"], html.studio header a[href="surumler.html"] { display: none !important; }' +
      EXPERT_TABS.map(t => 'html.studio-basit #tabs button[data-tab=' + t + ']').join(',') + ' { display: none !important; }';
    document.head.appendChild(css);
    apply();
    let n = 0;
    const t = setInterval(() => {
      const ok = window.sim && window.sim.board;
      if (ok || ++n > 600) {
        clearInterval(t);
        let k = 0;
        const w = setInterval(() => {
          const lcd = document.getElementById('lcdText'), txt = lcd ? lcd.textContent.trim() : '';
          const sec = ok && window.sim.board ? window.sim.board.now / 4032000 : 0;
          if (!ok || txt || sec > 3 || ++k > 150) { clearInterval(w); post({ t: ok ? 'ready' : 'timeout', lcd: txt }); }
        }, 100);
      }
    }, 100);
  });
  window.addEventListener('error', e => post({ t: 'error', msg: String(e.message) }));
})();
