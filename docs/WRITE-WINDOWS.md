# Schreibfenster für Aufnahmen, Bankdaten und Workshop

Demos zeichnet im geprüften RAM-Speicher auf. Der Archiveintrag und die Timeline werden im Schreibfenster gespeichert. Schließt es sich während eines Exports, wird die Teildatei beim nächsten Fenster geprüft und der Export fortgesetzt. Economy sichert den Kontostand schrittweise aus dem RAM und veröffentlicht den vollständigen Stand nach dem Commit. AddonsManager, Maps und Surf stellen ihre eigenen Workshop-Aktionen nach Möglichkeit in ein freies Schreibfenster zurück. Ein bereits gestarteter nativer Aufruf kann nach Schließung des Fensters noch auslaufen.

| Paket | Version | Live geprüft |
|---|---|---|
| AddonsManager | 2.0.3-lplk.8 | Atlas, Inner Circle, Ich bin Deko, ehrlich!, The Hidden Headshot, Last Stand, Himmelssturm |
| LPLK_Demos | 0.2.6 | Atlas, Inner Circle, Ich bin Deko, ehrlich!, The Hidden Headshot, Last Stand, Himmelssturm |
| LPLK_Economy | 0.12.18 | Atlas, Inner Circle, Ich bin Deko, ehrlich!, The Hidden Headshot |
| LPLK_Maps | 0.4.37 | Atlas, Inner Circle, Ich bin Deko, ehrlich!, The Hidden Headshot, Last Stand |
| LPLK_Surf | 0.1.14 | Himmelssturm |

Die Pakete wurden zuerst auf dem Testserver geprüft und anschließend ohne Serverneustart auf den passenden Live-Profilen geladen. Surf wurde auf Test vorübergehend mit deaktiviertem Spielmodus geladen. Der aktivierte Surf-Modus wurde lokal geprüft und auf Himmelssturm nativ geladen. Eine Abnahme mit menschlichen Spielern steht aus. Die Ausgabe ist als Vorabversion gekennzeichnet.
