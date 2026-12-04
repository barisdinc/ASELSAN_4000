; aprs_tx.inc - seri porttan gelen APRS bilgi alanını kendi çağrımızla gönder (TA2APL, Prusias)
;
; UART0'a (9600 8N1, GPS / IG ile aynı hat) şu satır gelirse:
;     TX:<bilgi alanı><CR ya da LF>
; bilgi alanı tampona (AR_CER = AP_CER) alınır; ana döngü başına
;     <EEPROM'daki çağrı>>APIZCI,WIDE2-1:
; ekler, FCS hesaplar ve digipeater'ın gönderim yolundan (AR_Y_DURUM = 7, F_PTT_APRS) yollar.
; Örnek: TX:@041530z4052.00N/03109.00E_310/004g015t048r000p033P002h54b10132
;        TX:;290649-01*290649z3419.62N\02537.15EQM=3.8 AKDENIZ GIRIT ADASI ACIKLARI
; Çağrı işareti ve yol dışarıdan verilemez (telsiz hep kendi çağrısıyla gönderir).
; Bilgi alanı en çok AR_CER_N - 2 - TX_BILGI = 115 bayt, yalnız yazdırılabilir ASCII ($20..$7E).
;
; Her TX: satırına seri porttan bir cevap satırı:
;     TX:OK       paket gitti
;     TX:MESGUL   tampon o an doluydu (alma / IG / digi / gönderim): satır alınmadı, tekrar gönderin
;     TX:HATA     satır bozuk (boş, uzun, kontrol karakteri), çağrı işareti geçersiz ya da verici açılmadı
; Cevap IG satırlarının arasına girmez (yalnız IG yazımı yokken yazılır). Bir satırın cevabı gelmeden
; yenisi gönderilirse yenisi MESGUL alabilir.
;
; Tampon ortak (alma, IG seri yazımı, digi, tracker): satır yalnız tampon boşken (AR_Y_DURUM = 0),
; telsiz almadayken (RADYO_DURUM < 4) ve AFSK gönderimi yokken alınır. Toplarken AR_Y_DURUM = 9,
; satır bitince 10: alma kesmesi tampona yazmaz (o sırada duyulan paket kaybolur), IG / digi /
; otomatik gönderim bekler. Kanalda sinyal varken ($023E bit 5) beklenir.
; Gönderim APRS ekranında olur (AR_ISLE yalnız orada çalışır).
;
; Bağlantılar: gps.inc GPS_RX (alma kesmesi) her baytta TX_BAYT'ı, aprs_rx.inc AR_ISLE her turda
; TX_ISLE'yi çağırır.
; RAM: $0132..$0137 (açılıştan sonra hiç erişilmeyen, kaldırılan özelliklerden kalan alan; ram_bos.js;
; açılışta NC77 başlangıcı sıfırlar).

TX_DURUM    .EQU $0132          ; ayrıştırıcı: 0 satır başı, 1 'T', 2 'X', 3 bilgi toplanıyor,
                                ; $FF satırın kalanını atla
TX_I        .EQU $0133          ; 2 bayt: AR_CER'de sıradaki yer
TX_CEVAP    .EQU $0135          ; yazılacak cevap: 0 yok, 1 OK, 2 MESGUL, 3 HATA
TX_ADIM     .EQU $0136          ; ana döngü: 0 yok, 1 satır hazır (kurulacak), 2 gönderim bekleniyor
TX_SUKUN    .EQU $0137          ; kanal boş sayacı (32 ms adım): 0 = RX'te en az ~300 ms susturma kapalı
TX_BILGI    .EQU 23             ; bilgi alanının yeri: hedef 7 + gönderen 7 + yol 7 + kontrol + PID
TX_TOPLA    .EQU 9              ; AR_Y_DURUM: seri satır toplanıyor
TX_HAZIR    .EQU 10             ; AR_Y_DURUM: satır tamam, ana döngü kuracak

; ---------------------------------------------------------------------------------------------
; Alma kesmesinden (GPS_RX), A = gelen bayt (M = 1, X = 0; A, B, X bozulur)
TX_BAYT:
        .ASSUME M=1,X=0
        LDA   B,TX_DURUM
        CMP   B,#3
        BCC   TXB_0
        BEQ   TXB_TOPLA
        BRA   TXB_SATIR                 ; $FF: satır sonuna kadar atla
TXB_HATA:
        LDM   #3,TX_CEVAP
        LDM   #0,AR_Y_DURUM             ; tamponu bırak
        BRA   TXB_ATLA
