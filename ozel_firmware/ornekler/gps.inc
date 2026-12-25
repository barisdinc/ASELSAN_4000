; gps.inc - seri porttan gelen GPS (NMEA): konum ve hız (AT V0-26; hız ve ikili konum AT V0-36)
;
; UART0'a (programlama kablosu, 9600 8N1) bağlı bir GPS "$GPRMC" (ya da $GNRMC ...) cümleleri
; gönderirse: ~5 s'de bir sonraki geçerli (durum 'A') RMC cümlesinin enlem / boylam / hız alanları
; alınır; APRS paketi (tracker, PTT) EEPROM'daki konum yerine GPS konumunu kullanır. GPS konumu
; yokken her cümle denenir; bir dakika geçerli cümle gelmezse GPS konumu bırakılır (EEPROM konumuna
; dönülür). APRS ekranında GPS konumu varken "APRS" yerine "GPS". Hız ve yer değişimine göre
; gönderim: aprs_hiz.inc.
; Seri hat RS232 seviyesindedir: TTL GPS modülü MAX3232 gibi bir TTL->RS232 dönüştürücüyle bağlanır.
;
; Alma kesmesi (L_019469; PSH #$3F ile A, B, X, Y saklı) baytı U0RB'den okuduğu yerde (0x01948B)
; GPS_RX'e uğrar: bayt firmware'e aynen gider (servis protokolü etkilenmez), ayrıca GPS_BAYT
; ayrıştırır. Ayrıştırıcı yalnız istenince (G_YAKALA) çalışır ve yalnız kendi alanına yazar
; (GPS_EN / GPS_BOY / GPS_HIZ); cümle tamamlanınca G_YENI kurulur, ana döngü (GPS_SANIYE) konumu
; KON_EN / KON_BOY'a çevirir. Paketin konumu bu yüzden hiçbir zaman yarım okunmaz.
; RAM: APRS tamponunun arkası $07CC..$07E0, $056C..$056F, $05A4..$05A5; $04EF.

GPS_EN      .EQU AR_CER+AR_CER_N    ; 3 bayt: DDMMmm (ondalık sayı, en fazla 2 ondalık hane alınır)
GPS_BOY     .EQU GPS_EN+3           ; 3 bayt: DDDMMmm
GPS_HIZ     .EQU GPS_EN+6           ; 3 bayt: hız, 0,1 knot
KON_EN      .EQU GPS_EN+9           ; 3 bayt: 0,01 dakika + 540000 (güney eksi)
KON_BOY     .EQU GPS_EN+12          ; 3 bayt: 0,01 dakika + 1080000 (batı eksi)
REF_EN      .EQU GPS_EN+15          ; 3 + 3 bayt: son gönderilen paketin konumu (aprs_hiz.inc)
GPS_ALAN    .EQU $056C              ; RMC alan sırası
GPS_I       .EQU $056D              ; alandaki karakter
GPS_DURUM   .EQU $056E              ; bitler aşağıda; ana döngü yalnız SEB / CLB ile değiştirir
GPS_SN      .EQU $04EF              ; son geçerli konumdan beri saniye (60'ta durur)
G_YAKALA    .EQU $01                ; yeni konum istendi
G_GECERLI   .EQU $02                ; KON_EN / KON_BOY geçerli konum
G_CUMLE     .EQU $04                ; RMC cümlesi içindeyiz (istek varken)
G_DURUM_A   .EQU $08                ; bu cümlede durum 'A' (konum geçerli)
G_YENI      .EQU $10                ; GPS_EN / GPS_BOY / GPS_HIZ dolu, işlenmedi
G_GUNEY     .EQU $20
G_BATI      .EQU $40
GPS_YENILE  .EQU 5                  ; s: konum ve hız bu aralıkla alınır
GPS_ESKI    .EQU 60                 ; s: bundan eski konum bırakılır
U0RB_ADR    .EQU $0036
GPS_RX_DON  .EQU $019490

        .ORG $01948B                    ; L_01948A: LDA A,U0RB / STA A,$00
        .EXPECT $AD,$36,$00,$85,$00
        .ASSUME M=1,X=0
        JMPL  GPS_RX
        NOP
        .ORG GPS_KOD

GPS_RX:
        .ASSUME M=1,X=0
        LDA   A,U0RB_ADR
        STA   A,$00                     ; firmware'in yaptığı (D = kesmenin çerçevesi)
        PHX
        PHY
        JSR   GPS_BAYT
        SEM
        LDA   A,$00                     ; aprs_tx.inc: "TX:" satırı
        JSR   TX_BAYT
        PLY
        PLX
        JMPL  GPS_RX_DON

; A = gelen bayt (M = 1). $G?RMC,saat,durum,enlem,K/G,boylam,D/B,hız,...
GPS_BAYT:
        .ASSUME M=1,X=0
        CMP   A,#'$'
        BNE   GB_1
        LDM   #0,GPS_ALAN
        LDM   #0,GPS_I
        CLB   #G_CUMLE|G_DURUM_A,GPS_DURUM      ; yeni cümle
        BBC   #G_YAKALA,GPS_DURUM,GB_D1
        CLB   #G_GUNEY|G_BATI,GPS_DURUM
        CLM
        LDM   #0,GPS_EN
        LDM   #0,GPS_EN+2
        LDM   #0,GPS_EN+4
        LDM   #0,GPS_EN+6
        SEM
        LDM   #0,GPS_EN+8
        SEB   #G_CUMLE,GPS_DURUM        ; istek varken cümleyi izle
GB_D1:  RTS
GB_1:   BBS   #G_CUMLE,GPS_DURUM,GB_2
        RTS
GB_2:   CMP   A,#','
        BNE   GB_3
        JMP   GB_VIRGUL
GB_3:   CMP   A,#'*'
        BEQ   GB_BITIRJ
        CMP   A,#' '
        BCC   GB_BITIRJ
        TAY                             ; Y = karakter
        LDA   A,GPS_ALAN
        BEQ   GB_BASLIK
        CMP   A,#2
        BEQ   GB_DURUMA
        CMP   A,#3
        BEQ   GB_ENLEM
        CMP   A,#4
        BEQ   GB_KG
        CMP   A,#5
        BEQ   GB_BOYLAM
        CMP   A,#6
        BEQ   GB_DB
        CMP   A,#7
        BEQ   GB_HIZJ
        RTS
GB_HIZJ:
        JMP   GB_HIZ
GB_BITIRJ:
        JMP   GB_BITIR
GB_BASLIK:                              ; "GPRMC": 3..5. karakter "RMC"
        LDA   A,GPS_I
        INC   GPS_I
        CMP   A,#2
        BCC   GB_SON
        CMP   A,#5
        BCS   GB_SON
        CLM
        AND   A,#$00FF
        TAX
        SEM
        TYA
        CMP   A,>GB_RMC-2,X
        BEQ   GB_SON
        BRA   GB_BITIRJ
GB_DURUMA:
        TYA
        CMP   A,#'A'
        BNE   GB_SON
        SEB   #G_DURUM_A,GPS_DURUM
        RTS
GB_ENLEM:                               ; "DDMM.mm" (fazlası atılır)
        LDX   #0
        LDA   A,GPS_I
        CMP   A,#7
        BCS   GB_SON
        INC   GPS_I
        CMP   A,#4
        BEQ   GB_NOKTA
        BRA   GB_HANE
GB_BOYLAM:                              ; "DDDMM.mm"
        LDX   #3
        LDA   A,GPS_I
        CMP   A,#8
        BCS   GB_SON
        INC   GPS_I
        CMP   A,#5
        BEQ   GB_NOKTA
        BRA   GB_HANE
GB_NOKTA:
        TYA
        CMP   A,#'.'
        BNE   GB_BITIRJ
        RTS
GB_KG:  TYA
        CMP   A,#'S'
        BNE   GB_SON
        SEB   #G_GUNEY,GPS_DURUM
        RTS
GB_DB:  TYA
        CMP   A,#'W'
        BNE   GB_SON
        SEB   #G_BATI,GPS_DURUM
GB_SON: RTS
GB_HIZ:                                 ; "022.4": en çok 4 hane, bir ondalık; GPS_I bit 7 = nokta geçti
        TYA
        CMP   A,#'.'
        BNE   GBH_1
        LDM   #$80,GPS_I
        RTS
GBH_1:  LDX   #6
        LDA   A,GPS_I
        CMP   A,#$81
        BEQ   GB_SON
        INC   GPS_I
        CMP   A,#4
        BEQ   GB_BITIR
; Y = rakam: GPS_EN+X'teki 24 bit sayı = 10 * sayı + rakam (M = 1; B bozulur)
GB_HANE:
        TYA
        SEC
        SBC   A,#'0'
        CMP   A,#10
        BCS   GB_BITIR
        CLM
        AND   A,#$00FF
        PHA
        LDA   A,GPS_EN,X
        MPY   #10                       ; B:A
        CLC
        ADC   A,$01,S
        STA   A,GPS_EN,X
        XAB
        ADC   A,#0
        STA   A,$01,S                   ; üst bayta eklenecek
        SEM
        LDA   A,GPS_EN+2,X
        MPY   #10
        CLC
        ADC   A,$01,S
        STA   A,GPS_EN+2,X
        CLM
        PLA
        SEM
        RTS
GB_VIRGUL:                              ; alan bitti
        LDA   A,GPS_ALAN
        CMP   A,#3
        BNE   GBV_1
        LDA   A,GPS_I                   ; enlem tam mı
        CMP   A,#7
        BNE   GB_BITIR
        BRA   GBV_ILERI
GBV_1:  CMP   A,#5
        BNE   GBV_2
        LDA   A,GPS_I
        CMP   A,#8
        BNE   GB_BITIR
        BRA   GBV_ILERI
GBV_2:  CMP   A,#7
        BEQ   GBV_TAMAM
GBV_ILERI:
        INC   GPS_ALAN
        LDM   #0,GPS_I
        RTS
GBV_TAMAM:                              ; hız alanı da bitti: cümlenin gereken kısmı tamam
        BBC   #G_DURUM_A,GPS_DURUM,GB_BITIR
        LDA   A,GPS_I                   ; ondalık hane gelmediyse x 10
        CMP   A,#$81
        BEQ   GBV_T1
        LDX   #6
        LDY   #'0'
        JSR   GB_HANE
GBV_T1: CLB   #G_YAKALA|G_CUMLE,GPS_DURUM
        SEB   #G_YENI,GPS_DURUM
        RTS
GB_BITIR:
        CLB   #G_CUMLE,GPS_DURUM
        RTS
GB_RMC: .BYTE 'R','M','C'

; AP_METIN_YAZ'ın sonu: GPS konumu varken "APRS" yerine "GPS " (M = 0 giriş ve çıkış)
GPS_EKRAN:
        .ASSUME M=0,X=0
        SEM
        BBC   #G_GECERLI,GPS_DURUM,GE_SON
        LDA   A,LCD
        CMP   A,#'A'
        BNE   GE_SON
        LDM   #'G',LCD
        LDM   #'P',LCD+1
        LDM   #'S',LCD+2
        LDM   #' ',LCD+3
GE_SON: CLM
        RTS
