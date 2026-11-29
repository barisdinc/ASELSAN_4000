; aprs_hiz.inc - hıza ve yer değişimine göre tracker gönderimi (AT V0-36)
;
; APRS TR açık ve GPS konumu geçerliyken (gps.inc):
;   - Aralık GPS hızına göre seçilir: EEPROM'daki tabloda hızımızın ulaştığı en yüksek kademenin
;     aralığı; hiçbirine ulaşılmadıysa (ya da GPS yoksa) asıl aralık (EEPROM 0x702).
;   - Son gönderilen paketin konumundan ayarlı mesafe (varsayılan 5 km, kuş uçuşu) uzaklaşılınca
;     aralık beklenmeden gönderilir. Art arda iki GPS konumu uzakta olmalı (bozuk cümle paket
;     göndertmesin) ve son paketin üstünden en az AP_EN_KISA s geçmeli.
; Asıl aralık 0 ise otomatik gönderim tümüyle kapalıdır (bu kurallar da). Kanal boşluğu kuralları
; (APRS ekranında ilk boşluk, arka planda 30 s sessizlik) aynen geçerlidir. İlk paket (HZ_ILK)
; hızdan bağımsız AP_ILK kuralıyla gider.
;
; EEPROM 0x734..0x743 (16 bayt; APRS bölümünün sağlamasına girmez; programlama sayfası APRS sekmesi):
;   +0 'H', +1 mesafe 0,1 km (2 bayt büyük uçlu; 0 = kapalı, en çok 999),
;   +3 4 x { hız km/h (0 = kullanılmıyor; küçükten büyüğe sıralı), aralık s (2 bayt büyük uçlu) },
;   +15 sağlama: ($5A + +0..+14) alt baytı. Geçersizse: mesafe 5 km, hız kademesi yok.
; Kurallar yeni GPS konumu geldikçe (~5 s) değerlendirilir; EEPROM o sırada okunur (RAM'de kopya
; yok). Kanalda sinyal varken ya da gönderirken değerlendirilmez (alınan paketi bozmasın).
; Mesafe: 0,01 dakika = 18,52 m; boylam farkı cos(enlem) ile (tablo, derece); hata < %1.

EE_HIZ      .EQU $0734
HZ_DURUM    .EQU $056F          ; bitler aşağıda
HZ_ARALIK   .EQU $05A4          ; 2 bayt: hıza göre aralık (s), 0 = asıl aralık
HZ_REF      .EQU $01            ; REF_EN / REF_BOY geçerli
HZ_UZAK1    .EQU $02            ; son GPS konumu uzakta
HZ_UZAK2    .EQU $04            ; art arda ikisi de uzakta: gönder
HZ_ILK      .EQU $08            ; ilk paket bekleniyor (AP_ILK_KUR)
HZ_N        .EQU 4
HZ_L        .EQU FR_BOLEN       ; 2 bayt: mesafe sınırı, 0,01 dakika
HZ_DER      .EQU FR_KALAN       ; 2 bayt: enlem derecesi (yuvarlanmış)
HZ_DY       .EQU FR_BOLUNEN     ; 2 bayt
HZ_T        .EQU FR_T           ; 4 bayt
HZ_TOP      .EQU FR_KALAN       ; 4 bayt

; ---------------------------------------------------------------------------------------------
; Açılışta (M = 1): GPS ve hız durumu (RAM rastgele)
HZ_SIFIRLA:
        .ASSUME M=1,X=0
        LDM   #0,GPS_DURUM
        LDM   #0,GPS_SN
        LDM   #0,HZ_DURUM
        CLM
        LDM   #0,HZ_ARALIK
        SEM
        RTS

