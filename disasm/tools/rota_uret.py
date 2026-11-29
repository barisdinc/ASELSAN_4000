#!/usr/bin/env python3
"""rota_uret.py - simülatördeki araç için yol boyunca rotalar (sim/rotalar.js).

    python3 tools/rota_uret.py > sim/rotalar.js              (OSRM deneme sunucusundan indirir)
    python3 tools/rota_uret.py klasor > sim/rotalar.js       (klasor/<kimlik>.json: önceden indirilmiş)

Yollar ve yol hızları: © OpenStreetMap katkıda bulunanlar (ODbL), rota OSRM. Çizgi 4 m hatayla
sadeleştirilir; "cizgi" Google polyline biçimi (1e-5 derece), "hiz" parça başına bir karakter
(kod - 48) x 5 km/h.
"""
import json
import math
import os
import sys
import time
import urllib.request

ROTALAR = [
    ('ankara', 'Ankara şehir içi (Anıtkabir – Kızılay – Macunköy)', '32.8370,39.9253;32.8597,39.9208;32.8541,39.8990;32.7780,39.9660'),
    ('istanbul', 'İstanbul (Kadıköy – 15 Temmuz Köprüsü – Taksim)', '29.0250,40.9900;29.0070,41.0430;28.9770,41.0370'),
    ('duzce', 'Düzce – Bolu (otoyol, Bolu Dağı)', '31.1565,40.8438;31.6110,40.7350'),
    ('polatli', 'Ankara – Polatlı (şehirler arası)', '32.7600,39.9100;32.1470,39.5840'),
    ('cankiri-ankara', 'Çankırı – Ankara', '33.616833,40.609000;32.8541,39.9208'),
    ('cankiri-istanbul', 'Çankırı – İstanbul', '33.616833,40.609000;29.0250,40.9900'),
    ('datca', 'Marmaris – Datça (virajlı)', '28.2740,36.8550;27.6870,36.7270'),
]
URL = 'https://router.project-osrm.org/route/v1/driving/%s?overview=full&geometries=geojson&annotations=speed'


def getir(kimlik, noktalar):
    if len(sys.argv) > 1:
        return json.load(open(os.path.join(sys.argv[1], kimlik + '.json')))
    time.sleep(2)
    istek = urllib.request.Request(URL % noktalar, headers={'User-Agent': 'generic-client'})
    return json.load(urllib.request.urlopen(istek, timeout=60))


def uzak(p, a, b):
    k = math.cos(math.radians(a[1])) * 111195
    f = lambda q: ((q[0] - a[0]) * k, (q[1] - a[1]) * 111195)
    (x, y), (u, v) = f(p), f(b)
    n = u * u + v * v
    t = max(0, min(1, (x * u + y * v) / n)) if n else 0
    return math.hypot(x - t * u, y - t * v)


def sade(c, i, j, tut):
    if j - i < 2:
        return
    m = max(range(i + 1, j), key=lambda k: uzak(c[k], c[i], c[j]))
    if uzak(c[m], c[i], c[j]) > 4:
        tut.add(m)
        sade(c, i, m, tut)
        sade(c, m, j, tut)


def polyline(c):
    out, px, py = [], 0, 0
    for lon, lat in c:
        y, x = round(lat * 1e5), round(lon * 1e5)
        for d in (y - py, x - px):
            d = ~(d << 1) if d < 0 else d << 1
            while d >= 32:
                out.append(chr((32 | d & 31) + 63))
                d >>= 5
            out.append(chr(d + 63))
        py, px = y, x
    return ''.join(out)


sys.setrecursionlimit(10000)
liste = []
for kimlik, ad, noktalar in ROTALAR:
    r = getir(kimlik, noktalar)['routes'][0]
    c = r['geometry']['coordinates']
    h = [max(2, min(30, round(v * 3.6 / 5))) for leg in r['legs'] for v in leg['annotation']['speed']]
    assert len(h) == len(c) - 1
    tut = {0, len(c) - 1} | {i for i in range(1, len(h)) if h[i] != h[i - 1]}
    uc = sorted(tut)
    for a, b in zip(uc, uc[1:]):
        sade(c, a, b, tut)
    idx = sorted(tut)
    liste.append({'kimlik': kimlik, 'ad': ad, 'cizgi': polyline([c[i] for i in idx]), 'hiz': ''.join(chr(48 + h[i]) for i in idx[:-1])})
print('/* rotalar.js - tools/rota_uret.py üretir, elle değiştirmeyin.')
print(' * Yollar: © OpenStreetMap katkıda bulunanlar (ODbL), rota OSRM. */')
print("(function (g) { const R = [")
for r in liste:
    print('  ' + json.dumps(r, ensure_ascii=False) + ',')
print("];\nif (typeof module !== 'undefined' && module.exports) module.exports = R; else g.ROTALAR = R; })(typeof globalThis !== 'undefined' ? globalThis : this);")
