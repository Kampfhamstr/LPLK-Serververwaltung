# LPLK_Maps 0.4.36: einzelne nicht erreichbare Workshop-Karten

Ein nicht erreichbares Workshop-Item darf die Aktualisierung der anderen Karten nicht verhindern. Der Sammelabruf verarbeitet deshalb jeden von Steam ausdrücklich zurückgegebenen Item-Status einzeln. Erreichbare Karten werden normal aktualisiert. Bekannte nicht erreichbare Karten behalten Namen, Messwerte, manuelle Sperren und Spielergrenzen, bekommen aber `WorkshopResult != 1` und werden vorübergehend aus der Auswahl ausgeschlossen. Unbekannte fehlerhafte IDs erzeugen keine künstlichen Karteneinträge und keine NEW-Aktivierung.

Die Sperre gilt für Nominierungen, Abstimmungen, Leerlaufrotation und administrative Mapauswahl; auch ein bereits vorgemerkter, noch nicht an die Engine übergebener Wechsel wird vor Ausführung erneut geprüft. Bei später wieder erfolgreichem Steam-Abruf wird der technische Fehlerzustand aufgehoben. Manuelle Sperren bleiben bestehen; geänderte Workshop-Revisionen verlangen erneut gültige Messungen. HTTP-/Verbindungsfehler, unvollständige Antworten sowie doppelte oder fremde IDs brechen weiterhin den gesamten fraglichen Abruf ab und bewahren den vorherigen Katalog. Das schützt vor unvollständigen oder unzuverlässigen Daten.

## Prüfung am 05.12.2026

- 277 Map-/Menüprüfungen einschließlich Fehlerisolation, Wiederherstellung, manueller Regeln, Vorauswahl und Altformaten bestanden.
- 449 vollständige Kompatibilitätsprüfungen, 235 Frameworkverweise, API-Basis 1.4.14 bestanden. Bekannte CS0436-Warnungen der Testfixtures bleiben bestehen.
- Auf dem leeren CS2-Testserver mit SwiftlyS2 1.5.4 nativ geladen: alle 23 Plugins Loaded.
- Echte Steam-Abfrage einer Sammlung mit fünf erreichbaren Einträgen und nicht erreichbarer Factory `3576424569`: erfolgreicher Teilabgleich, Factory-Status 9, erreichbare Kontrollkarte `3413201520` bestätigt.
- Anschließend ursprüngliches Testprofil wiederhergestellt. Prozess, Ausgangsmap, andere Plugins, Framework, Konfigurationen, Mapregeln und NEW-Zeitpunkte erhalten; keine Spielthread-Dateilesezugriffe oder gemeldeten Pluginfehler.
- Keine menschliche Clientabnahme, daher Vorabversion. Der geänderte Pluginstand wurde nur auf dem Testserver installiert.

Auf The Hidden Headshot wurde auf ausdrücklichen Benutzerauftrag ausschließlich Factory im vorhandenen 0.4.22-Katalog deaktiviert und in die Ausschlussliste aufgenommen. Alle anderen Katalogeinträge und der Serverprozess blieben erhalten; 14 Plugins geladen. Die neue Pluginversion wurde dort noch nicht übernommen. Ein direkt außerhalb des Plugins gesendeter Engine-Befehl wird durch diese Katalogsperre nicht verhindert.

Die Ersatzkartenprüfung ist ein eigener Vorgang. Download und technische Vermessung schalten keine Karte für Produktion frei und starten keine NEW-Frist. Konkrete Spielergrenzen und Übernahme werden separat freigegeben.