; Her saniye (DG_ZAMAN ya da AI_SAY'dan; M = 1 giriş ve çıkış; AR_D = boş çerçeve): gelen konumu
; işle, eskiyeni bırak, GPS_YENILE saniyede bir (konum yokken hemen) yenisini iste.
GPS_SANIYE:
        .ASSUME M=1,X=0
        LDA   A,GPS_SN
        CMP   A,#GPS_ESKI
        BCS   GS_1
        INC   GPS_SN
GS_1:   BBC   #G_YENI,GPS_DURUM,GS_2
        JSR   HZ_KONUM
        CLB   #G_YENI,GPS_DURUM
        BBC   #G_GECERLI,GPS_DURUM,GS_2
        LDM   #0,GPS_SN
        JSR   HZ_DEGER
GS_2:   LDA   A,GPS_SN
        CMP   A,#GPS_ESKI
        BCC   GS_3
        CLB   #G_GECERLI,GPS_DURUM      ; konum eski
        CLB   #HZ_UZAK1|HZ_UZAK2,HZ_DURUM
        CLM
        LDM   #0,HZ_ARALIK
        SEM
GS_3:   BBS   #G_YAKALA,GPS_DURUM,GS_SON
        BBC   #G_GECERLI,GPS_DURUM,GS_ISTE
        LDA   A,GPS_SN
        CMP   A,#GPS_YENILE
        BCC   GS_SON
GS_ISTE:
        SEB   #G_YAKALA,GPS_DURUM
GS_SON: RTS

; GPS_EN / GPS_BOY (DDMMmm) -> KON_EN / KON_BOY; G_GECERLI kurulur, sayı bozuksa silinir (M = 1)
HZ_KONUM:
        .ASSUME M=1,X=0
        CLB   #G_GECERLI,GPS_DURUM
        LDX   #0
        CLM
        LDA   A,#90
        STA   A,HZ_L                    ; derece sınırı
        SEM
        LDA   A,GPS_DURUM
        AND   A,#G_GUNEY
        JSR   HZ_CEVIR
        BCS   HK_SON
        LDX   #3
        CLM
        LDA   A,HZ_T
        STA   A,HZ_DY                   ; enlem derecesi (HZ_DER, aşağıda)
        LDA   A,#180
        STA   A,HZ_L
        SEM
        LDA   A,GPS_DURUM
        AND   A,#G_BATI
        JSR   HZ_CEVIR
        BCS   HK_SON
        CLM
        LDA   A,HZ_DY
        STA   A,HZ_DER
        SEM
        SEB   #G_GECERLI,GPS_DURUM
HK_SON: RTS

; GPS_EN+X -> KON_EN+X; A = 0 ise kuzey / doğu (M = 1 giriş ve çıkış, X korunur). HZ_T = derece
; (yuvarlanmış). C = 1: geçersiz (derece >= HZ_L ya da dakika >= 60).
HZ_CEVIR:
        .ASSUME M=1,X=0
        PHA
        CLM
        LDA   A,GPS_EN+2,X
        AND   A,#$00FF
        XAB
        LDA   A,GPS_EN,X
        DIV   #10000                    ; A = derece, B = dakika * 100
        CMP   A,HZ_L
        BCS   HC_HATA
        CMP   B,#6000
        BCS   HC_HATA
        STA   A,HZ_T
        STA   B,HZ_T+2
        CMP   B,#3000
        BCC   HC_1
        INC   HZ_T                      ; yuvarlanmış derece
HC_1:   MPY   #6000
        CLC
        ADC   A,HZ_T+2
        STA   A,FR_KALAN
        XAB
        ADC   A,#0
        STA   A,FR_KALAN+2
        SEM
        PLA
        BNE   HC_EKSI
        CLM
        LDA   A,>HZ_TABAN,X
        CLC
        ADC   A,FR_KALAN
        STA   A,KON_EN,X
        SEM
        LDA   A,>HZ_TABAN+2,X
        ADC   A,FR_KALAN+2
        STA   A,KON_EN+2,X
        CLC
        RTS
HC_EKSI:
        CLM
        LDA   A,>HZ_TABAN,X
        SEC
        SBC   A,FR_KALAN
        STA   A,KON_EN,X
        SEM
        LDA   A,>HZ_TABAN+2,X
        SBC   A,FR_KALAN+2
        STA   A,KON_EN+2,X
        CLC
        RTS
HC_HATA:
        .ASSUME M=0,X=0
        SEM
        PLA
        SEC
        RTS
HZ_TABAN:
        .BYTE $60,$3D,$08               ; 540000 = 90 derece
        .BYTE $C0,$7A,$10               ; 1080000 = 180 derece

; Yeni konum ve hız: HZ_ARALIK ve uzaklık bayrakları (M = 1 giriş ve çıkış; HZ_DER = enlem derecesi)
HZ_DEGER:
        .ASSUME M=1,X=0
        BBS   #HZ_REF,HZ_DURUM,HD_1
        JSR   HZ_REF_AL                 ; başlangıç: ilk GPS konumu
HD_1:   BBC   #AYAR_TR,AP_AYAR,HD_CIKJ
        LDA   A,RADYO_DURUM             ; gönderirken ya da kanalda sinyal varken değil
        CMP   A,#4
        BCS   HD_CIKJ
        BBC   #$20,$023E,HD_OKU
HD_CIKJ:
        RTS
HD_OKU: JSR   HZ_OKU
        CLM                             ; hız: 0,1 knot * 463 / 2500 = km/h
        LDA   A,GPS_HIZ
        MPY   #463
        DIV   #2500
        CMP   A,#255
        BCC   HD_2
        LDA   A,#255
HD_2:   STA   A,HZ_T
        LDM   #0,HZ_T+2                 ; aralık
        SEM
        LDX   #0
HD_3:   LDA   A,AP_AD+3,X
        BEQ   HD_4
        CMP   A,HZ_T
        BEQ   HD_5
        BCS   HD_4                      ; bu hıza ulaşılmadı
HD_5:   LDA   A,AP_AD+4,X
        STA   A,HZ_T+3
        LDA   A,AP_AD+5,X
        STA   A,HZ_T+2
HD_4:   INX
        INX
        INX
        CPX   #3*HZ_N
        BNE   HD_3
        CLM
        LDA   A,HZ_T+2
        BEQ   HD_6
        CMP   A,#AP_EN_KISA
        BCS   HD_6
        LDA   A,#AP_EN_KISA
HD_6:   STA   A,HZ_ARALIK
        SEM
        LDA   A,AP_AD+1                 ; mesafe sınırı, 0,1 km
        STA   A,HZ_L+1
        LDA   A,AP_AD+2
        STA   A,HZ_L
        CLM
        LDA   A,HZ_L
        BEQ   HD_YAKIN
        CMP   A,#999
        BCC   HD_7
        LDA   A,#999
HD_7:   MPY   #27                       ; 100 m = 5,4 x 0,01 dakika
        DIV   #5
        STA   A,HZ_L
        JSR   HZ_UZAK
        SEM
        BCC   HD_YAKIN1
        BBS   #HZ_UZAK1,HZ_DURUM,HD_8
        SEB   #HZ_UZAK1,HZ_DURUM
        RTS
HD_8:   SEB   #HZ_UZAK2,HZ_DURUM
HD_CIK: RTS
HD_YAKIN:
        .ASSUME M=0,X=0
        SEM
HD_YAKIN1:
        .ASSUME M=1,X=0
        CLB   #HZ_UZAK1|HZ_UZAK2,HZ_DURUM
        RTS

; KON ile REF arası HZ_L'den (0,01 dakika) uzak mı? C = 1 evet (M = 0 giriş ve çıkış)
HZ_UZAK:
        .ASSUME M=0,X=0
        LDX   #0
        JSR   HZ_FARK
        CMP   A,HZ_L
        BCS   HU_SON
        STA   A,HZ_DY
        LDX   #3
        JSR   HZ_FARK
        PHA
        LDX   HZ_DER
        SEM
        LDA   A,>HZ_COS,X
        CLM
        AND   A,#$00FF
        STA   A,HZ_T
        PLA
        MPY   HZ_T                      ; B:A = fark * cos * 256
        STA   A,HZ_T
        XAB
        SEM
        STA   A,HZ_T+2
        CLM
        LDA   A,HZ_T+1                  ; / 256
        CMP   A,HZ_L
        BCS   HU_SON
        STA   A,HZ_T                    ; dx^2 + dy^2 >= L^2
        MPY   HZ_T
        STA   A,HZ_TOP
        XAB
        STA   A,HZ_TOP+2
        LDA   A,HZ_DY
        MPY   HZ_DY
        CLC
        ADC   A,HZ_TOP
        STA   A,HZ_TOP
        XAB
        ADC   A,HZ_TOP+2
        STA   A,HZ_TOP+2
        LDA   A,HZ_L
        MPY   HZ_L
        STA   A,HZ_T
        XAB
        STA   A,HZ_T+2
        LDA   A,HZ_TOP
        CMP   A,HZ_T
        LDA   A,HZ_TOP+2
        SBC   A,HZ_T+2
HU_SON: RTS

; A = |KON_EN+X - REF_EN+X|, 65535'ten büyükse 65535 (M = 0)
HZ_FARK:
        .ASSUME M=0,X=0
        LDA   A,KON_EN,X
        SEC
        SBC   A,REF_EN,X
        STA   A,HZ_T
        SEM
        LDA   A,KON_EN+2,X
        SBC   A,REF_EN+2,X
        BCS   HF_1
        CLM
        LDA   A,REF_EN,X
        SEC
        SBC   A,KON_EN,X
        STA   A,HZ_T
        SEM
        LDA   A,REF_EN+2,X
        SBC   A,KON_EN+2,X
HF_1:   CMP   A,#0
        BEQ   HF_2
        CLM
        LDA   A,#$FFFF
        RTS
HF_2:   .ASSUME M=1,X=0
        CLM
        LDA   A,HZ_T
        RTS

; EEPROM'daki hız / mesafe ayarı -> AP_AD (16 bayt), geçersizse varsayılan (M = 1; AR_D = çerçeve)
HZ_OKU:
        .ASSUME M=1,X=0
        CLM
        LDA   A,AP_F
        PHA
        LDA   A,AR_D
        STA   A,AP_F
        LDM   #16,AP_ALAN_N
        LDA   A,#AP_AD
        STA   A,AP_HEDEF_P
        LDA   A,#EE_HIZ
        JSR   AP_EE_OKU
        PLA
        STA   A,AP_F
        SEM
        LDA   A,AP_AD
        CMP   A,#'H'
        BNE   HO_VARS
        LDA   A,#$5A
        LDX   #0
HO_1:   CLC
        ADC   A,AP_AD,X
        INX
        CPX   #15
        BNE   HO_1
        CMP   A,AP_AD+15
        BEQ   HO_SON
HO_VARS:
        LDX   #0
HO_2:   LDA   A,>HZ_VARS,X
        STA   A,AP_AD,X
        INX
        CPX   #15
        BNE   HO_2
HO_SON: RTS
HZ_VARS:
        .BYTE 'H',0,50                  ; 5,0 km
        .BYTE 0,0,0, 0,0,0, 0,0,0, 0,0,0

; REF = KON (M = 1)
HZ_REF_AL:
        .ASSUME M=1,X=0
        LDX   #0
HR_1:   LDA   A,KON_EN,X
        STA   A,REF_EN,X
        INX
        CPX   #6
        BNE   HR_1
        SEB   #HZ_REF,HZ_DURUM
        RTS

; Kendi konum paketimiz gitti (APRS_PTT, M = 0): mesafe buradan sayılır. Paket GPS konumuyla
; gitmediyse başlangıç bir sonraki GPS konumu olur.
HZ_GITTI:
        .ASSUME M=0,X=0
        SEM
        LDM   #0,HZ_DURUM
        BBC   #G_GECERLI,GPS_DURUM,HG_SON
        JSR   HZ_REF_AL
HG_SON: CLM
        RTS

; Otomatik gönderim zamanı geldi mi (AP_OTO_ZAMAN, ARKA_ISLE)? C = 1 evet (M = 0 giriş ve çıkış)
HZ_DOLDU:
        .ASSUME M=0,X=0
        SEM
        BBC   #AYAR_TR,AP_AYAR,HZD_ASIL
        BBC   #HZ_UZAK2,HZ_DURUM,HZD_1
        CLM
        LDA   A,AP_SANIYE
        CMP   A,#AP_EN_KISA
        SEM
        BCS   HZD_EVET
HZD_1:  BBS   #HZ_ILK,HZ_DURUM,HZD_ASIL
        CLM
        LDA   A,HZ_ARALIK
        BEQ   HZD_2
        LDA   A,AP_SANIYE
        CMP   A,HZ_ARALIK
        RTS
HZD_ASIL:
        .ASSUME M=1,X=0
        CLM
HZD_2:  LDA   A,AP_SANIYE
        CMP   A,AP_ARALIK
        RTS
HZD_EVET:
        .ASSUME M=1,X=0
        CLM
        RTS

; AP_ALAN_AD yerine (enlem / boylam; M = 0, A = alan, Y = uzunluk): GPS konumu geçerliyse AP_AD
; ondan, APRS biçiminde: "DDMM.mmN" / "DDDMM.mmE" (X korunur)
GPS_ALAN_AD:
        .ASSUME M=0,X=0
        PHA
        JSR   AP_ALAN_AD
        PLA
        PHX
        SEM
        BBS   #G_GECERLI,GPS_DURUM,GAA_0
        JMP   GAA_SON
GAA_0:  LDX   #0
        CMP   A,#AB_ENLEM
        BEQ   GAA_1
        LDX   #3
GAA_1:  LDY   #'N'+'S'*256              ; yarımküre harfleri
        CPX   #0
        BEQ   GAA_2
        LDY   #'E'+'W'*256
GAA_2:  CLM
        STY   HZ_T
        LDA   A,KON_EN,X
        SEC
        SBC   A,>HZ_TABAN,X
        STA   A,FR_BOLUNEN
        SEM
        LDA   A,KON_EN+2,X
        SBC   A,>HZ_TABAN+2,X
        BCS   GAA_3
        LDA   A,HZ_T+1                  ; güney / batı: taban - konum
        STA   A,HZ_T
        CLM
        LDA   A,>HZ_TABAN,X
        SEC
        SBC   A,KON_EN,X
        STA   A,FR_BOLUNEN
        SEM
        LDA   A,>HZ_TABAN+2,X
        SBC   A,KON_EN+2,X
GAA_3:  CLM
        AND   A,#$00FF
        XAB
        LDA   A,FR_BOLUNEN
        DIV   #6000                     ; A = derece, B = dakika * 100
        STA   B,FR_BOLUNEN
        LDY   #0
        SEM
        CPX   #0
        BEQ   GAA_4
        LDX   #'0'                      ; boylam: yüzler hanesi
        CMP   A,#100
        BCC   GAA_5
        LDX   #'1'
        SEC
        SBC   A,#100
GAA_5:  PHA
        TXA
        STA   A,AP_AD
        PLA
        LDY   #1
GAA_4:  JSR   GAA_IKI
        CLM
        LDA   B,#0
        LDA   A,FR_BOLUNEN
        DIV   #100                      ; A = dakika, B = yüzde
        STA   B,FR_BOLUNEN
        SEM
        JSR   GAA_IKI
        LDA   A,#'.'
        STA   A,AP_AD,Y
        INY
        LDA   A,FR_BOLUNEN
        JSR   GAA_IKI
        LDA   A,HZ_T
        STA   A,AP_AD,Y
GAA_SON:
        CLM
        PLX
        RTS

; A = 0..99 -> AP_AD[Y], AP_AD[Y+1]; Y += 2 (M = 1)
GAA_IKI:
        .ASSUME M=1,X=0
        LDA   B,#0
        DIV   #10
        CLC
        ADC   A,#'0'
        STA   A,AP_AD,Y
        INY
        CLC
        ADC   B,#'0'
        STA   B,AP_AD,Y
        INY
        RTS

; round(256 * cos), 0..90 derece (en çok 255)
HZ_COS:
        .BYTE 255,255,255,255,255,255,255,254,254,253,252,251,250
        .BYTE 249,248,247,246,245,243,242,241,239,237,236,234,232
        .BYTE 230,228,226,224,222,219,217,215,212,210,207,204,202
        .BYTE 199,196,193,190,187,184,181,178,175,171,168,165,161
        .BYTE 158,154,150,147,143,139,136,132,128,124,120,116,112
        .BYTE 108,104,100,96,92,88,83,79,75,71,66,62,58
        .BYTE 53,49,44,40,36,31,27,22,18,13,9,4,0
