# Lunacy-Abstimmung in Maps 0.4.38

Lunacy bietet nach dem Gewinn der Kartenabstimmung wieder die 30-sekündige Low-Gravity-Frage an. CS2 führt die Matchende-Wartezeit als Ganzzahl. Maps verlängert sie für die Abstimmung bei Bedarf auf 40 Sekunden und setzt sie danach zurück. Ein Fehler beim Lesen oder Setzen wird protokolliert. Das Menü und die Auswertung laufen weiter.

Bei einer Ja-Mehrheit startet Lunacy mit dem Flying-Scoutsman-Profil und Schwerkraft 230. Bei Gleichstand oder ohne Stimmen bleibt die normale Schwerkraft aktiv. [Bewegungswerte und Rücksetzung](LUNACY-FLYING-SCOUTSMAN.md)

292 lokale Map- und Menüprüfungen bestanden. Auf dem leeren Testserver wurde mit der geprüften DLL die native Ganzzahl **25 → 40 → 25** geprüft. Auf Atlas wurde dasselbe Paket an der Rundengrenze ohne Serverneustart oder Kartenwechsel geladen. Konfiguration, Black-Gold-Freigabe, NEW-Markierungen, Nominierungen und die übrigen Plugins wurden geprüft. Eine Abstimmung mit menschlichen Spielern wurde noch nicht abgenommen. Die Ausgabe ist als Vorabversion gekennzeichnet.
