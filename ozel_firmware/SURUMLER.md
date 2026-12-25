# Sürüm notları

*Bu dosya `ozel_firmware/degisiklikler.json`'dan üretilir (`make -C disasm sim`); elle değiştirmeyin.*
Aynı notlar sitede: [surumler.html](https://barisdinc.github.io/ASELSAN_4000/surumler.html); programlama sayfası firmware seçilince de gösterir.

## yATOLYE özel firmware'i (`YA4000S_FREKANS_YATOLYE.HEX`)

Güncel sürüm: **AT V0-37** (04.12.2026)

Orijinal YA4000S (AS V2-30) üzerine FREKANS (VFO) menüsü, APRS gönderme / alma, seçmeli çağrı kaldırıldı, açılışta 5 s yATOLYE.

### Özellikler

- **FREKANS (VFO) menüsü** (AT V0-1 ile geldi): Kanal tablosundan bağımsız alma ve gönderme frekansı, alma ve gönderme TKS (CTCSS) tonu tuşlarla girilir (tonlar V0-17 ile). Ekranda kanal numarası yerine VR (alma) / VT (gönderme); PTT'de gönderme frekansı görünür.
- **APRS gönderme** (AT V0-1 ile geldi): APRS menüsünde PTT ile ya da ayarlanan aralıkta (PTT'siz) 144,800 MHz'de 1200 baud konum paketi. Çağrı işareti, konum, simge, yorum ve aralık EEPROM'da (0x6E0); programlama sayfasının APRS sekmesinden düzenlenir.
- **APRS TR / DG / IG ayarları** (AT V0-24 ile geldi): Menüde APRS TR (tracker), APRS DG (digipeater), APRS IG (seri port / igate); 's' ile * / -. TR ya da DG açıkken aralıkla otomatik konum (ilk paket ~5 s'de). Yalnız TR açıkken normal kanalda arka plan tracker (30 s boşlukta 144,800; ilk paket ~10 s'de). DG açıkken cihaz tipi APATAR (digi konumu). EEPROM 0x733. TR ya da DG açıkken 1 uzun: konum paketini hemen gönder.
- **GPS konumu** (AT V0-26 ile geldi): Seri porttan $GPRMC; konum ~5 s'de bir güncellenir, paketlerde kullanılır; ekranda GPS.
- **Hıza ve yer değişimine göre gönderim** (AT V0-36 ile geldi): APRS TR açık ve GPS bağlıyken gönderim aralığı GPS hızına göre (4 kademe) ve son gönderilen konumdan 5 km (ayarlanabilir) uzaklaşınca paket. Programlama sayfası APRS sekmesi, EEPROM 0x734.
- **APRS alma: duyulan istasyonlar** (AT V0-6 ile geldi): APRS menüsündeyken çözülen paketin gönderen çağrı işareti ~4 s ekranda. Son 8 istasyon listesi: * bir eskiye, # bir yeniye.
- **APRS alma: istasyon konumu ve mesajı** (AT V0-22 ile geldi): Listede bir istasyon görünürken 's': enlem, boylam, mesaj (ilk 8 karakter), çağrı işareti sayfaları (8 s). Düz konum biçimleri; sıkıştırılmış ve Mic-E konumu çözülmez (Mic-E yorumu gösterilir).
- **APRS alma: seri port çıkışı** (AT V0-18 ile geldi): Çözülen her paket UART0'a (programlama kablosu, 9600 8N1) TNC2 satırı olarak yazılır. 160 baytı aşan paketlerin bilgi alanı kesilir.
- **Seri porttan APRS gönderme (TX:)** (AT V0-37 ile geldi): APRS ekranındayken seri porta gelen 'TX:<bilgi alanı>' satırı kendi çağrıyla (APIZCI,WIDE2-1) gönderilir; cevap TX:OK / TX:MESGUL / TX:HATA. Hava durumu, deprem nesnesi, telemetri, bülten gibi paketler bir bilgisayardan basılabilir. Bilgi alanı en çok 115 bayt.
- **APRS'te sessiz hoparlör** (AT V0-7 ile geldi): APRS menüsündeyken bip, uyarı ve hoparlör kapalı; alma çözücüsü çalışmaya devam eder.
- **APRS modunu hatırlama** (AT V0-4 ile geldi): Telsiz APRS menüsündeyken kapatılırsa açılışta yine APRS'te başlar (EEPROM 0x732).
- **Tarama** (AT V0-16 ile geldi): Orijinal tarama (LIST menüsü + p tuşu) çalışır; TKS'li kanallarda ton için daha uzun bekleme (ASELSAN V2-51 / V2-54'ten).
- **Sadeleştirilmiş firmware** (AT V0-1 ile geldi): Select-5 (CCIR / ZVEI / EEA) kodu ve '#' ile arama kaldırıldı; yer yeni özelliklere açıldı. Trunk, veri mesajı, ses yayın, yazıcı ve servis terminali de kapalı (V0-19 / V0-21). Yalnız Türkçe (V0-22). Parola, servis kodu ve RSSI göstergesi yok (V0-32).
- **Açılış ekranı ve sürüm** (AT V0-1 ile geldi): Açılışta 5 s yATOLYE, ardından AT V0-x sürüm numarası. Sürüm, tarih ve metin ROM başlığında; T4000 ve yükleme sayfası da gösterir.
- **Güç ve monitör tuşları** (AT V0-31 ile geldi): p kısa: güç yüksek / düşük (YUKSEK G / ALCAK G); p uzun (~1 s): tarama; q kısa: monitör (MONITOR* / MONITOR-).
- **VFO'yu hafıza kanalına kaydetme** (AT V0-33 ile geldi): VFO kuruluyken q ~1 s: KAYIT __, kanal numarası (1..99), s ile kaydet (TAMAM 05). Alma / gönderme frekansı, tonlar ve güç kanala yazılır; kanalın adı alma frekansı olur (145 5000). Başka tuş ya da 8 s bekleme iptal eder.

### Sürüm geçmişi

#### AT V0-37 · 04.12.2026 · gerçek telsizde denendi

- Yeni: Seri porttan APRS gönderme: APRS ekranındayken seri porta (9600 8N1) 'TX:<bilgi alanı>' satırı gelirse telsiz başına kendi çağrısını ve APIZCI,WIDE2-1 yolunu ekleyip paketi 144,800'de gönderir (ör. TX:@041530z4052.00N/03109.00E_310/004g015t048... hava durumu, TX:;290649-01*290649z3419.62N\02537.15EQM=3.8 ... deprem nesnesi). Bilgi alanı en çok 115 bayt, yazdırılabilir ASCII. Her satıra seriden cevap: TX:OK (gitti), TX:MESGUL (tampon doluydu, tekrar gönderin), TX:HATA (bozuk satır ya da verici açılmadı). Kanal doluyken bekler. Çağrı işareti dışarıdan verilemez.
- Düzeltme: Otomatik konum gönderimi, verici kapanırken (bir digi ya da kendi paketinden hemen sonra) istenirse istek ~3 s bekleyip düşüyordu; yoğun digi trafiğinde beaconların bir kısmı gitmiyordu. İstek artık telsiz almaya dönüp kanal ~300 ms boş kaldıktan sonra kurulur; başlamış bir paketin üstüne de basılmaz.

#### AT V0-36 · 29.11.2026 · yalnız simülatörde denendi

- Yeni: Hıza göre gönderim: APRS TR açık ve GPS bağlıyken aracın hızı GPS'ten okunur, gönderim aralığı hıza göre seçilir. Programlama sayfasının APRS sekmesinde en çok 4 hız kademesi (km/h ve üstü: saniye); en düşük kademenin altında ve GPS yokken asıl aralık.
- Yeni: Yer değişimine göre gönderim: son gönderilen konumdan 5 km uzaklaşınca (kuş uçuşu) aralık beklenmeden paket gider. Mesafe programlama sayfasından değişir (0,1 km adım, 0 = kapalı); bölüm yazılmamışsa 5 km. Ayarlar EEPROM 0x734.
- Düzeltme: GPS cümlesi gelirken (ve dakikada bir yeni konum beklenirken) gönderilen paket GPS yerine EEPROM'daki konumla gidebiliyordu; konum artık cümle tamamlanınca bir kerede değişir. GPS durumu açılışta sıfırlanır.
- Değişiklik: GPS konumu dakikada bir yerine ~5 s'de bir güncellenir; paket her zaman güncel konumla gider. GPS bir dakika konum vermezse yine EEPROM konumuna dönülür.
- Değişiklik: Asıl aralık 0 iken otomatik gönderim (hız ve mesafe kuralları da) kapalıdır.

#### AT V0-35 · 08.11.2026 · yalnız simülatörde denendi

- Yeni: 1 tuşunu ~1 s basılı tutunca konum paketi hemen gider (APRS TR ya da DG açıkken): normal ekranda herhangi bir kanaldayken APRS frekansına geçip gönderir ve döner, APRS ekranında doğrudan gönderir; ekranda APRS TX. Aralık 0 olsa da çalışır. 1'e kısa basış eskisi gibi kanal hanesidir.
- Düzeltme: AT V0-34'te arka plan tracker'ın ilk paket bayrağı APRS alma seri yazma durumuyla aynı RAM baytını kullanıyordu (açılışta ve menüde APRS ayarı değişince seri yazma durumu bozulabiliyordu); ayrı bayta taşındı.
- Değişiklik: Bekleyen digi paketi artık kendi paketimiz yüzünden iptal edilmez: ikisi aynı gönderimde, önce digi, ardından kendi paketimiz gider. Otomatik ve 1 gönderimi digi kararı / seri port yazımı bitene kadar bekler.

#### AT V0-34 · 08.11.2026 · yalnız simülatörde denendi

- Yeni: APRS DG açıkken telsiz kendi konumunu da yayınlar (APRS TR kapalı olsa da): aralık ayarlıysa her aralıkta, cihaz tipi APATAR olarak (digipeater konumu).
- Değişiklik: İlk otomatik APRS paketi artık bir aralık beklenmeden gider: APRS ekranına girdikten (telsiz APRS'te açıldıysa açılıştan) ~5 s sonra; sonrası yine her aralıkta.
- Değişiklik: Arka plan tracker'da ilk paket: telsiz açıldıktan ya da menüde APRS TR / DG / IG değiştirildikten sonra kanalda 5 s boşluk yeter (~10 s'de gider); sonraki paketler yine aralık + 30 s boşlukla.

#### AT V0-33 · 23.10.2026 · yalnız simülatörde denendi

- Yeni: VFO'yu hafıza kanalına kaydetme: FREKANS ile frekanslar ve tonlar ayarlandıktan sonra (FREKANS ekranında ya da normal ekranda) üçgen (q) tuşunu ~1 s basılı tutun. Ekranda KAYIT __; kanal numarasını yazın (KAYIT 05) ve s'ye basın, ekranda TAMAM 05. Alma ve gönderme frekansı, alma ve gönderme tonu ve p ile seçilen güç kanala yazılır; kanalın adı alma frekansı olur (145 5000). Başka bir tuş ya da 8 s bekleme iptal eder (IPTAL). VFO kurulu değilse VFO YOK.
- Değişiklik: Monitör artık q tuşu bırakılınca açılıp kapanır (uzun basış kanal kaydı için).

#### AT V0-32 · 22.10.2026 · yalnız simülatörde denendi

- Değişiklik: ALT MENU'den PAROLA kaldırıldı. Telsizde daha önce parola konduysa açılışta sorulmaz ve silinir; parola yüzünden kilitli kalan telsiz bu sürümle açılır.
- Değişiklik: Gizli servis kodu (PAROLA ekranından girilen 25970 / 10992 / 00000) ve onunla açılan MSR RSSI kalibrasyonu kaldırıldı. Kalibre edilmiş telsizde de sinyal gücü (-115dBm gibi) artık kanal adının yerine gösterilmez.

#### AT V0-31 · 22.10.2026 · yalnız simülatörde denendi

- Yeni: Daire (p) tuşu güç: kısa basış çıkış gücünü yüksek / düşük yapar, ekranda ~1,5 s YUKSEK G / ALCAK G. Normal ekranda, ayarlanmış FREKANS ekranında ve APRS ekranında çalışır.
- Yeni: Tarama artık p tuşunu ~1 s basılı tutarak başlar / durur; tarama sürerken kısa p de durdurur.
- Yeni: Üçgen (q) tuşu monitör: susturmayı devre dışı bırakır / devreye alır, ekranda MONITOR* / MONITOR-.
- Düzeltme: Menülerde q tuşu artık sonraki tuşları yutmuyor.

#### AT V0-29 · 22.10.2026 · yalnız simülatörde denendi

- Değişiklik: Kendi APRS paketlerimizin yolu WIDE2-2 (önceden WIDE1-1,WIDE2-1).

#### AT V0-28 · 22.10.2026 · yalnız simülatörde denendi

- Değişiklik: APRS frekansı telsizin bandına göre: VHF telsizde 144,800 MHz, UHF telsizde 432,500 MHz (APRS ekranı ve arka plan tracker). Bant EEPROM'daki bant tabanından (0x58C) anlaşılır.

#### AT V0-27 · 22.10.2026 · yalnız simülatörde denendi

- Yeni: Arka planda tracker: yalnız APRS TR açıkken (DG, IG kapalı) telsiz normal kanalında (ya da VFO frekansında) kalır, orayı dinler ve oradan konuşur. Beacon süresi dolunca kanal gözlenir; 30 s kesintisiz sinyal yoksa 144,800'e geçip tracker paketini gönderir (ekranda APRS TX) ve kanala döner.
- Değişiklik: APRS ekranında beacon kanalda sinyal varken beklenir, ilk boşlukta gider.
- Değişiklik: Digipeater açıkken kendi paketlerimizin cihaz tipi (hedef) APATAR, değilken APIZCI.
- Değişiklik: APRS ekranındaki 'APRS PTT' yazısı 'APRS AKT' (aktif; ekran 8 karakter).

#### AT V0-26 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: GPS: seri porta (programlama kablosu, 9600) bağlı bir GPS ya da programlama sayfasındaki GPS benzetimi $GPRMC gönderirse, APRS ekranındayken dakikada bir yeni konum alınır ve paketlerde EEPROM konumu yerine kullanılır; ekranda "GPS". GPS konumu yokken her saniye denenir; geçerli cümle gelmezse en geç iki dakikada EEPROM konumuna dönülür.
- Yeni: Programlama sayfası: seri izlemede harita ve GPS benzetimi (haritadan nokta, GÖNDER: saniyede bir $GPRMC + $GPGGA).
- Düzeltme: Tracker açık ve aralık ayarlıyken duyulan istasyonun ekranda kalma süresi ve digipeater'ın 30 s tekrar engeli / PTT zaman aşımı işlemiyordu (geçen süre sayacı sıfırlanıyordu).
- Değişiklik: APRS paket tamponu 160'tan 140 bayta indi (GPS'e yer): seri porta yazılan / detayı çıkarılan paketlerde bilgi alanının ilk ~124 baytı; tekrarlanan paket en çok 131 bayt.

