# LPLK_FacadeSounds 0.1.0

Schaltet auf Facade (Workshop `3444502246`, `de_facade_d`) die 13 bekannten Hintergrund-Soundscapes ab: Wind, Industrie- und Raumgeräusche. Waffen, Schritte, Bombe, Musikbefehle und andere Karten werden nicht bearbeitet.

Das Plugin setzt beim Laden, beim Facade-Kartenstart und am Rundenstart ausschließlich das native `Disabled`-Feld der fest benannten Facade-Soundscapes. Keine Sounddateien, Workshop-Pakete, globalen Lautstärken oder Konfigurationen werden verändert. Kein Tick-Timer und keine Datei- oder Netzwerkzugriffe im Spielbetrieb. Beim Entladen auf Facade werden die vom Plugin deaktivierten Bereiche wieder freigegeben.

Den enthaltenen Ordner nach `game/csgo/addons/swiftlys2/plugins/` kopieren und `sw plugins load LPLK_FacadeSounds` ausführen. Der reine Server-Konsolenbefehl `sw_lplk_facade_sounds` zeigt Kartenkennung, gefundene/deaktivierte Quellen und Fehlerstatus.

Im nativen Test: 13 Quellen vorher aktiv; gezielte Abschaltung möglich. Das endgültige Plugin deaktiviert nach einem frischen Facade-Start selbstständig alle 13. Dust II dient vor und nach dem Test als Negativkontrolle. Eine menschliche Hörabnahme im CS2-Client steht aus; die Veröffentlichung bleibt deshalb eine Vorabversion.

[Pluginpaket](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/facade-sounds-0.1.0/LPLK_FacadeSounds.zip) · [Vollständige Quellen](https://github.com/Kampfhamstr/LPLK-Serververwaltung/releases/download/facade-sounds-0.1.0/LPLK-Plugins-Source.zip)
