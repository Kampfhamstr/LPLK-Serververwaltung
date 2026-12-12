# RTV-Countdown – Maps 0.4.39 und Surf 0.1.15

Nach einer erfolgreichen RTV-Auswahl zeigt der Server einen Countdown in der Bildschirmmitte mit dem Namen der Zielkarte. Bei drei Sekunden Restzeit folgen einmalig ein Alert und eine Chatmeldung. Der Mapwechsel wird frühestens drei Sekunden nach dieser Warnung angefordert.

Die bisher konfigurierte Wechselverzögerung bleibt erhalten, beträgt für RTV jedoch mindestens drei Sekunden. Wartet RTV laut Serverkonfiguration auf das Rundenende, beginnt der Countdown erst am Rundenende. Eine zusätzliche Lunacy-Abstimmung wird ebenfalls zuerst abgeschlossen. Der Countdown beginnt erst, wenn die Zielkarte lokal bereit ist. Muss der Server erneut auf die Karte warten, wird der Countdown angehalten und anschließend mit einer neuen Warnfrist gestartet.

Eine administrative Ersatzwahl oder ein externer Mapwechsel verwirft den alten Countdown. Andere Arten von Mapwechseln behalten ihre bisherige Verzögerung. Ein verzögerter Servertick darf die Drei-Sekunden-Warnfrist nicht verkürzen. Die tatsächliche Ladezeit nach dem Mapwechselbefehl hängt weiterhin von CS2 und der Karte ab.

## Installation und Prüfung

Das aktuelle Paket enthält LPLK_Maps 0.4.39. Konfigurationen, Nominierungen und Mapdaten werden beim Update erhalten. Auf den bestehenden Maps-Instanzen wird nur das Plugin kontrolliert entladen und neu geladen; produktive Serverprozesse werden dafür nicht neu gestartet. Laufende Abstimmungen und bereits festgelegte Mapwechsel werden vor dem Update abgewartet. Surf erhält denselben Countdown über sein eigenes Plugin LPLK_Surf 0.1.15. Die gemeinsame Zeitlogik ist in beiden Plugins identisch; nur tatsächliche RTV-Auswahlen erhalten die zusätzliche Warnung.

Automatisiert geprüft: 362 Map-/RTV-, 451 API-/Unicode-, 33 Surf-Countdown- und 19 Surf-Startprüfungen. Der ältere vollständige MapsCompatibilityChecks-Ablauftest ist nicht bestanden: Seine Simulation implementiert GameFilesDirectory nicht und scheitert vor dem Workshop-Wechsel. Der API-Teil wurde separat erfolgreich ausgeführt. Der bestehende Buildhinweis NU1902 zu MySqlConnector 2.4.0 wurde durch diese Änderung nicht behoben.

Zusätzlich wird auf dem leeren Testserver ein echter Dust-II-Wechsel mit fünf Sekunden Countdown, genau einer Warnung und mindestens 3.000 ms Abstand zwischen Warnung und Wechselbefehl geprüft. Dieser Konsolentest erfordert Port 27020 und eine zeitlich begrenzte, nur auf dem Testserver abgelegte Freigabe. Nach Abschluss wird die Freigabe entfernt und der Testserver wieder gestoppt.

Die serverseitige Ausgabe und der Mapwechsel werden nativ geprüft. Eine Sichtabnahme im CS2-Client durch einen menschlichen Spieler steht aus; die GitHub-Ausgabe bleibt deshalb eine Vorabversion.

[Plugin herunterladen](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/rtv-countdown-maps-0.4.39-surf-0.1.15/LPLK_Maps.zip) · [Passende Quellen](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/rtv-countdown-maps-0.4.39-surf-0.1.15/LPLK-Plugins-Source.zip)

Auf dem leeren Surfserver wurde die neue Version kontrolliert geladen und nativ geprüft, einschließlich Erhalt der Rekorde, Zonen und Einstellungen. Ein produktiver Surf-Mapwechsel wurde dafür nicht erzwungen; diese Spielabnahme steht aus.
