## RTTY FT-991A Edition 1.0.2 – Testversion (Frequenzanzeige + S-Meter)

**Neu in 1.0.2:** Das S-Meter erscheint jetzt auch bei Windows-Skalierung (z. B. 1920 px mit 125 %). Statt sich unter 1620 px auszublenden, wird es kleiner; erst unter etwa 1500 px Fensterbreite verschwindet es.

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
- In schmaleren Fenstern wird das S-Meter kleiner, unter etwa 1500 px Breite blendet es sich aus, damit Trennen, Logbuch und ⚙ erreichbar bleiben.

### So sieht es aus
*Aufgenommen am Rechner mit nachgebildetem Funkgerät.*

![Alle Stile](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/1-kopfzeile-varianten.png)

![Hauptfenster](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/2-hauptfenster.png)

![Einstellungen › Anzeige](https://github.com/da6nel/rtty-ft991a/raw/claude/project-thread-vu99r2/packaging/test-101/3-einstellungen-anzeige.png)

### Bitte prüfen
1. Stimmen S-Meter und Zeiger grob mit der Anzeige am FT-991A überein, beim Empfang und beim Senden (PO, SWR)?
2. Klick, Mausrad und Rechtsklick auf die Ziffern: stimmt das Gerät richtig ab?
