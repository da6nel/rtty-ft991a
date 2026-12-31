## RTTY · FT-991A Edition · DA6NEL – Vollversion 1.3.2

RTTY-Programm für den **Yaesu FT-991A**, Windows 10/11. `RTTY-FT991A-Setup.exe` herunterladen und öffnen. Ohne Installation: zip entpacken, `RTTY-FT991A.exe` starten.

Windows warnt beim Setup, weil es nicht signiert ist: „Weitere Informationen“ › „Trotzdem ausführen“.

**Aktualisieren:** alte Version beenden, Setup öffnen. Einstellungen und Logbuch bleiben erhalten, auch wenn du bisher die zip-Datei benutzt hast.

**Treiber:** Für CAT braucht der FT-991A den **CP210x-USB-Treiber** (Virtual COM Port) von Silicon Labs: [USB to UART Bridge VCP Drivers](https://www.silabs.com/developers/usb-to-uart-bridge-vcp-drivers?tab=downloads) („CP210x Universal Windows Driver“). Im Programm dann den **Enhanced COM Port** wählen. Wer CWKey FT-991A Edition nutzt, hat ihn schon. Die USB-Soundkarte des FT-991A braucht keinen Treiber, virtuelle Audiokabel sind nicht nötig.

![Hauptfenster](https://raw.githubusercontent.com/da6nel/rtty-ft991a/v1.3.2/docs/bilder/hauptfenster.png)

**Neu seit 1.2.0: der QSO-Assistent**
* **Dein Log hilft mit:** Steht die Station schon im Log, zeigt ein roter Balken, wann und auf welchem Band ihr zuletzt gefunkt habt. Name, QTH und Locator werden eingetragen, auch ohne QRZ.com. „alle 3 ›“ öffnet das Logbuch mit genau diesen QSOs.
* **Mehr aus dem Text:** Orte mit mehreren Wörtern („BAD ISCHL“) und der **Locator**. Er geht mit ins Log (ADIF-Feld GRIDSQUARE), die Entfernung richtet sich danach. „TOO“ hinter RST wird als 599 gelesen.
* **Herkunft:** Über jedem Feld steht „gehört 2×“, „aus Log“ oder „QRZ.com“. Gestrichelter Rand heißt: erst einmal gehört. Was du selbst schreibst, bleibt stehen.
* **Rapport vorschlagen:** Aus S-Meter und Rauschabstand kommt ein Vorschlag wie „579?“. Eingetragen wird er nur mit einem Klick und nur für diese Station.
* **Ans Loggen erinnern:** Nach 73 oder SK erscheint „73 gehört, noch nicht im Log“, und LOG QSO leuchtet. Geloggt wird erst mit deinem Klick.
* **Makros:** Die mitgelieferten Makros der Ebenen 1 und 2 geben den Rapport aus „RST gesendet“ statt fest 599. Selbst geänderte Makros bleiben; dort hilft der Platzhalter `{RST}`.
* Im Contest bleibt alles, wie es war.

![QSO-Assistent: aus dem Log, aus dem Text, Erinnerung ans Loggen](https://raw.githubusercontent.com/da6nel/rtty-ft991a/v1.3.2/docs/bilder/assistent.png)

**Außerdem neu**
* **Installationsassistent** mit Desktop-Verknüpfung, Startmenü-Eintrag und Deinstallation. CWKey und RTTY lassen sich nebeneinander installieren.
* **Neues Logo** im Programm, im Setup und auf dem Desktop.
* **S-Meter „Flachinstrument“** (⚙ › Anzeige): waagerechte Skala in den Farben der Frequenzanzeige, beim Senden mit Leistung, SWR und ALC.
* **Bernstein-LCD beleuchtet** wie das Zeigerinstrument.
* **⚙ › Anzeige wirkt sofort**, mit bewegtem Beispiel. „Speichern“ behält die Auswahl, „Abbrechen“ stellt den alten Stand her.
* **Vollbild** mit **F11** oder dem Knopf oben rechts. **Esc** bleibt allein für den Sende-Stopp.
* **Fenster merken:** Größe, Platz und Vollbild sind beim nächsten Start wie zuletzt.
* **Abdunkeln:** Hinter Einstellungen und Logbuch wird das Hauptfenster dunkel.
* **DX-Cluster ohne Log4OM:** voreingestellt ist G6NHU-2 (`dxspider.co.uk:7300`), Auswahl unter ⚙ › Logbuch. RTTY-Skimmer-Spots werden dort automatisch angefordert. Steht noch Log4OM auf diesem PC drin und antwortet dort nichts, stellt das Programm einmalig um.
* **DX-Alarm** mit eigener Wunschliste: Knopf **„DX“**, eine Station je Zeile, auch mit Platzhaltern (`VP8*`). Die blaue Leiste erscheint, wenn eine davon in RTTY gemeldet wird und auf diesem Band in RTTY noch fehlt.
* **Update-Hinweis:** Neue Vollversionen meldet das Programm oben im Fenster.

**Verbessert**
* Der Zeiger des S-Meters bleibt an den Anschlägen im Zifferblatt.
* Neu installiert startet das Programm ohne Rufzeichen. Senden, DX-Cluster und Reverse Beacon Network gehen erst, wenn unter ⚙ › Station eines eingetragen ist.

**Alle Funktionen**

* Drei Decoder (IonoTTY: ML, ATC, KI) mit **Abstimmung pro Zeichen** und **Kontextkorrektur**
* Wasserfall über die ganze Bandbreite mit Baudot-Bits, **DX-Cluster-Spots** als Rufzeichen, RTTY-Bandplan
* AFSK in DATA-LSB, CAT FT-991A (COM oder rigctld), Lizenzwächter
* Makros F1–F8 in drei Ebenen, **CQ-Automatik**, **Contest** mit F9/F10, Cabrillo und ADIF
* QSO-Assistent mit eigenem Log, Auto-Ausfüllen, Rapportvorschlag und Stationsdaten von QRZ.com, Logbuch mit QRZ.com/HRDLog-Upload
* Funkgeräte-Display und S-Meter in mehreren Stilen, Vollbild, WWA-Alarm mit Stationsliste, DX-Alarm
* Einstellungen sichern/laden, Aufnahme als WAV

Anleitung, FT-991A-Menüeinstellungen und Hinweise für kleine Bildschirme: [README](https://github.com/da6nel/rtty-ft991a#readme).

**Original:** [IonoTTY](https://github.com/ok2zaw/IonoTTY) von OK2ZAW (GPL-3.0). **Bearbeitet und erweitert von DA6NEL.**
Lizenz: GPL-3.0-or-later.