TXB_MESGUL:
        LDM   #2,TX_CEVAP
TXB_ATLA:
        LDM   #$FF,TX_DURUM
TXB_SATIR:
        CMP   A,#13
        BEQ   TXB_SIFIR
        CMP   A,#10
        BNE   TXB_SON
TXB_SIFIR:
        LDM   #0,TX_DURUM
TXB_SON:
        RTS
TXB_TOPLA:
        LDA   B,AR_Y_DURUM              ; tampon hâlâ bizim mi (PTT tuşu kendi paketini kurabilir)
        CMP   B,#TX_TOPLA
        BNE   TXB_MESGUL
        CMP   A,#13
        BEQ   TXB_BITTI
        CMP   A,#10
        BEQ   TXB_BITTI
        CMP   A,#' '
        BCC   TXB_HATA
        CMP   A,#$7F
        BCS   TXB_HATA
        LDX   TX_I
        CPX   #AR_CER_N-2               ; FCS'e yer kalmalı
        BCS   TXB_HATA
        STA   A,AR_CER,X
        INX
        STX   TX_I
        RTS
TXB_BITTI:
        LDX   TX_I
        CPX   #TX_BILGI
        BEQ   TXB_HATA                  ; boş satır
        LDM   #TX_HAZIR,AR_Y_DURUM
        LDM   #1,TX_ADIM
        BRA   TXB_SIFIR
TXB_0:  CMP   A,#13
        BEQ   TXB_SIFIR
        CMP   A,#10
        BEQ   TXB_SIFIR
        CMP   B,#0
        BNE   TXB_1
        CMP   A,#'T'
        BNE   TXB_ATLA
        LDM   #1,TX_DURUM
        RTS
TXB_1:  CMP   B,#1
        BNE   TXB_2
        CMP   A,#'X'
        BNE   TXB_ATLA
        LDM   #2,TX_DURUM
        RTS
TXB_MESGUL2:
        BRA   TXB_MESGUL
TXB_ATLA2:
        BRA   TXB_ATLA
TXB_2:  CMP   A,#':'                    ; B = 2
        BNE   TXB_ATLA2
        LDA   A,AR_Y_DURUM              ; tampon boş mu
        BNE   TXB_MESGUL2
        LDA   A,RADYO_DURUM             ; alıyor mu
        CMP   A,#4
        BCS   TXB_MESGUL2
        LDA   A,AP_GONDER               ; AFSK gönderimi sürüyor mu
        AND   A,#$01
        BNE   TXB_MESGUL2
        LDM   #TX_TOPLA,AR_Y_DURUM      ; tampon bizim
        LDM   #0,AR_DETAY               ; (aprs_detay.inc: tampondaki çerçeve artık o istasyonun değil)
        CLM
        LDM   #TX_BILGI,TX_I
        SEM
        LDM   #3,TX_DURUM
        RTS

; ---------------------------------------------------------------------------------------------
; AR_ISLE'den her turda (M = 1, AR_D = çerçeve): cevabı yaz; hazır satırı pakete çevir, PTT iste;
; gönderimin sonucunu bekle
TX_ISLE:
        .ASSUME M=1,X=0
        JSR   TX_CEVAP_YAZ
        LDA   A,TX_ADIM
        BEQ   TXI_SON
        CMP   A,#2
        BEQ   TXI_BEKLE
        LDA   A,AR_Y_DURUM              ; adım 1: satır hazır
        CMP   A,#TX_HAZIR
        BEQ   TXI_1
        LDM   #2,TX_CEVAP               ; tampon elimizden gitti (PTT tuşu): satır kayboldu
        LDM   #0,TX_ADIM
TXI_SON:
        RTS
TXI_BEKLE:                              ; adım 2: APRS_PTT gönderince ya da DG_ZAMAN bırakınca 0 olur
        LDA   A,AR_Y_DURUM
        CMP   A,#7
        BEQ   TXI_SON
        LDM   #0,TX_ADIM
        LDA   A,DG_SURE                 ; süre dolduysa verici açılmadı
        BEQ   TXI_HATA2
        LDM   #1,TX_CEVAP
        RTS
TXI_HATA2:
        LDM   #3,TX_CEVAP
        RTS
