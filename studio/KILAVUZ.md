# 4000 Studio nasıl kullanılır

Derleme ve genel bilgi [README](README.md)'de, burada ekranlar sırayla var.

Görüntüler programın kendi simülatörüyle alındı. Gerçek telsizde denenmedi daha, o yüzden ilk iş yedek.

## açılış

`4000 Studio.exe`'ye çift tık, kurulum yok. İki kart çıkıyor, Simülatör ve Firmware Yükleyici.

![ana ekran](ekran/01-ana-ekran.png)

F1 ana ekran, F2 simülatör, F3 yükleyici. Sağ üstteki Uzman Modu seri port, pinler, hata ayıklama gibi şeyleri açar. Yanındaki güneş açık / koyu tema.

## simülatör

Telsizin yazılımını sanal telsizde çalıştırır, gerçek telsize bir şey yazmaz. Kablo da istemez.

![simülatör](ekran/02-simulator.png)

Boşluk PTT, `0-9 * # m s p q` tuş takımı, sol / sağ ok kanal. Üstteki listeden firmware seçiliyor, **HEX yükle…** ile kendi dosyanı da açarsın. Sekmelerde ne var diye [disasm/sim README](../disasm/sim/README.md)'ye bak, sayfa aynı sayfa.

## yükleyici

Solda beş adım var, sırayla gidiliyor. Bağlantı, EEPROM yedeği ve flash yedeği telsizden sadece okur. Telsize yazan iki yer var (3. adımda **Telsize yaz** ve 5. adım), EEPROM yedeği bilgisayara kaydedilmeden ikisi de açılmaz.

Telsiz yokken denemek istersen 1. adımda **Simülatör (deneme)**'yi seç, gerisi aynı.

### 1 · bağlantı

![bağlantı](ekran/03-baglanti.png)

Telsizi aç, seri kabloyu tak, portu seç, **Bağlan**. Port listede yoksa dönüştürücüyü takıp **Yenile**'ye bas. USB-TTL olmuyor, RS232 seviyeli dönüştürücü lazım. Hız ayarını (9600 8N1) program kendi yapıyor.

Bağlanınca telsizdeki yazılımın sürümü çıkar:

![bağlandı](ekran/04-baglandi.png)

### 2 · EEPROM yedeği

**EEPROM'u oku**'ya bas, 10 saniye kadar sürüyor. Yedek kendiliğinden kaydedilir (`.bin`, bir de P4000 için `.p40`), sonra geri okunup karşılaştırılır.

![eeprom yedeği](ekran/05-eeprom-yedegi.png)

Yeşil satırda dosyanın yeri yazar. Normalde `Belgeler\4000 Studio\Yedekler`, simülatörle alınanlar onun içinde `Simülatör` klasörüne gider (görüntüdeki klasör farklı, denerken başka yere almıştım).

Altta telsizin ayarları ve kanallar çıkıyor. Sağlama toplamlarından biri tutmuyorsa bir daha oku.

Bu yedek o telsize özel. Güç kalibrasyonu, seri no hepsi içinde, kaybolursa başka telsizin yedeği işe yaramaz. Bir kopyasını başka yere de at.

### 3 · EEPROM düzenle ve yaz

Solda P4000 sayfaları (APRS de var), sağda dosya işleri.

![eeprom düzenle](ekran/06-eeprom-duzenle.png)

- **Kütük aç (.p40)** ve **EEPROM aç (.bin)** dosyadan yükler. **sakla** olanlar o anki hali dosyaya yazar, telsize dokunmaz.
- Bant tabanı için yeni değeri MHz yazıp **Değiştir**. Kanal frekansları aynı kalır.
- **Değişiklikleri geri al** telsizden okunana döner.

Bir şey değiştirince altta **Telsize yaz** çıkıyor. Kutuyu işaretleyip basınca yazar, telsizi yeniden başlatır, tekrar okuyup karşılaştırır.

Yazılmamış değişiklik dururken 4. ve 5. adım kilitli. Ya yaz ya geri al.

Yedeği geri yüklemek de buradan: `.bin`'i aç, **Telsize yaz**.

### 4 · flash yedeği

Telsizdeki firmware'in kopyası. Şart değil ama yükleme yarıda kalırsa ya da eskisine dönmek istersen başka yolu yok.

![flash yedeği](ekran/07-flash-yedegi.png)

**Flash'ı oku**, gerçek telsizde 3 dakika kadar. `.HEX` ve `.bin` olarak yedek klasörüne gider. Altında ROM toplamı tutuyor mu, hangi firmware ile aynı, onu yazar.

### 5 · firmware yükle

![firmware yükle](ekran/08-firmware-yukle.png)

Listeden firmware seç ya da **Dosya seç…** ile kendi `.HEX`'ini aç. Program dosyayı denetleyip sürümünü telsizdekiyle karşılaştırıyor. Sonra kutuları işaretle, **Yüklemeyi başlat**. 5 dakika kadar sürer. Flash yedeği almadıysan bir kutu daha ve ikinci bir uyarı çıkar.

Yüklerken gücü kesme, kabloyu çıkarma, programı kapatma.

Yarıda kalırsa telsizi KAPATMA. Kabloya bak, gerekirse **Bağlantıyı kes** sonra yeniden **Bağlan**, yüklemeyi tekrar başlat. Kurtarma kutusu kendi işaretleniyor, o zaman yedek istemeden yükler.

## olmazsa

- COM port çıkmıyorsa dönüştürücünün sürücüsüne bak, tak, **Yenile**.
- Bağlanmıyorsa: telsiz açık mı, kablo RS232 mi, port doğru mu.
- "WebView2 Runtime bulunamadı" derse Microsoft'un sitesinden kuruluyor. Simülatör ve P4000 sayfaları onu istiyor; yedek, `.bin` geri yükleme ve firmware yükleme onsuz da çalışır.
- En alttaki Günlük ne olduysa yazıyor. Hata bildireceksen **Kopyala** ile alıp ekle.
