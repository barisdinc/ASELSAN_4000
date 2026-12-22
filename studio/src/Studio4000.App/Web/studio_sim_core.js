/* board.js'i bayt bayt konuşulan bir telsize çevirir. uygulama da testler de bunu kullanıyor.
 * io: baytları ver, ms kadar yürüt. stop varsa telsiz çerçeveyi bitirince döner */
(function (root) {
'use strict';
const B = root.Board || (typeof require !== 'undefined' ? require(root.__studioSimDir + '/board.js') : null);
const U = root.Updater || (typeof require !== 'undefined' ? require(root.__studioSimDir + '/updater.js') : null);
const hex2 = v => (v < 16 ? '0' : '') + v.toString(16);
const unhex = s => { const r = []; for (let i = 0; i + 1 < s.length; i += 2) r.push(parseInt(s.substr(i, 2), 16)); return r; };

class SimCore {
  boot(hexText, eeHex) {
    const b = new B.Board(B.parseHex(hexText));
    b.eeprom.mem.set(eeHex ? Uint8Array.from(unhex(eeHex)) : B.defaultEeprom());
    this.b = b; this.out = []; this.frames = 0;
    this.parser = new U.FrameParser(() => { this.frames++; });
    b.onSerial = v => { this.out.push(v); this.parser.push(v); };
    this.bootSec = b.rom[0xE0E1] === 0x5C ? 8 : 2.5;   // yATOLYE ekranı olan geç açılıyor
    this.booted = 0;
    return { bootSec: this.bootSec, ver: String.fromCharCode(b.rom[0x10009], b.rom[0x1000A]) };
  }
  bootStep(sec) {
    const s = Math.min(sec, this.bootSec - this.booted);
    if (s > 0) { this.b.run(B.FCLK * s); this.booted += s; }
    return this.booted / this.bootSec;
  }
  io(writeHex, ms, stop) {
    const b = this.b;
    if (writeHex) b.serialIn(unhex(writeHex));
    const end = b.now + B.FCLK * ms / 1000, f0 = this.frames, slice = B.FCLK / 1000;
    if (stop) { while (b.now < end && this.frames === f0) b.run(Math.min(slice, end - b.now)); }
    else if (end > b.now) b.run(end - b.now);
    let o = ''; for (const v of this.out) o += hex2(v);
    this.out.length = 0;
    return { o, t: b.now / B.FCLK * 1000 };
  }
  eeprom() { let s = ''; for (const v of this.b.eeprom.mem) s += hex2(v); return s; }
  flash() { let s = ''; for (let a = 0; a < 0x20000; a++) s += hex2(this.b.rom[a]); return s; }
}

const api = { SimCore };
if (typeof module !== 'undefined' && module.exports) module.exports = api;
else root.StudioSim = new SimCore();
})(typeof window !== 'undefined' ? window : globalThis);
