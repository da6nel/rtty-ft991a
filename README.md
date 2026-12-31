# RTTY · FT-991A Edition · DA6NEL

**Version 1.3.2 · Windows 10/11 · mit Setup oder ohne Installation**

RTTY-Programm für den **Yaesu FT-991A**: drei Decoder mit Abstimmung pro Zeichen, AFSK in DATA-LSB, CAT-Steuerung,
Makros mit CQ-Automatik, Contest-Betrieb, Logbuch mit QRZ/HRDLog-Upload, DX-Cluster-Spots im Wasserfall,
Funkgeräte-Display und S-Meter im Bernstein-Stil, Stationsdaten der Gegenstation von QRZ.com und
**WWA-Alarm** für den World Wide Award im Januar 2027.

> **Original:** [IonoTTY](https://github.com/ok2zaw/IonoTTY) von **OK2ZAW** (GPL-3.0).
> **Bearbeitet und erweitert von DA6NEL** (Daniel Gappel). Einzelheiten unter [Herkunft und Bearbeitung](#herkunft-und-bearbeitung).

![Hauptfenster](docs/bilder/hauptfenster.png)

## Neu in 1.3.2

* **QSO-Assistent:** zeigt aus deinem Log, wann ihr zuletzt gefunkt habt, trägt Name, QTH und Locator ein, schlägt den
  Rapport vor und erinnert nach 73 ans Loggen.
* **Installationsassistent** mit Desktop-Verknüpfung und neues **Logo**.
* **S-Meter „Flachinstrument“**, beleuchtetes Bernstein-LCD, Auswahl unter ⚙ › Anzeige sofort zu sehen.
* **Vollbild** mit F11, Fenstergröße und Platz werden gemerkt.
* **DX-Cluster ohne Log4OM** voreingestellt, mit den Meldungen der RTTY-Skimmer.
* **DX-Alarm** mit eigener Wunschliste (Knopf „DX“) und **Hinweis auf neue Versionen**.

![QSO-Assistent: aus dem Log, aus dem Text, Erinnerung ans Loggen](docs/bilder/assistent.png)

## Neu in 1.2.0

* **WWA-Alarm** für den [World Wide Award](https://hamaward.cloud/wwa) (01.–31.01.2027): zeigt, welche der 96
  Sonderstationen gerade in RTTY gemeldet werden und heute auf dem Band noch fehlen. Ein Klick stellt sie ein.
* **Frequenzfeld als Funkgeräte-Display** wie in CWKey FT-991A Edition 0.9.11: OFFLINE, CONNECTING, Empfang und
  ON AIR mit Leistung, SWR und Sendezeit.

![Display: getrennt, beim Verbinden, Empfang, Senden](docs/bilder/display-zustand.png)

## Download

Die aktuelle Version steht unter **[Releases](https://github.com/da6nel/rtty-ft991a/releases/latest)**:
`RTTY-FT991A-Setup.exe` herunterladen und öffnen. Windows warnt, weil das Setup nicht signiert ist: „Weitere
Informationen“ › „Trotzdem ausführen“. Ohne Installation: `RTTY-FT991A-win-x64.zip` entpacken und `RTTY-FT991A.exe` starten.
.NET muss nicht installiert sein.

Einstellungen und Logbuch liegen in `%APPDATA%\RTTY-FT991A`, Contest-Logs in `Dokumente\RTTY-FT991A\Contest`.

### Treiber (Windows)

* **CAT (Steuerung):** Der FT-991A meldet sich am USB-Anschluss mit einem Silicon-Labs-Baustein **CP210x**. Dafür muss
  der **CP210x-USB-Treiber (Virtual COM Port)** installiert sein: Download bei Silicon Labs unter
  [USB to UART Bridge VCP Drivers](https://www.silabs.com/developers/usb-to-uart-bridge-vcp-drivers?tab=downloads)
  („CP210x Universal Windows Driver“), alternativ der Yaesu-Treiber von der FT-991A-Seite bei Yaesu (Downloads/Files).
  Danach erscheinen im Geräte-Manager zwei COM-Ports: **Enhanced COM Port** (CAT, diesen im Programm wählen) und
  **Standard COM Port**. Wer CWKey FT-991A Edition schon nutzt, hat den Treiber bereits.
* **Audio:** Die eingebaute USB-Soundkarte („USB Audio CODEC“) braucht **keinen** Treiber, Windows erkennt sie
  selbst. Virtuelle Audiokabel sind nicht nötig.

## Funktionen

**Empfang**
* Die drei Decoder von IonoTTY laufen gleichzeitig: **ML** (Einzelton/Max-Likelihood), **ATC** (Bayes) und **KI**
  (DeepRTTY, neuronales Netz).
* **Abstimmung pro Zeichen** (neu, DA6NEL), gewichtet nach Signalgüte. Sind sich die Decoder uneinig, wird das Zeichen
  gedimmt angezeigt. Der **Vergleich** darunter zeigt alle drei Decoder einzeln, rot = überstimmt.
* **Kontextkorrektur** (neu, DA6NEL): verlorenes LTRS/FIGS (`:1` → `CQ`, `UR TOO` → `UR 599`), unsichere Zeichen in
  bekannten Rufzeichen, Rapporte. Korrigierte Zeichen sind gestrichelt unterstrichen, das Original steht im Tooltip.
* **Wasserfall** über die ganze Bandbreite (oben → unten), Mausrad-Zoom, ziehbar. Darunter jeder Buchstabe mit
  seinen Baudot-Bits (Start, 5 Daten, Stopp).
* **DX-Cluster-Spots** als hellblaue ◆-Rufzeichen über dem Signal (Telnet; voreingestellt G6NHU-2, Auswahl
  unter ⚙ › Logbuch, auch Log4OM oder eine eigene Adresse).
  Ein Klick auf das Rufzeichen stimmt ab. Unten rechts im Wasserfall steht der Zustand der Verbindung.
* **RTTY-Bandplan** (IARU Region 1): die Bandkachel zeigt, ob man im RTTY-Bereich ist.

**Anzeige** (wie CWKey FT-991A Edition 0.9.11, einstellbar unter **⚙ › Anzeige**)
* **Frequenzfeld als Funkgeräte-Display** (neu in 1.2) in vier Stilen: **Nacht-Glas**, **Bernstein-LCD**
  (voreingestellt), **Bernstein-VFD** (glühend) und **Hell-LCD**. Oben Anzeigefelder für CAT, RX, TX, Betriebsart, REV
  und Band, unten Schnittstelle und Abstimmschritt. Ohne Verbindung steht dort **OFFLINE**, beim Verbinden
  **CONNECTING**. Beim Senden wird die Beleuchtung rötlich und zeigt **ON AIR, Leistung, SWR und Sendezeit**. Klick auf eine Ziffer setzt den Abstimmschritt (Strich darunter), das Mausrad neben den Ziffern stimmt
  in diesem Schritt ab, über einer Ziffer in genau dieser Stelle. Rechtsklick rundet ab dort (3.591.270 → 3.591.000).
* **S-Meter** neben der Frequenz, oben und unten bündig mit dem Frequenzfeld: **Zeiger** (hinterleuchtetes
  Bernstein-Instrument, voreingestellt), **LCD-Segmente**, **Nacht-Glas**, **Flachinstrument** (waagerechte Skala) oder aus. Empfang: S-Stufe vom FT-991A (SM0).
  Senden: Leistung, SWR und ALC (RM5, RM6, RM4).

**Senden**
* AFSK in **DATA-LSB** (Mark 2125 Hz, Space 2295 Hz), PTT über CAT, Sende-Zeitlimit, Lizenzwächter (Klasse A/E/N).
* **Makros F1–F8 in drei Ebenen**: 1 Standard, 2 Ragchew, 3 Contest. Bearbeiten über den Stift in der Taste oder
  per Rechtsklick.
* **CQ-Automatik** auf F1 (↻ oder Umschalt + F1): Pause, höchstens Rufe/Minuten, stoppt, sobald jemand antwortet.

**QSO und Log**
* **QSO-Assistent**: Rufzeichen anklicken übernimmt es. RST, Name, QTH, Locator und Contest-Austausch werden aus dem Text
  erkannt und automatisch eingetragen (grüner Rand; gestrichelt: erst einmal gehört). Bekannte Stationen kommen aus dem eigenen Log
  (blauer Rand). „579?“ ist ein Rapportvorschlag zum Anklicken, nach 73 oder SK leuchtet LOG QSO. Das ✕ im Rufzeichenfeld leert Rufzeichen und Assistent.
* **Stationsdaten der Gegenstation** (neu in 1.1, wie CWKey): Name, QTH und Locator von **QRZ.com** (XML-Abo nötig,
  Benutzername und Passwort unter ⚙ › Logbuch, „Prüfen“ testet die Anmeldung), Entfernung und Richtung vom eigenen
  Locator, Präfix und Kontinent, „Neu auf 80 m“, „Erstes QSO“ bzw. „Schon gearbeitet“ und **Letzte QSOs** (Klick
  übernimmt das Rufzeichen). Ohne QRZ zeigt der Assistent Land und Entfernung zur Landesmitte.
* **Logbuch-Fenster** mit Suche und Filter, ADIF-Export (fester Export-Pfad oder „Speichern unter …“),
  Upload zu **QRZ.com** und **HRDLog**.
* **Contest** (Ebene 3): Contest-Leiste mit Austausch und laufender Nummer, **F9** loggt und zählt weiter,
  **F10** verwirft. Doppelte Stationen werden gemeldet. Export als Cabrillo 3.0 (Mode RY) und ADIF.
  Vorlagen: OK DX RTTY, CQ WW RTTY, ARRL RTTY Roundup, BARTG HF RTTY, Allgemein.

**Aktionen: WWA 01/2027** (neu in 1.2, wie CWKey FT-991A Edition 0.9.11)
* **Alarmleiste** über dem Wasserfall: die neueste der 96 WWA-Sonderstationen, die gerade **in RTTY** gemeldet wird und
  heute auf diesem Band noch fehlt. Klick stellt Frequenz (Mark) und Rufzeichen ein. Nur optisch, kein Ton.
* Quellen: **Reverse Beacon Network**, eigener DX-Cluster, eigener Decoder („gehört“).
* **„Liste ›“**: alle gemeldeten Stationen, „heute gearbeitet“ je Band, vorläufige Punkte (RTTY 5 je QSO, Digi-Stufen
  400/800/1500). Gewertet wird nur, was auf [hamaward.cloud](https://hamaward.cloud/wwa) steht.
* Liste bearbeiten, von der Teamseite einfügen, weitere Aktionen per „Neue Aktion (Kopie)“. Dateien liegen in
  `%APPDATA%\RTTY-FT991A\Aktionen`.

![WWA-Stationsliste](docs/bilder/wwa-liste.png)

**Sonstiges**
* CAT direkt über COM oder Hamlib `rigctld`, Rig-Leiste (Filter, NB, DNR, Notch, ATT, IPO, Leistung, TUNE).
  **Trennen** gibt den COM-Port frei und hält Audio, Wasserfall und Decoder an, **Verbinden** startet alles wieder.
* **Aufnahme** (● Rec): Empfang als WAV in `%APPDATA%\RTTY-FT991A\Aufnahmen`.
* **Einstellungen sichern/laden** als JSON-Datei (Einstellungsfenster unten links).
* **Info-Fenster**: Klick auf das Schild „RTTY · FT-991A Edition · DA6NEL“ oben rechts.

![Contest-Betrieb](docs/bilder/contest.png)

## FT-991A einstellen

| Menü | Einstellung |
|---|---|
| 031 CAT RATE | 38400 bps |
| 033 CAT RTS | ENABLE |
| 070 DATA IN SELECT | REAR |
| 071 DATA PTT SELECT | DAKY |
| 072 DATA PORT SELECT | USB |
| 073 DATA OUT LEVEL | Empfangspegel zum PC (bei Bedarf anpassen) |

Im Programm unter **⚙ › Funkgerät** den **Enhanced COM Port** wählen und unter **Audio** Ein- und Ausgang
„USB Audio CODEC“. Beim Verbinden stellt das Programm auf **DATA-LSB**. Den Sendepegel so wählen, dass die ALC kaum
ausschlägt. RTTY ist Dauerstrich: Leistung lieber auf 50 W.

Belegt CWKey oder ein anderes Programm den COM-Port schon, „Hamlib rigctld“ oder „Ohne Steuerung“ wählen.

## Bedienung

| Taste / Maus | Wirkung |
|---|---|
| Klick in den Wasserfall | Mark auf das Signal (Space 170 Hz darüber) |
| Mausrad im Wasserfall / Ziehen | Zoom / verschieben, Doppelklick zentriert |
| Klick auf eine Ziffer der Frequenz | Abstimmschritt dorthin |
| Mausrad über einer Ziffer / daneben | in dieser Stelle / im gewählten Schritt abstimmen |
| Rechtsklick auf eine Ziffer | ab dieser Stelle runden |
| Klick auf die WWA-Alarmleiste | Frequenz und Rufzeichen der Station übernehmen |
| Text eingeben + Enter | senden |
| F1–F8 | Makros der aktuellen Ebene |
| Umschalt + F1 | CQ-Automatik an/aus |
| Strg + 1 / 2 / 3 | Makro-Ebene wechseln |
| F9 / F10 (Contest) | QSO loggen und weiter / verwerfen |
| Strg + L | QSO ins Logbuch |
| F11 | Vollbild an/aus |
| Esc | Senden und CQ-Automatik sofort stoppen |
| Rufzeichen im Text anklicken | in den QSO-Assistenten übernehmen |

### Wenig Platz auf dem Bildschirm

Das Fenster passt sich an. Auf kleinen Bildschirmen oder mit Windows-Skalierung (z. B. 1920×1000 bei 125 %) werden
einzelne Bereiche verkleinert oder ausgeblendet, damit der dekodierte Text lesbar bleibt:

* **S-Meter:** bleibt so hoch wie das Frequenzfeld und wird bei wenig Platz schmaler (z. B. 1920 Punkte bei 130 %
  Skalierung). Erst unter etwa 1430 Punkten Fensterbreite blendet es sich aus, damit Verbinden, Logbuch und ⚙ oben
  rechts erreichbar bleiben.
* **Wasserfall:** ohne gespeicherte Höhe nimmt er knapp die Hälfte der Höhe (140–300 Punkte). Die Trennlinie unter dem
  Wasserfall lässt sich ziehen, die Höhe wird gespeichert.
* **Vergleich (KI/ML/ATC):** wird ausgeblendet, wenn die Decoder-Kachel niedriger als etwa 190 Punkte ist. Der Knopf
  zeigt dann **„Vergleich ⇕“** in grauer Schrift. Ein Klick darauf verkleinert den Wasserfall so weit, dass der
  Vergleich wieder passt.
* **„Rufzeichen erkannt“:** die Leiste wird unter etwa 140 Punkten Kachelhöhe ausgeblendet.
* **Dekodierter Text:** zeigt mindestens zwei Zeilen und scrollt immer zur neuesten Zeile.
* **Makrotasten:** lange Beschriftungen werden mit „…“ gekürzt. Der volle Text steht im Tooltip.
* **QSO-Assistent:** im Contest stehen RST und Austausch statt Name und QTH.

![Einstellungen](docs/bilder/einstellungen.png)

![Einstellungen › Anzeige](docs/bilder/anzeige.png)

Die vier Stile des Displays:

![Nacht-Glas, Bernstein-LCD, Bernstein-VFD, Hell-LCD](docs/bilder/frequenzanzeige.png)

## Herkunft und Bearbeitung

![Info-Fenster](docs/bilder/info.png)

Dieses Programm ist eine **bearbeitete Fassung** freier Software:

* **IonoTTY** von **OK2ZAW**: RTTY-Decoder A/B/C, AFSK-Modulator, Spektrum. GPL-3.0.
  <https://github.com/ok2zaw/IonoTTY>. Quelltext in `native/ionotty` (Stand `0a80f60`).
* **IonoSpotter** von **OK1HRA**: Teile des Decoderkerns in IonoTTY. GPL-3.0.
* **DeepRTTY** von **e04**: neuronales Netz und Gewichte. MIT-Lizenz.
* **CWKey FT-991A Edition 0.9.9–0.9.11** (IZ0JNY, IC8TEM, DA6NEL): CAT FT-991A, rigctld, Lizenzwächter, Makros, Contest,
  Logbuch, Design, Funkgeräte-Display und S-Meter, QRZ.com-Abfrage, WWA-Aktion. GPL-3.0. <https://github.com/da6nel/cwkey-ft991a>

**Bearbeitet von DA6NEL (2026).** Neu bzw. geändert: Abstimmung der drei Decoder pro Zeichen, Kontextkorrektur,
Oberfläche in C#/Avalonia, Wasserfall mit Baudot-Bits, QSO-Assistent mit Auto-Ausfüllen, DX-Cluster, Bandplan,
Einstellungen sichern/laden, Frequenzanzeige und S-Meter (Bernstein), Stationsdaten im QSO-Assistenten. In IonoTTY geändert: `native/ionotty/core/deep.c` und `deep.h` (Zeitstempel je Zeichen
für die Abstimmung). Geänderte Dateien tragen den Vermerk **DA6NEL**. Wer dieses Programm weiter verändert, muss nach
der GPL-3.0 die eigenen Änderungen kenntlich machen und die Hinweise auf das Original und auf DA6NEL erhalten.

Alle Fremdkomponenten mit Lizenzen stehen in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Testbank

`rtty-cli bench <Ordner>` misst die Zeichenfehlerrate (CER) jedes Decoders, der Abstimmung und der Korrektur
(WAV-Dateien mit gleichnamiger `.txt` und `manifest.csv`, Format wie IonoTTY `WAV-test`).

| Satz | ML | ATC | KI | Abstimmung |
|---|---|---|---|---|
| set1 (22 Dateien, verschiedene Baud/Shift, +30…−5 dB) | 11,5 % | 16,5 % | 14,2 % | **1,3 %** |
| set2 (27 Dateien, schwer: −6…−10 dB, QSB, QRM) | 46,6 % | 45,9 % | 13,8 % | **13,8 %** |

## Bekannte Grenzen

* Der KI-Decoder läuft nur bei 45,45 Bd / 170 Hz und ist 1,5–6 s verzögert. Bis dahin zeigt die Abstimmung ML/ATC.
* Ein Empfangskanal pro Programm. Ein Mehrkanal-Skimmer (eigene Rufzeichenerkennung im Wasserfall) ist geplant.
* Senden nur per AFSK in DATA-LSB. FSK über DTR/RTS ist geplant.

## Bauen

```
cmake -S native -B build-win -DCMAKE_TOOLCHAIN_FILE=$PWD/native/mingw-w64.cmake && cmake --build build-win
dotnet publish src/Rtty.App -c Release -r win-x64 -p:RttyEngDir=build-win
```

Bildschirmfotos ohne Funkgerät: `dotnet run -c Release --project tools/UiShot -- shots` (mit `readme` am Ende: Bilder für `docs/bilder`).
GitHub Actions baut bei jedem Push das Setup und die zip-Datei (`.github/workflows/build.yml`). Alte Testversionen räumt der
Workflow „Aufräumen“ weg (`.github/workflows/aufraeumen.yml`, nur von Hand: Actions › Aufräumen › Run workflow).

## Lizenz

Copyright © 2026 DA6NEL, auf Basis von IonoTTY © OK2ZAW.
GNU General Public License v3.0 oder später. Siehe [LICENSE](LICENSE). Ohne jede Gewährleistung.

73 de DA6NEL