#### AT V0-25 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: APRS digipeater (APRS DG açıkken, APRS ekranında): WIDE1-1 → ÇAĞRIM*, WIDE2-2 → ÇAĞRIM*,WIDE2-1, WIDE2-1 → ÇAĞRIM,WIDE2*, doğrudan çağrımız → ÇAĞRIM*. Kendi paketimiz, bizden geçmiş paket, başka yollar (WIDE3-3 …) ve son 30 s'de tekrarlanan aynı paket tekrarlanmaz. IG açıksa paket önce duyulduğu haliyle seri porta yazılır.
- Değişiklik: Kendi gönderimimiz (PTT / tracker) bekleyen digi paketini iptal eder; verici ~3 s'de açılmazsa digi paketi bırakılır.

#### AT V0-24 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: Menüde APRS'ten sonra APRS TR (tracker: otomatik konum paketi), APRS DG (digipeater) ve APRS IG (igate: duyulan paketleri seri porta yaz) öğeleri. Başlıkta '*' açık, '-' kapalı; 's' ile değişir. Ayarlar EEPROM 0x733'te kalıcı; programlama sayfasının APRS sekmesinden de değişir. Özellikler APRS ekranında çalışır.
- Yeni: Programlama sayfası: giden / gelen baytları gösteren seri izleme (HEX / ASCII) ve telsize bir şey göndermeden yalnız dinleme.
- Değişiklik: APRS DG ayarı bu sürümde yalnız kaydedilir; digipeater bir sonraki sürümde.
- Değişiklik: İstasyon detay kodu flash'ta 0x01E600'e taşındı (0x011000 bölgesi doldu).

