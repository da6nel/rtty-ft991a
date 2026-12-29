**Testversion – nur zum Ausprobieren.** Windows 10/11. `RTTY-FT991A-Setup.exe` herunterladen und öffnen. Einstellungen und Logbuch bleiben erhalten. Wer nichts installieren möchte, nimmt wie bisher die zip-Datei.

Windows warnt beim Setup, weil es nicht signiert ist: „Weitere Informationen“ › „Trotzdem ausführen“.

**Neu in 1.3.2: der QSO-Assistent aus CWKey 0.9.13, für RTTY angepasst**
* **Dein Log hilft mit:** Steht die Station schon im Log, zeigt ein roter Balken, wann und auf welchem Band ihr zuletzt gefunkt habt. Name, QTH und Locator werden eingetragen, auch ohne QRZ.com. „alle 3 ›“ öffnet das Logbuch mit genau diesen QSOs.
* **Mehr aus dem Text:** Orte mit mehreren Wörtern („BAD ISCHL“) und der **Locator**. Er geht mit ins Log (ADIF-Feld GRIDSQUARE), die Entfernung richtet sich danach. „TOO“ hinter RST wird als 599 gelesen.
* **Herkunft:** Über jedem Feld steht „gehört 2×“, „aus Log“ oder „QRZ.com“. Gestrichelter Rand heißt: erst einmal gehört. Was du selbst schreibst, bleibt stehen.
* **Rapport vorschlagen:** Aus S-Meter und Rauschabstand kommt ein Vorschlag wie „579?“. Eingetragen wird er nur mit einem Klick und nur für diese Station.
* **Ans Loggen erinnern:** Nach 73 oder SK erscheint „73 gehört, noch nicht im Log“, und LOG QSO leuchtet. Geloggt wird erst mit deinem Klick.
* **Makros:** Die mitgelieferten Makros der Ebenen 1 und 2 geben den Rapport aus „RST gesendet“ statt fest 599. Selbst geänderte Makros bleiben; dort hilft der Platzhalter `{RST}`.
* Im Contest bleibt alles, wie es war.

**Behoben in 1.3.1**
* Im Vollbild minimiert und über die Windows-Leiste zurückgeholt, blieb das Fenster stehen und zeigte nichts mehr an.
* Der Knopf „–“ im Vollbild ist entfernt. Minimieren geht weiter über das Symbol in der Windows-Leiste oder mit Windows + D.

**Neu in 1.3.0**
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

**Noch nicht am echten FT-991A geprüft.** Rückmeldungen helfen am meisten zu: Rapportvorschlag und Erinnerung im QSO-Assistenten, DX-Cluster-Spots, S-Meter beim Senden, Vollbild mit zwei Monitoren.

Die aktuelle Vollversion steht unter [Releases](https://github.com/da6nel/rtty-ft991a/releases/latest). Anleitung und FT-991A-Menüeinstellungen: [README](https://github.com/da6nel/rtty-ft991a#readme).
