# LPLK_Welcome 0.1.0

[Pluginpaket](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/welcome-0.1.0-statistics-0.2.25/LPLK_Welcome.zip) · [Quellen](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/welcome-0.1.0-statistics-0.2.25/LPLK-Plugins-Source.zip) · [Prüfstand](../../docs/WELCOME-STATISTICS.md)

Wer dem Server mit einem Steam-Konto beitritt, erhält nach rund zwei Sekunden einen persönlichen Gruß im privaten CS2-Chat. An einem Festtag kommt der passende Wunsch in derselben Chatnachricht dazu, zum Beispiel **Willkommen, Testspieler! Eine schöne Adventszeit!**

Jede Verbindung erhält die Begrüßung einmal. Ein Kartenwechsel innerhalb derselben Verbindung löst keine weitere Nachricht aus. Nach einer neuen Verbindung grüßt der Server erneut.

Die Festtage folgen dem [LPLK-Kalender](../../docs/WELCOME-STATISTICS.md) in der Zeitzone Europe/Berlin. Die Berechnung läuft im Plugin. An gewöhnlichen Tagen erscheint die Begrüßung ohne Zusatz.

Das ZIP enthält den Pluginordner für SwiftlyS2 ab API 1.4.14. Sobald das Plugin geladen ist, begrüßt es neue Verbindungen. Die Begrüßung braucht keine Konfiguration. Die Serverkonsole zeigt mit `sw_lplk_welcome_status` den Ladezustand, die Zeitzone und einen Gruß mit einem Beispielnamen. Die Zeitzone wird beim Laden aufgelöst. Die Verbindungserkennung und Chat-Ausgabe verwenden Arbeitsspeicher.

Die 45 gezielten Prüfungen decken Festtagsgrenzen, ungültige und wiederverwendete Verbindungen sowie das Namensformat ab. Zusätzlich stimmen alle 109.573 Kalendertage von 1900 bis 2199 mit dem Website-Kalender überein. Die Prüfung in einem echten CS2-Client steht aus.