#### AT V0-23 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: APRS istasyon detayına mesaj sayfası: konumdan sonra 's' ile paketin metni (konum yorumu, durum, mesaj ya da Mic-E yorumu), ilk 8 karakter, büyük harf. Metin yoksa "MESAJ -". 8 istasyon için saklanır; tekrar duyulan istasyonun metni yenisiyle değişir, metinsiz pakette eskisi kalır.
- Değişiklik: Konum kayıtları RAM'de yeniden yerleştirildi (metinlere yer açmak için).

#### AT V0-22 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: APRS istasyon detayı: listede (ya da yeni duyulan) bir istasyon görünürken 's' ile enlem "4050 63N" ve boylam "3109 39E" sayfaları. Düz konum biçimleri (!, =, /, @); sıkıştırılmış konum ve Mic-E için "KONUM -". Konum 8 istasyon için kapatılan özelliklerden boşalan RAM'de tutulur.
- Düzeltme: APRS listesi: aynı istasyon farklı yollu bir paketle duyulunca listeye ikinci kez giriyordu (adresin son baytındaki yol bitleri).
- Değişiklik: Dil desteği kaldırıldı: menüler ve mesajlar her zaman Türkçe. EEPROM'daki dil ayarı (0x018 bit 7) yok sayılır.

#### AT V0-21 · 21.10.2026 · yalnız simülatörde denendi

