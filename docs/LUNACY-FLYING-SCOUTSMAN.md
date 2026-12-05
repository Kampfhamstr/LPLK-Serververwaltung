# Lunacy: Low Gravity wie Flying Scoutsman

LPLK_Maps 0.4.35 übernimmt für eine angenommene Lunacy-Low-Gravity-Abstimmung den Bewegungsabschnitt von `op08_flying_scoutsman.cfg`:

| Einstellung | Wert |
| --- | ---: |
| `sv_gravity` | 230 |
| `sv_airaccelerate` | 20000 |
| `sv_maxspeed` | 420 |
| `sv_friction` | 4 |
| `sv_enablebunnyhopping` | 1 |
| `sv_autobunnyhopping` | 0 |

Referenz: [mitgelieferte CS:GO-Konfiguration im Quellarchiv](https://github.com/IshaanKr/csgoserver-cfg/blob/master/op08_flying_scoutsman.cfg). CS2 enthält auf dem geprüften Server keine lose Flying-Scoutsman-Konfiguration. Die sechs Einstellungen sind in der laufenden CS2-Engine verfügbar und werden einzeln gelesen, gesetzt und bestätigt. Die Waffen, deren Streuung sowie Kauf- und Geldregeln behalten das bestehende Serverprofil. Bunnyhopping setzt manuelles Springen voraus.

Die Frage erscheint, nachdem Lunacy (Workshop 3070560242) die Mapabstimmung gewonnen hat. Die Abstimmung läuft 30 Sekunden. Mehr Ja- als Nein-Stimmen aktivieren das Profil beim Start von Lunacy; Gleichstand oder keine Stimmen führen zur normalen Schwerkraft. `!mapchooser` öffnet die laufende Abstimmung erneut.

Die ursprünglichen Bewegungswerte werden an die Prozess- und Mapinstanz gebunden gespeichert. Ein Pluginreload erhält einen angenommenen Beschluss. Beim Mapwechsel werden die eigenen Änderungen zurückgesetzt; spätere Abweichungen durch einen Administrator werden dabei erhalten. Fehlt eine Einstellung oder bestätigt die Engine eine Änderung nicht, werden bereits geschriebene Werte zurückgesetzt. Gespeicherte Schwerkraftbeschlüsse aus Version 0.4.34 werden beim nächsten Laden derselben Mapinstanz übernommen.

254 Map-/Menüprüfungen, 449 vollständige Kompatibilitätsprüfungen mit 235 Frameworkverweisen und 15 Befehlsprüfungen bestanden. Native Abnahme: frischer Lunacy-Start mit allen sechs Werten, echter Pluginreload auf Lunacy und Rückkehr zu den ursprünglichen Werten auf Dust II. Produktionsauslieferung auf Atlas und Inner Circle ausschließlich bei ruhenden Abstimmungen und geeigneter Rundengrenze; Mapregeln, Nominierungen, NEW-Aktivierungszeiten, andere Plugins und Serverprozesse werden geprüft.

Die menschliche Sicht- und Spielgefühlabnahme ist noch offen. Das Paket wird daher als Vorabversion veröffentlicht.

[Plugin-ZIP](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/maps-0.4.35-flying-scoutsman/LPLK_Maps.zip) · [Vollständige Quellen](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/maps-0.4.35-flying-scoutsman/LPLK-Plugins-Source.zip)
