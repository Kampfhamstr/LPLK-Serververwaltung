# LPLK_Weapons 0.2.12 · Only Pistols

Spieler in T und CT sowie Zuschauer erhalten im Warm-up dieselbe Ja/Nein-Abstimmung
und dieselben Hinweise. Jede Steam64-ID hat pro Abstimmung eine Stimme. Wenn der
Modus im Warm-up nicht angenommen wurde, kann in Runde 1 erneut abgestimmt werden. Das Menü
lässt sich mit **!pistole**, **!pistol** oder **!pistols** öffnen. Jede Abstimmung
nimmt höchstens 30 Sekunden lang Stimmen an und endet spätestens mit der
zugehörigen Spielphase. Eine aktive Mapwahl hat Vorrang.

Die Ja-Stimmen der weiterhin verbundenen Teilnehmer müssen die Nein-Stimmen überwiegen.
Bei Annahme gilt Only Pistols bis zum Ende der Mapinstanz. Das Plugin entfernt
gesperrte Waffen aus Inventaren und begrenzt Kauf, Aufheben, Waffenauswahl und
Schaden. Pistolen, Messer, C4 und Healthshot bleiben nach den Serverregeln verfügbar.
Später beitretende Spieler erhalten einen Hinweis. Ein Pluginreload auf derselben
Mapinstanz erhält die Annahme. Der nächste Kartenstart beendet den Modus auch
dann, wenn dieselbe Karte erneut geladen wird.

## Prüfstand

- 53 gezielte Prüfungen für Abstimmung, Fristen und Waffenregeln bestanden.
- Zwei ältere Prüfsuiten zeigen mit 0.2.11 und 0.2.12 dieselben fehlgeschlagenen
  Einzelprüfungen. Der Build meldet weiterhin den bestehenden transitiven
  MySqlConnector-Hinweis NU1902.
- Auf dem Testserver nativ geladen und beim Wechsel von Dust II über Nuke zurück
  zu Dust II geprüft. Der Serverprozess lief dabei durch. Für den Test war
  die Option `PistolVoteEnabled` aktiviert. In neuen Konfigurationen ist die
  Option standardmäßig ausgeschaltet.
- Atlas und Inner Circle haben dasselbe Paket bei laufendem Serverprozess geladen.
- Atlas und Inner Circle haben dasselbe Paket bei laufendem Serverprozess geladen.
- Die Clientabnahme von Abstimmung, Hinweisen und Waffeninteraktion steht aus.
  Die Ausgabe erscheint deshalb als Vorabversion.
