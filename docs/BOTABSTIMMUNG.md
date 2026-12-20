# Botabstimmung – LPLK_Teams 0.2.18

Auf Atlas und Inner Circle startet `!botvote` im Spielchat eine Abstimmung, um die Bots bis zum nächsten Mapwechsel auszuschalten. Es müssen 1 bis 4 menschliche Spieler in T/CT sein. Zuschauer, Spielbots und SourceTV stimmen nicht mit. Der aufrufende Spieler muss selbst in T/CT sein.

Admins können dieselbe Abstimmung über `!admin → Jakob WTJ Schutz → Bots → Botabstimmung starten` auslösen. Dabei werden die Adminrechte und die Mapinstanz beim Klick erneut geprüft. Ein Admin im Zuschauerteam kann den Menüeintrag für die aktiven Spieler verwenden. Andere berechtigte Admins erhalten nach erfolgreichem Start den üblichen rot-weißen Hinweis.

Alle Teilnehmer müssen innerhalb von 30 Sekunden Ja wählen: bei einem Spieler eine, bei zwei Spielern zwei, bei drei Spielern drei und bei vier Spielern vier Ja-Stimmen. Eine Nein-Stimme oder ein Zeitablauf lässt die Bots eingeschaltet. Danach ist ein neuer manueller Versuch möglich. `!botvote` öffnet während einer laufenden Abstimmung deren Menü erneut, ohne Stimmen oder Zeitlimit zurückzusetzen.

Ein Wechsel der beteiligten Spieler oder ihrer Verbindungen sowie eine beginnende Mapauswahl brechen die Abstimmung ab. Eine bereits beschlossene Botpause wird nicht zurückgesetzt. Sie bleibt bis zum nächsten Mapwechsel bestehen, auch wenn weitere Spieler beitreten. Die automatische einmalige Abfrage bei genau zwei verbundenen Menschen bleibt erhalten und startet nach zehn Sekunden stabiler Besetzung bei vorhandenen Bots.

Die manuelle Abstimmung darf auch bei momentan null Bots starten, etwa wenn vier Menschen das Füllziel bereits erreichen. Damit verhindert ein erfolgreicher Beschluss auch das spätere Nachfüllen auf dieser Map. Die Botverwaltung und der Schalter „Botabstimmungen“ müssen eingeschaltet sein. Vorhandene Füllziele und andere Teamregeln werden durch das Update nicht geändert.

## Prüfungen und Grenzen

198 Team-/Abstimmungsprüfungen, 65 Menü-/Verbindungs-/Quoten-/Startprüfungen und 15 Befehlsregistrierungsfälle über sieben Serverprofile erfolgreich. Geprüft sind unter anderem alle Teilnehmerzahlen, echte Menücallbacks im Testprogramm, Wiederholung, veraltete Menüs, Rechteentzug, Mapwechsel und Erhalt beschlossener Botpausen. Ein echtes Zusammenspiel von vier menschlichen CS2-Clients wurde nicht abgenommen; die Ausgabe bleibt daher als Vorabversion gekennzeichnet.

Die vorhandene transitive NuGet-Warnung zu MySqlConnector 2.4.0 sowie die bekannten Typkonfliktwarnungen des lokalen Testprogramms sind dokumentiert und wurden nicht durch ein unbeauftragtes Abhängigkeitsupdate verändert. Die vorhandene klassische Swiftly-Menüintegration wird beibehalten; keine Frameworkumstellung gehört zu diesem Auftrag.
