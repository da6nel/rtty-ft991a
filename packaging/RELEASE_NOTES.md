## RTTY · FT-991A Edition · DA6NEL – Vollversion 1.2.0

RTTY-Programm für den **Yaesu FT-991A**, Windows 10/11, ohne Installation: zip entpacken, `RTTY-FT991A.exe` starten.

**Treiber:** Für CAT braucht der FT-991A den **CP210x-USB-Treiber** (Virtual COM Port) von Silicon Labs: [USB to UART Bridge VCP Drivers](https://www.silabs.com/developers/usb-to-uart-bridge-vcp-drivers?tab=downloads) („CP210x Universal Windows Driver“). Im Programm dann den **Enhanced COM Port** wählen. Wer CWKey FT-991A Edition nutzt, hat ihn schon. Die USB-Soundkarte des FT-991A braucht keinen Treiber, virtuelle Audiokabel sind nicht nötig.

![Hauptfenster](https://raw.githubusercontent.com/da6nel/rtty-ft991a/v1.2.0/docs/bilder/hauptfenster.png)

**Neu in 1.2.0**
* **WWA-Alarm für den World Wide Award (01.–31.01.2027)** wie in CWKey 0.9.11, hier für RTTY: Die Alarmleiste über dem Wasserfall zeigt die Sonderstationen (alle 96 der Teamseite), die gerade **in RTTY** gemeldet werden und **heute auf diesem Band noch fehlen**. Klick = Frequenz und Rufzeichen übernehmen. Quellen: Reverse Beacon Network, eigener DX-Cluster, eigener Decoder.
* Fenster **„Liste ›“** mit allen gemeldeten Stationen, „heute gearbeitet“ je Band und **vorläufigen Punkten** (RTTY 5 je QSO, Digi-Stufen 400/800/1500). Gewertet wird nur, was auf [hamaward.cloud](https://hamaward.cloud/wwa) steht. Liste bearbeitbar, weitere Aktionen per „Neue Aktion (Kopie)“.
* **Frequenzfeld als Funkgeräte-Display:** Anzeigefelder für CAT, RX, TX, Betriebsart, REV und Band, darunter Schnittstelle und Abstimmschritt. **OFFLINE** ohne Verbindung, **CONNECTING** beim Verbinden, beim Senden **ON AIR** mit Leistung, SWR und Sendezeit. In allen vier Stilen (⚙ › Anzeige).

![Display](https://raw.githubusercontent.com/da6nel/rtty-ft991a/v1.2.0/docs/bilder/display-zustand.png)

**Aktualisieren:** alte Version beenden, zip entpacken, starten. Einstellungen und Logbuch bleiben erhalten.

**Alle Funktionen**

* Drei Decoder (IonoTTY: ML, ATC, KI) mit **Abstimmung pro Zeichen** und **Kontextkorrektur**
* Wasserfall über die ganze Bandbreite mit Baudot-Bits, **DX-Cluster-Spots** als Rufzeichen, RTTY-Bandplan
* AFSK in DATA-LSB, CAT FT-991A (COM oder rigctld), Lizenzwächter
* Makros F1–F8 in drei Ebenen, **CQ-Automatik**, **Contest** mit F9/F10, Cabrillo und ADIF
* QSO-Assistent mit Auto-Ausfüllen und Stationsdaten von QRZ.com, Logbuch mit QRZ.com/HRDLog-Upload
* Funkgeräte-Display und S-Meter in mehreren Stilen, WWA-Alarm mit Stationsliste
* Einstellungen sichern/laden, Aufnahme als WAV

Anleitung, FT-991A-Menüeinstellungen und Hinweise für kleine Bildschirme: [README](https://github.com/da6nel/rtty-ft991a#readme).

**Original:** [IonoTTY](https://github.com/ok2zaw/IonoTTY) von OK2ZAW (GPL-3.0). **Bearbeitet und erweitert von DA6NEL.**
Lizenz: GPL-3.0-or-later.
