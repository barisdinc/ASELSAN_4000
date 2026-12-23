# 4000 Studio

Simülatör ile yükleyicinin Windows hali. tek exe, kurulum yok, internet de istemez.

Simülatör `disasm/sim`'deki sayfanın aynısı, exe'ye oradan gömülüyor. Kopyası yok burada, orada ne değişirse derleyince buraya da gelir.
Yükleyici tarafı C#, COM porttan konuşuyor telsizle. Chrome gerekmiyor yani.

Nasıl kullanılır, ekran görüntüleriyle: [KILAVUZ.md](KILAVUZ.md)

## neler var

- **Simülatör**: hepsi duruyor. seri port, pinler ve hata ayıklama sekmeleri Uzman Modu'nda.
- **Yükleyici**: bağlan, EEPROM yedeği al, düzenle, flash yedeği al, firmware yükle. Bant tabanı da değişiyor.
- Yedekler kendiliğinden kaydediliyor: `Belgeler\4000 Studio\Yedekler`
- Yedek alınmadan yazma açılmaz, kurallar `yukle.html`'deki gibi.
- Telsiz yoksa simülatörle de denenir bütün adımlar.

## derleme

.NET 10 SDK lazım, sonra `BUILD-ALL.cmd`'ye çift tık. `dist`'e tek exe, `release`'e klasör çıkar.
Uzun testler de çalışsın istersen `BUILD-ALL.cmd /full`, node ister o.

Çalıştırmak için WebView2 gerekiyor, Windows 10/11'de zaten var çoğunlukla.

## bilinsin

Gerçek telsizde denenmedi daha, hep simülatörle denendi. İlk deneyen yedeğini alsın önce.
