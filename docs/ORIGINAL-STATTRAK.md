# Original-StatTrak und Pistolenrunde – 9. Dezember 2026

LPLK_Statistics 0.3.2 zeigt den gelesenen Originalzähler im Titel des Inspect-HUDs:

`StatTrak · deagle [Original: 29.686]`

Darunter stehen die separat erfassten LPLK-Abschüsse und der LPLK-Rang. Vorsprung wird mit einer grünen positiven Zahl angezeigt, Rückstand mit einer roten negativen Zahl. Gleichstand bleibt weiß mit 0. Namen werden HTML-kodiert; fehlende Werte erscheinen als nicht verfügbar. Original- und LPLK-Zähler werden niemals addiert.

Unter Statistik → Waffen → Original-StatTrak stehen die höchsten gesehenen Werte je Waffe und Spieler. Die Übersicht zeigt pro Waffentyp den Führenden, die Unterseite die Spieler. Jeder Server führt eine eigene Liste. Item-ID, Definition, Eigentümer-SteamID, Spielername bei der Beobachtung und Zeitpunkt werden in einer separaten `original-stattrak.json` gespeichert. Niedrigere spätere Werte überschreiben den Rekord nicht. Ein aufgehobenes fremdes Item wird dem aufhebenden Spieler nicht zugerechnet. Messer benötigen keine spezielle Qualitätsnummer.

Der Leser verwendet ausschließlich die generierten Schema-Getter der aktiven Waffeninstanz. Er liest Attribut 80 als Integer-Bitmuster und akzeptiert es nur zusammen mit Kill-Typ 0 in Attribut 81. Fehlende, doppelte, ungültige Attribute und Sentinelwerte gelten nicht als Null. Kein FallbackStatTrak, kein Inventarscan, keine eigenen nativen Pointerzugriffe und keine Itemänderungen. Regelmäßig höchstens eine aktive Spielerwaffe pro 250 ms, zusätzlich direkt beim Inspect. Ein neuer Rekord wird auf einem Hintergrundarbeiter gespeichert; Engineobjekte verlassen den Spielthread nicht.

Swiftly muss den Zugriff erlauben (`FollowCS2ServerGuidelines=false`). Die untersuchten Server verwenden `AutoHotReload=false`; Aktualisierungen erfolgen kontrolliert. Minimum API 1.5.1. Bestehende Spielregeln und Statistiken bleiben erhalten. Surf erhält nur das Statistikplugin mit deaktivierter PvP-/Botwertung und Schadensausgabe; ein Waffenplugin wird dort nicht ergänzt.

LPLK_Weapons 0.2.15 ergänzt im Waffen-Adminmenü „Pistolenrunde starten“ beziehungsweise „Pistolenrunde beenden“. Die Aktion prüft Berechtigung, Verbindung und Karteninstanz erneut. Sie ersetzt laufende Pistolenabstimmungen; alte Menüklicks können sie nicht rückgängig machen. Manuelles Beenden verhindert eine erneute automatische Abfrage auf derselben Karte. Die konfigurierte normale Waffenregel bleibt erhalten. Der automatische Vorschlag erscheint ausschließlich in Runde 1, nicht im Warm-up. Manuelles Starten bleibt auch später möglich. Ein Kartenwechsel setzt die Entscheidung zurück.

Der konsolenexklusive Befehl `sw_lplk_restart_notice <Sekunden> [Grund]` sendet dieselbe Ankündigung in Chat, Alert und nativer Center-Nachricht. `0` ist ein ausdrücklich als solcher bezeichneter Anzeigetest ohne Neustart. Der Befehl führt selbst keine Poweraktion aus. Die zentralen Updatewarnungen verwenden diesen Befehl für ihre bestehenden 60-/10-Sekunden-Zeitpunkte.

Prüfungen: 264 Statistik-/Demofälle einschließlich Bitdekodierung, Eigentümerzuordnung, Rekordpersistenz, HUD, Nachrichtentypen und Entladeverhalten; 74 Pistolenlogikprüfungen; 327 Waffen-/Menüprüfungen. Auf Atlas wurden die echte Deagle 29.686 und Glock 676 dem Eigentümer korrekt zugeordnet. Native Pluginzustände, Paket-Hashes, bestehende Daten und andere Konfigurationen werden je Server geprüft. Ein echter PvP-Zähleranstieg und eine unabhängige Steam-GC-Gegenprüfung bleiben offen. Die sichtbare Darstellung im menschlichen Client wird nicht durch die technische Prüfung ersetzt; deshalb Vorabversion.

Beim Reload von 0.3.0 auf einem bespielten Atlas wartete das Entladen auf einen noch nicht freigegebenen Rundenexport. Atlas wurde geordnet beendet (Exitcode 0). 0.3.2 gibt wartende Exporte vor dem Abschlusswarten frei; ein gezielter Test reproduziert die Wartesituation und prüft das erfolgreiche Entladen. Die alte 0.3.0 wird nicht als geprüfter Release veröffentlicht.

Rückfall: nur Plugin-Dateien aus der jeweiligen Serversicherung wiederherstellen, niemals ältere Spielerstatistiken zurückkopieren. Die eigenständige Original-Rekorddatei bleibt bei einem Rückfall erhalten.