TXI_1:  LDA   A,RADYO_DURUM             ; yalnız almadayken (2..3): durum 1'de susturma biti
        CMP   A,#2                      ; henüz okunmamış olabilir
        BCC   TXI_SON
        CMP   A,#4
        BCS   TXI_SON
        BBS   #$20,$023E,TXI_SON        ; kanalda sinyal: boşalmasını bekle
        LDA   A,TX_SUKUN                ; RX'te ~300 ms kanal boş kalmadı
        BNE   TXI_SON
        CLM                             ; çağrımız -> AP_AD (EEPROM, AP_F = bu çerçeve)
        LDA   A,AP_F
        PHA
        LDA   A,AR_D
        STA   A,AP_F
        LDA   A,#AB_CAGRI
        LDY   #10
        JSR   AP_ALAN_AD
        PLA
        STA   A,AP_F
        SEM
        LDX   #0                        ; hedef APIZCI
TXI_2:  LDA   A,>AP_HEDEF,X
        STA   A,AR_CER,X
        INX
        CPX   #7
        BNE   TXI_2
        JSR   AP_CAGRI_YAZ              ; gönderen (X = 7 -> 14)
        BCS   TXI_HATA
        LDX   #0                        ; WIDE2-1, UI, PID yok
TXI_3:  LDA   A,>TX_YOL,X
        STA   A,AR_CER+14,X
        INX
        CPX   #9
        BNE   TXI_3
        CLM
        LDA   A,TX_I
        STA   A,AP_UZ
        JSR   AP_FCS                    ; FCS ekler, AP_UZ += 2
        SEM
        LDM   #7,AR_Y_DURUM             ; APRS_PTT gönderir (aprs_digi.inc ile aynı yol)
        LDM   #94,DG_SURE               ; ~3 s'de verici açılmazsa bırakılır (DG_ZAMAN)
        CLM
        SEB   #F_PTT_APRS,PTT_ISTEK
        SEM
        LDM   #2,TX_ADIM
        RTS
TXI_HATA:
        LDM   #0,AR_Y_DURUM             ; çağrı işareti geçersiz: gönderme
        LDM   #0,TX_ADIM
        LDM   #3,TX_CEVAP
        RTS

; Her turda AP_OTO_ZAMAN'dan (M = 1, AP_FARK hazır): telsiz almada değilse (durum 2..3 dışı) ya da
; kanalda sinyal varsa sayaç yeniden kurulur. Susturma biti kanal açıldıktan biraz sonra kurulduğu
; için verici kapanıp RX'e dönünce hemen gönderilirse başlayan bir paketin üstüne basılabiliyordu.
; Otomatik beacon (aprs.inc AOZ_BOS) ve TX_ISLE sayaç 0 olmadan istemez.
TX_SUKUT:
        .ASSUME M=1,X=0
        LDA   A,RADYO_DURUM
        CMP   A,#2
        BCC   TS_KUR
        CMP   A,#4
        BCS   TS_KUR
        BBS   #$20,$023E,TS_KUR
        LDA   A,TX_SUKUN
        SEC
        SBC   A,AP_FARK
        BCS   TS_1
        LDA   A,#0
TS_1:   STA   A,TX_SUKUN
        RTS
TS_KUR: LDM   #10,TX_SUKUN              ; ~320 ms
        RTS

; Bekleyen cevabı seri porta yaz: IG satırı yazılırken (AR_Y_DURUM 1..6) değil, kuyrukta yer varken
TX_CEVAP_YAZ:
        .ASSUME M=1,X=0
        LDA   A,TX_CEVAP
        BEQ   TCY_SON
        LDA   A,AR_Y_DURUM
        BEQ   TCY_1
        CMP   A,#7
        BCC   TCY_SON
TCY_1:  JSR   AY_YER                    ; C = 0: yer var
        BCS   TCY_SON
        LDA   A,TX_CEVAP
        LDX   #0                        ; "TX:OK"
        CMP   A,#2
        BCC   TCY_2
        BEQ   TCY_M
        LDX   #TXC_HATA-TXC_OK
        BRA   TCY_2
TCY_M:  LDX   #TXC_MESGUL-TXC_OK
TCY_2:  LDM   #0,TX_CEVAP
TCY_3:  LDA   A,>TXC_OK,X
        BEQ   TCY_SON
        JSR   AY_KOY
        INX
        BRA   TCY_3
TCY_SON:
        RTS

TXC_OK:     .BYTE "TX:OK",13,10,0
TXC_MESGUL: .BYTE "TX:MESGUL",13,10,0
TXC_HATA:   .BYTE "TX:HATA",13,10,0

TX_YOL: .BYTE 'W'*2,'I'*2,'D'*2,'E'*2,'2'*2,' '*2,$63      ; WIDE2-1, son adres
        .BYTE $03,$F0