- Değişiklik: Kullanılmayan özellikler kapatıldı (kod çalışmaz, giriş noktaları kesildi): trunk / RADIO (TELSIZ) modu, veri mesajı ve sipariş baskısı ('*' tuşu, seri komut 80 / 82), kablosuz ses yayın, '#' ile seçmeli çağrı araması, seri servis terminali (0xF8, 2400 baud), '*' servis / test modu. Seri programlama protokolü aynı.

#### AT V0-19 · 21.10.2026 · yalnız simülatörde denendi

- Düzeltme: APRS menüsünde gönderirken seri porta "4       ·01/01 00:02" gibi bir satır çıkıyordu: B tipi kartta YAZICI açıkken firmware'in yazdığı çağrı günlüğü. Yazıcı açıkken seri port 9600 yerine 2400 baud'a da geçiyordu.
- Değişiklik: YAZICI / PRINTER menüsü (yazıcı, tarih, saat) kaldırıldı; EEPROM'da açık kalmışsa da açılışta kapalı başlar. Seri port her zaman 9600 8N1. Seçmeli çağrı (ANI) olmadan kullanım alanı yoktu.
- Değişiklik: APRS menüsündeyken firmware'in çağrı günlüğü ayrıca susturuldu: seri portta yalnız APRS satırları.

