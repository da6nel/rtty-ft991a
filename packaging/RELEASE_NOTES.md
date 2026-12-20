## RTTY · FT-991A Edition · DA6NEL – Vollversion 1.1.0

RTTY-Programm für den **Yaesu FT-991A**, Windows 10/11, ohne Installation: zip entpacken, `RTTY-FT991A.exe` starten.

**Treiber:** Für CAT braucht der FT-991A den **CP210x-USB-Treiber** (Virtual COM Port) von Silicon Labs: [USB to UART Bridge VCP Drivers](https://www.silabs.com/developers/usb-to-uart-bridge-vcp-drivers?tab=downloads) („CP210x Universal Windows Driver“). Im Programm dann den **Enhanced COM Port** wählen. Wer CWKey FT-991A Edition nutzt, hat ihn schon. Die USB-Soundkarte des FT-991A braucht keinen Treiber, virtuelle Audiokabel sind nicht nötig.

![Hauptfenster](https://raw.githubusercontent.com/da6nel/rtty-ft991a/claude/project-thread-vu99r2/docs/bilder/hauptfenster.png)

**Neu in 1.1.0**
* **Frequenzanzeige und S-Meter im Bernstein-Stil** wie in CWKey 0.9.10, wählbar unter ⚙ › Anzeige: Bernstein-LCD, Bernstein-VFD, Hell-LCD oder wie bisher; S-Meter als Zeiger, LCD-Segmente, Nacht-Glas oder aus. Klick auf eine Ziffer setzt den Abstimmschritt, Rechtsklick rundet.
* **Stationsdaten im QSO-Assistenten** wie in CWKey: Name, QTH, Locator von QRZ.com, Entfernung und Richtung, „Neu auf 80 m“, „Erstes QSO“, Letzte QSOs.
* **Trennen** gibt den COM-Port wirklich frei und hält Wasserfall und Decoder an.
* Einstellungen werden nicht mehr von einem zweiten offenen Fenster überschrieben.

**Alle Funktionen**

* Drei Decoder (IonoTTY: ML, ATC, KI) mit **Abstimmung pro Zeichen** und **Kontextkorrektur**
* Wasserfall über die ganze Bandbreite mit Baudot-Bits, **DX-Cluster-Spots** als Rufzeichen, RTTY-Bandplan
* AFSK in DATA-LSB, CAT FT-991A (COM oder rigctld), Lizenzwächter
* Makros F1–F8 in drei Ebenen, **CQ-Automatik**, **Contest** mit F9/F10, Cabrillo und ADIF
* QSO-Assistent mit Auto-Ausfüllen und Stationsdaten von QRZ.com, Logbuch mit QRZ.com/HRDLog-Upload
* Frequenzanzeige und S-Meter im Bernstein-Stil
* Einstellungen sichern/laden, Aufnahme als WAV

Anleitung, FT-991A-Menüeinstellungen und Hinweise für kleine Bildschirme: [README](https://github.com/da6nel/rtty-ft991a#readme).

**Original:** [IonoTTY](https://github.com/ok2zaw/IonoTTY) von OK2ZAW (GPL-3.0). **Bearbeitet und erweitert von DA6NEL.**
Lizenz: GPL-3.0-or-later.
