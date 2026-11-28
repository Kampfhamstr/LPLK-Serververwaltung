# Lauftext im Mapvote – LPLK_Maps 0.4.34

Alle auswählbaren Karteneinträge im Mapvote verwenden den nativen Textstil `ScrollLeftLoop`. Wenn der Name mit Spielergrenzen und anderen Zusätzen nicht in die Menüzeile passt, läuft der Text wiederholt nach links. Kurze Texte bleiben durch die normale Breitenprüfung des Menüsystems ruhig. Der vollständige Text bleibt erhalten; es gibt keine zusätzliche Kürzung im Plugin.

Die Änderung gilt für alle Mapvote-Kandidaten, auch nominierte Karten und neue Workshopkarten. Auswahl, Stimmenzählung, Navigation und Spielergrenzen bleiben erhalten. Die bestehende Scroll-Navigation des Menüs ist davon unabhängig. Nominate und die Verwaltungsmenüs behalten ihre bisherigen Textstile.

Die NEW-Regel bleibt unverändert: genau drei Tage Vorrang und besondere Hervorhebung ab erster Freischaltung, anschließend nur hellgrünes NEW bis insgesamt 14 Tage. Bestehende Aktivierungszeiten werden nicht zurückgesetzt. Die zuvor korrigierten Umlaute und Trennzeichen bleiben erhalten.

## Prüfstand

- 250 bestehende Map-/Menüprüfungen bestanden.
- 445 vollständige Kompatibilitätsprüfungen bestanden; 233 Frameworkverweise aufgelöst.
- Kompiliert gegen die weiterhin festgeschriebene SwiftlyS2-API 1.4.14. Der Lauftext verwendet die vorhandene Framework-Funktion und keinen eigenen Timer.
- Native Serverprüfungen bestätigen die Version und den Erhalt von Mapregeln, Aktivierungszeiten, Konfigurationen und laufendem Serverprozess während der Plugin-Neuladung.
- Eine menschliche Sichtabnahme der Bewegung im CS2-Client steht aus. Die Ausgabe ist deshalb als Vorabversion gekennzeichnet.

Die bestehende transitive NuGet-Warnung zu MySqlConnector 2.4.0 und die doppelten Typdefinitionen im Kompatibilitäts-Testgerüst sind in den lokalen Testprotokollen dokumentiert. Die Prüfungen selbst enden erfolgreich.

Die am selben Tag behobenen Workshopdownloads und fünf Kartentests sind ein gesonderter Betriebsauftrag. Etwaige dafür notwendige leere Serverneustarts sind keine Voraussetzung der Lauftext-Funktion.