#### AT V0-18 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: APRS menüsündeyken havadan çözülen her geçerli paket seri porta (RS232, 9600 8N1) TNC2 metni olarak yazılır: "TA7W-7>APRS,WIDE1-1*:!4050.63N/03109.39E>..." + satır sonu. Bilgisayarda bir terminal programı ya da APRS yazılımı ile izlenebilir.
- Değişiklik: APRS paketi menüye girerken değil, her gönderimden hemen önce EEPROM'dan kurulur (tampon almada seri port için kullanılıyor); gönderimden önce kısa bir EEPROM okuması eklenir.

#### AT V0-17 · 21.10.2026 · yalnız simülatörde denendi

- Yeni: FREKANS (VFO) modunda TKS (CTCSS) tonu: gönderme frekansından sonra 3. adımda alma tonu, 4. adımda gönderme tonu girilir (885 = 88,5 Hz, 100 = 100,0 Hz; en yakın standart ton). Boş # tonu değiştirmez (gönderme tonunda: alma ile aynı), 0 # ton yok.
- Değişiklik: FREKANS ayarı artık 4 adım: alma frekansı, gönderme frekansı, alma tonu, gönderme tonu. Tonsuz hızlı ayar: frekanslardan sonra iki kez # (156525 # 160650 # # #).

