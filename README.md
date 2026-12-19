# RTTY · FT-991A Edition · DA6NEL

Testversion 0.1 (nur Windows) eines RTTY-Programms für den Yaesu FT-991A.

* **Empfang:** die drei Decoder von [IonoTTY](https://github.com/ok2zaw/IonoTTY) (OK2ZAW)
  laufen gleichzeitig: **ML** (Einzelton/Max-Likelihood), **ATC** (Bayes) und **KI** (DeepRTTY, neuronales Netz).
  Neu in dieser Edition:
  * **Abstimmung pro Zeichen**, gewichtet nach Signalgüte. Sind sich die Decoder uneinig, wird das Zeichen
    **gedimmt** angezeigt (unsicher). Die Vergleichszeilen darunter zeigen alle drei Decoder, rot = überstimmt.
  * **Soft-Decisions pro Baudot-Bit**: im Wasserfall unter jedem Buchstaben Start-, 5 Daten- und Stoppbit.
  * **Kontextkorrektur**: verlorenes LTRS/FIGS (z. B. `:1` → `CQ`, `UR TOO` → `UR 599`), unsichere Zeichen in
    bekannten Rufzeichen, RST. Korrigierte Zeichen sind gestrichelt unterstrichen, das Original steht im Tooltip.
* **Senden:** AFSK in **DATA-LSB** (Mark 2125 Hz, Space 2295 Hz), PTT über CAT, F1–F8-Makros, Sende-Zeitlimit.
* **Aus der CWKey FT-991A Edition 0.9.9:** CAT direkt über COM oder Hamlib `rigctld`, Frequenz-/Bandanzeige,
  Lizenzwächter (Klasse A/E/N), Rig-Leiste (Filter, NB, DNR, Notch, ATT, IPO, Leistung, TUNE), S-Meter,
  ALC/SWR beim Senden, cty.dat-Prüfung der Rufzeichen, ADIF-Logbuch, Schrift DA6NEL Mono.

## Installation

1. Die zip-Datei `RTTY-FT991A-win-x64.zip` entpacken (z. B. nach `C:\Programme\RTTY-FT991A`).
2. `RTTY-FT991A.exe` starten. .NET muss nicht installiert sein.
3. Den Yaesu-USB-Treiber (CP210x) wie für CWKey installiert lassen.

Einstellungen und Logbuch liegen in `%APPDATA%\RTTY-FT991A`.

## FT-991A einstellen

| Menü | Einstellung |
|---|---|
| 031 CAT RATE | 38400 bps |
| 033 CAT RTS | ENABLE (das Programm setzt RTS, wie CWKey) |
| 070 DATA IN SELECT | REAR |
| 071 DATA PTT SELECT | DAKY |
| 072 DATA PORT SELECT | USB |
| 073 DATA OUT LEVEL | Empfangspegel zum PC (bei Bedarf anpassen) |

Im Programm unter **Einstellungen › Funkgerät** den **Enhanced COM Port** wählen (wie bei CWKey) und unter
**Audio** Ein- und Ausgang „USB Audio CODEC“. Beim Verbinden stellt das Programm auf **DATA-LSB**.
Den **Sendepegel** so wählen, dass die ALC kaum ausschlägt. RTTY ist Dauerstrich: Leistung lieber auf 50 W.

Wenn CWKey oder ein anderes Programm den COM-Port schon belegt, „Hamlib rigctld“ oder „Ohne Steuerung“ wählen.

## Bedienung

* **Wasserfall:** Klick auf ein Signal rastet Mark und Space ein. Mausrad zoomt, Ziehen verschiebt, Doppelklick
  zentriert wieder auf das Signal.
* **Makros in drei Ebenen** wie in der CWKey FT-991A Edition 0.9.9: 1 Standard, 2 Ragchew, 3 Contest
  (Strg + 1/2/3 oder die Ziffern links neben F1). Rechtsklick auf eine Taste bearbeitet das Makro.
* **Contest (Ebene 3):** Contest-Leiste mit Austausch und laufender Nummer, F9 loggt und zählt weiter, F10 verwirft.
  Doppelte Stationen (gleiches Band) werden rot gemeldet. Das Contest-Logbuch exportiert Cabrillo 3.0 (Mode RY) und
  ADIF. Vorlagen: OK DX RTTY, CQ WW RTTY, ARRL RTTY Roundup, BARTG HF RTTY, Allgemein (RST + Nummer).
  Die Contest-Logs liegen in `Dokumente\RTTY-FT991A\Contest`.

* Im Wasserfall auf das Signal klicken: das setzt den Mark-Ton (bernstein), Space liegt 170 Hz darüber (cyan).
* Das Abstimmkreuz rechts zeigt Mark (waagrecht) und Space (senkrecht); sauber abgestimmt ist es ein Kreuz.
* Rufzeichen im Text anklicken übernimmt es in den QSO-Assistenten; Strg+L loggt.
* Text eingeben und Enter sendet; F1–F8 sind Makros; Esc bricht das Senden sofort ab.
* **Aufnahme** schneidet das Empfangsaudio als WAV in `%APPDATA%\RTTY-FT991A\Aufnahmen` mit.
  Diese Aufnahmen brauchen wir für die Testbank mit echten FT-991A-Signalen.

## Testbank

`rtty-cli bench <Ordner>` misst die Zeichenfehlerrate (CER) jedes Decoders, der Abstimmung und der
Korrektur. Der Ordner enthält WAV-Dateien, gleichnamige `.txt` mit dem gesendeten Text und eine `manifest.csv`
(Format wie in IonoTTY `WAV-test`).

Ergebnis mit den Aufnahmen aus IonoTTY (mittlere CER, kleiner ist besser):

| Satz | ML | ATC | KI | Abstimmung | + Korrektur |
|---|---|---|---|---|---|
| set1 (22 Dateien, verschiedene Baud/Shift, +30…−5 dB) | 11,5 % | 16,5 % | 14,2 % | **1,3 %** | 1,3 % |
| set2 (27 Dateien, schwer: −6…−10 dB, QSB, QRM) | 46,6 % | 45,9 % | 13,8 % | **13,8 %** | 13,7 % |

Bei 45,45 Bd / 170 Hz trägt der KI-Decoder fast alles, die Abstimmung folgt ihm und markiert, wo ML und ATC
anderer Meinung sind. Bei 50/75 Bd oder 850 Hz Shift arbeitet der KI-Decoder nicht, dann entscheiden ML und ATC.

## Bekannte Grenzen der Testversion

* Der KI-Decoder läuft nur bei 45,45 Bd / 170 Hz und ist 1,5–6 s verzögert. Bis er läuft, zeigt die
  Abstimmung zuerst ML/ATC an.
* Die Decoder sind nicht für mehrere gleichzeitige Instanzen gebaut: ein Programm, ein Empfangskanal.
* Senden nur per AFSK in DATA-LSB. FSK über DTR/RTS kommt später.
* Bei reinem `RYRYRY` kann die Bit-Synchronisation um ein Bit verrutschen (`UJUJ`); normaler Text rastet richtig ein.
* Die Kontextkorrektur ist mit Testfällen geprüft, aber noch nicht mit echten Signalen.

## Bauen

```
cmake -S native -B build-win -DCMAKE_TOOLCHAIN_FILE=$PWD/native/mingw-w64.cmake && cmake --build build-win
dotnet publish src/Rtty.App -c Release -r win-x64 -p:RttyEngDir=build-win
```

Unter Linux baut `cmake -S native -B native/build` die `librttyeng.so` für `dotnet test`.
GitHub Actions baut bei jedem Push die zip-Datei (siehe `.github/workflows/build.yml`).

## Lizenz

GPL-3.0-or-later, wie IonoTTY. Siehe `LICENSE` und `THIRD-PARTY-NOTICES.txt`.
