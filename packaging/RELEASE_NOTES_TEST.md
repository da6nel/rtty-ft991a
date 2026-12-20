## RTTY FT-991A Edition 1.0.6 – Testversion (Frequenzanzeige, S-Meter, Stationsdaten)

**Neu in 1.0.6:**
- **Stationsdaten im QSO-Assistenten wie in CWKey:** Name, QTH und Locator der Gegenstation von QRZ.com, Entfernung und Richtung von deinem Locator, „Neu auf 80 m“, „Erstes QSO“ bzw. „Schon gearbeitet“, Präfix und Kontinent, dazu „Letzte QSOs“ (Klick übernimmt das Rufzeichen). QRZ-Benutzername und -Passwort unter ⚙ › Logbuch eintragen („Prüfen“ testet die Anmeldung). Name und QTH von QRZ.com kommen nur in leere Felder.
- **Trennen** hält jetzt auch Audio, Wasserfall und Decoder an; „Verbinden“ startet alles wieder.
- **Einstellungen:** Ein zweites, noch offenes Programmfenster überschreibt beim Schließen keine neueren Einstellungen mehr. `rtty-log.txt` protokolliert beim Start und Speichern Frequenzanzeige und S-Meter – falls Einstellungen wieder verloren gehen, bitte diese Datei schicken.

![QSO-Assistent](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/4-qso-assistent.png)

**Neu in 1.0.5:** Das S-Meter ist jetzt genauso hoch wie das Frequenzfeld, oben und unten bündig, auch bei Windows-Skalierung. In schmalen Fenstern wird es schmaler, nicht niedriger.

**Neu in 1.0.4:** „Trennen“ oben rechts trennt jetzt wirklich: Der Knopf wechselt auf „Verbinden“, Frequenz und S-Meter gehen aus, ein erneuter Klick verbindet wieder (der Fehler bestand seit 0.1).

**Neu in 1.0.3:** Das S-Meter erscheint jetzt auch bei starker Windows-Skalierung im Vollbild (in 1.0.1 und 1.0.2 blieb es dort ausgeblendet). Es wird bei wenig Platz kleiner, der Programmname oben rechts kürzt sich; erst unter etwa 1430 px Fensterbreite blendet es sich aus.

**Testversion zum Ausprobieren.** Die aktuelle Vollversion bleibt 1.0.0. Windows, ohne Installation: zip entpacken, `RTTY-FT991A.exe` starten. Einstellungen und Logbuch bleiben erhalten.

### Neu: Frequenzanzeige und S-Meter im Bernstein-Stil (wie CWKey 0.9.10)
Einstellbar unter **⚙ › Anzeige**, wirkt sofort nach „Speichern“. Voreingestellt sind **Bernstein-LCD** und **Zeiger**.

**Frequenzanzeige:** Wie bisher (Nacht-Glas), Bernstein-LCD, Bernstein-VFD (glühend) oder Hell-LCD.
- Klick auf eine Ziffer setzt den Abstimmschritt (Strich darunter); das Mausrad neben den Ziffern stimmt in diesem Schritt ab.
- Mausrad über einer Ziffer stimmt in genau dieser Stelle ab.
- Rechtsklick auf eine Ziffer rundet ab dort (3.591.270 → 3.591.000).

**S-Meter** (neue Kachel neben der Frequenz): Kein S-Meter (wie bisher), Zeiger (hinterleuchtetes Bernstein-Instrument „SIGNAL LEVEL“), LCD-Segmente oder Nacht-Glas-Zeiger.
- Empfang: S-Stufe und ≈ dBm vom FT-991A (SM0).
- Senden: Leistung, SWR und ALC (RM5, RM6, RM4).
- In schmaleren Fenstern wird das S-Meter kleiner, unter etwa 1430 px Breite blendet es sich aus, damit Trennen, Logbuch und ⚙ erreichbar bleiben.

### So sieht es aus
*Aufgenommen am Rechner mit nachgebildetem Funkgerät.*

![Alle Stile](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/1-kopfzeile-varianten.png)

![Hauptfenster](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/2-hauptfenster.png)

![Einstellungen › Anzeige](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/3-einstellungen-anzeige.png)

### Bitte prüfen
1. Stimmen S-Meter und Zeiger grob mit der Anzeige am FT-991A überein, beim Empfang und beim Senden (PO, SWR)?
2. Klick, Mausrad und Rechtsklick auf die Ziffern: stimmt das Gerät richtig ab?