#### AT V0-16 · 21.10.2026 · yalnız simülatörde denendi

- Düzeltme: Tarama: önceki bütün FREKANS sürümlerinde p ile tarama başlatılınca telsiz kendini yeniden başlatıyordu (FREKANS kancası taramanın atladığı adresi bozuyordu).
- Değişiklik: Taramada TKS (CTCSS) tonlu kanalda tonun çözülmesi için bekleme uzadı (67 Hz: 480 → 800 ms, 250 Hz: 128 → 448 ms); ton geç çözüldüğünde kanal atlanmaz. ASELSAN'ın sonraki sürümlerinden (V2-51 / V2-54) alındı.

#### AT V0-15 · 20.10.2026 · gerçek telsizde denendi

- Değişiklik: APRS alma, gerçek telsizde en iyi çalışan hâline (AT V0-7) döndürüldü: duyulan istasyonun çağrı işareti ekranda görünür. V0-11 … V0-14'teki denemeler geri alındı.

#### AT V0-14 · 20.10.2026 · geri alındı

- ~~Değişiklik: APRS alma: taşıyıcı koşulu kaldırıldı, teşhis ekranı eklendi. Gerçek telsizde çalışmadı.~~

#### AT V0-12 · 19.10.2026 · geri alındı

- ~~Değişiklik: APRS alma: kesme seli koruması, çözücü yalnız taşıyıcı varken. Gerçek telsizde hiçbir paket duyulmadı.~~

#### AT V0-11 · 19.10.2026 · geri alındı

- ~~Yeni: APRS alma: paketin tamamı ekranda kayan yazı. Gerçek telsizde ilk paketten sonra takıldı.~~

#### AT V0-7 · 19.10.2026 · gerçek telsizde denendi

- Yeni: APRS menüsündeyken hoparlör kapalı; paketler yine çözülür.

#### AT V0-6 · 19.10.2026 · gerçek telsizde denendi

- Yeni: APRS alma: duyulan istasyonların çağrı işaretleri ekranda (~4 s).
- Yeni: Son duyulan 8 istasyonun listesi: * bir eskiye, # bir yeniye.

#### AT V0-4 · 19.10.2026 · gerçek telsizde denendi

- Yeni: Telsiz APRS modundayken kapanırsa açılışta yine APRS modunda başlar (EEPROM 0x732).

#### AT V0-3 · 19.10.2026 · gerçek telsizde denendi

- Düzeltme: APRS gönderme: paket yerine boş taşıyıcı gidiyordu (FX806 modülatörü vericide susturuluyordu).

#### AT V0-2 · 19.10.2026 · gerçek telsizde denendi

- Değişiklik: SAYI, HESAP ve OYUN örnek menüleri bu firmware'den çıkarıldı (yer açmak için; ayrı HEX'lerde duruyor).

#### AT V0-1 · 19.10.2026 · gerçek telsizde denendi

- Yeni: İlk numaralı sürüm: açılışta 5 s yATOLYE, ardından AT V0-1.
- Yeni: FREKANS menüsü: kanal tablosundan bağımsız alma / gönderme frekansı (VFO); ekranda VR / VT.
- Yeni: APRS menüsü: PTT'de ya da ayarlanan aralıkta 144,800 MHz'de konum paketi; ayarlar EEPROM'da (0x6E0).
- Yeni: Seçmeli çağrı (Select-5) kaldırıldı.

