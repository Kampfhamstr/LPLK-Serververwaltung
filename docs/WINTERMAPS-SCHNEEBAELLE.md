# Wintermaps und Schneeball-Aufwärmen

Stand: 22. Dezember 2026. Auf **Atlas und Inner Circle** sind die neun neuen Wintermaps aktiviert. LPLK_Maps 0.4.40 ergänzt den dauerhaften Hinweis **Only Snowball** für Olsztyn. LPLK_SnowballWarmup 0.1.1 verwendet typisierte Zugriffe auf die temporären Servervariablen.

Die zurückgezogene Version 0.1.0 verursachte auf Inner Circle mit Swiftly 1.5.5-beta.10 einen nativen SIGSEGV in `SetInternalAsString`. Das Modul wurde dort und auf Atlas isoliert, Inner Circle wieder gestartet. Der ursprüngliche Testserver verwendete bereits Swiftly 1.5.9-beta.15 und zeigte diesen Fehler nicht. Deshalb wurde 0.1.1 zusätzlich auf dem Testserver mit den exakten Binär- und Gamedata-Dateien von Inner Circle im Kaltstart und während der Aufwärmphase geprüft. Der bisherige Testframeworkstand wurde anschließend wiederhergestellt. 0.1.0 wurde nicht auf GitHub veröffentlicht und darf nicht als Rückfallversion verwendet werden.

## Spielen und bedienen

- Die Maps stehen in der normalen Mapauswahl, Nominierung und Abstimmung. Neue Aktivierungen erhalten wie bisher drei Tage Vorrang und 14 Tage die hellgrüne NEW-Markierung.
- Auf allen normalen Karten wird die vorhandene CS2-Aufwärmphase zur Schneeballrunde. Ihre konfigurierte Dauer bleibt erhalten. Nach dem Aufwärmen endet der Modus automatisch.
- Nach einer Installation während einer laufenden Map greift das Modell-Precache erst beim nächsten regulären Mapstart. Ein Serverneustart ist dafür nicht nötig.
- Adminmenü: **Schneeball-Aufwärmen**. Alternativ `!lplk_snowball` mit Modulrechten oder `lplk.snowball.admin`. Der Eintrag befindet sich standardmäßig unter „Weitere“; bestehende Modulgruppierungen können davon abweichen.
- Serverkonsole: `sw_lplk_snowball on`, `sw_lplk_snowball off`, `sw_lplk_snowball bots on` und `sw_lplk_snowball bots off`. Der Befehl ohne Argumente liefert den Status.
- Es stehen fünf Würfe bereit; Nachschub kommt nach 0,8 Sekunden. Körperkontakt verursacht 34 Schaden und ignoriert Rüstung. Drei Körperkontakte reichen bei 100 HP. Tote Spieler werden im Aufwärmen wieder eingesetzt.
- Auf **Olsztyn Snowball War** übernimmt die Map ihren eigenen vollständigen Schneeballmodus. Das zusätzliche Aufwärmplugin greift dort nicht ein.

## Neue Karten

Die sieben „Winter Edition“-Karten stammen von SAZONISCHE. Die Grenzen wurden auf dem Testserver ermittelt; sie verändern keine konfigurierten Serverslots.

| Workshop-ID | Karte | Spielergrenzen |
|---|---|---|
| 3857604757 | Dust II — Winter Edition | 6–28 |
| 3857605216 | Mirage — Winter Edition | 6–30 |
| 3857605710 | Inferno — Winter Edition | 6–30 |
| 3857606662 | Nuke — Winter Edition | 6–30 |
| 3857607360 | Anubis — Winter Edition | 6–30 |
| 3857607920 | Cache — Winter Edition | 6–30 |
| 3857608617 | Ancient — Winter Edition | 6–22 |
| 3858220404 | Olsztyn Snowball War · Only Snowball | 1–18 |
| 3855308863 | Canals: Winter | 6–30 |

## Technischer Stand und Prüfgrenzen

Die fliegenden Projektile verwenden das vorhandene CS2-Schneemannkopf-Modell verkleinert als Schneeball. In der eigenen Hand ist weiterhin das Decoy-Grundmodell sichtbar; ein eigenes First-Person-Schneeballmodell ist nicht enthalten. Es ist kein zusätzliches Workshop-Modellpaket erforderlich.

Der Code enthält 100 Kopfschaden und eine Kopfklassifizierung über native Hitbox bzw. Augenhöhe. Ein nativer Kopftreffer wurde in dieser Prüfung nicht erreicht; die menschliche Abnahme von Kopftreffern und der Clientdarstellung ist offen. Die drei nativen Körperproben mit identischem endgültigem DLL-Stand zeigten exakt 100 → 66 → 32 → 0 HP. Temporäre Warmup-Variablen, normale Waffenausstattung und Pluginzustand wurden nach dem Test erfolgreich wiederhergestellt.

Alle neun Karten wurden nativ gestartet, vermessen und mit vier Spielbots geprüft; NAV-Dateien waren vorhanden. Das belegt keine vollständige Botwegprüfung oder menschliche Spielabnahme. Lokale Prüfungen: 40 Schneeball-Policyfälle, 73 Zusatzkartenfälle, 451 Map-Kompatibilitätsfälle und 15 Befehlsfixtures. Native Pluginchecks auf Test, Atlas und Inner Circle erfolgreich. Bei der Fehlerbehebung wurde Inner Circle nach der Isolierung des fehlerhaften Moduls neu gestartet. Atlas blieb im laufenden Prozess; übrige Plugins, Konfigurationen und Mapregeln blieben erhalten. Die korrigierte Version wurde anschließend per Plugin-Laden übernommen.

Der Testserver wurde nach Wiederherstellung geordnet gestoppt. Vorabversion wegen der genannten offenen Clientprüfungen. Bestehende NU1902-Warnung zu MySqlConnector 2.4.0 und lokale CS0436-Testwarnungen sind von diesem Feature unabhängig; keine Abhängigkeitsaktualisierung in dieser Ausgabe.

## Download und Installation

[Release mit Pluginpaketen und vollständigem Quellpaket](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/tag/winter-maps-0.4.40-snowball-0.1.1)

Die ZIP-Dateien enthalten je einen Pluginordner für `game/csgo/addons/swiftlys2/plugins/`. Bestehende Einstellungen vorher sichern und erhalten. LPLK_Admin integriert das Modulmenü; Frameworkgrundlage der geprüften Builds ist Swiftly API 1.4.14/.NET 10. Das Plugin ersetzt weder die servereigene Warmup-Konfiguration noch die Workshoplisten: die neun Mapaktivierungen wurden separat auf Atlas und Inner Circle übernommen.
