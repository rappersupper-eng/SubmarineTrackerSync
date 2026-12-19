# Roadmap für Submarine Tracker Sync

Stand 19.12.2026 · [Anleitung](ANLEITUNG.md) · [Datenbank und Updates](BETRIEB.md)

## Spieltest offen · Bestände nach dem Einlagern von Beute

**Beobachtung** · Beim Einlagern von Beute blieben die Fächer mit Treibstoff und Reparaturmaterial ungeöffnet. Danach zeigten beide Bestände null an.

**Bisheriger Befund** · Ein lokaler Test mit der Datenbanklogik und der Bestandsberechnung zeigt zwei unterschiedliche Fälle. Bei einer Teilmeldung bleiben ausgelassene Fächer gespeichert, der Gesamtstand ist unbestätigt. Werden alle fünf Fächer übermittelt und fehlt das Material in den übermittelten Daten, kann die Berechnung dagegen null ergeben. Die genaue Ursache beim Lesen der Truhe muss noch im Spiel geprüft werden.

**[0.6.1.45](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.6.1.45) veröffentlicht** · Migration 006 aktiv, [technische Tests bestanden](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50474156349). Fächer ohne erkannte Beute oder Materialien erfordern eine manuelle Bestätigung. Die Automatik für belegte Fächer ist abschaltbar.

- [ ] Beim Öffnen der Truhe für jede FC eine neue Erfassung beginnen. Ermitteln, welches Signal die Auswahl und das tatsächliche Laden eines Fachs verlässlich bestätigt. Die bisherige Ladeanzeige und eine stabile Wartezeit allein genügen dafür möglicherweise nicht.
- [x] Ausschließlich bestätigte Fächer aktualisieren. Unbekannte Fächer weder leeren noch mit einem neuen Zeitstempel versehen. Bei unklarer Datenlage eine erneute Prüfung im Spiel anfordern.
- [x] Den letzten vollständig bestätigten Gesamtbestand mit Zeitstempel separat behalten. Bei Teilmeldungen als vorherigen Stand kennzeichnen. Keine alten und neuen Mengen zu einem vermeintlich aktuellen Gesamtbestand addieren.
- [x] Null nur nach bestätigter vollständiger Erfassung ausweisen. Echte Entnahmen bis auf null weiter erkennen. Materialwarnungen, Abrechnung und Leerstandsbestätigung nur auf verlässliche vollständige Daten stützen.
- [x] Auch ältere Plugin-Versionen, gleichzeitige Erfassung durch mehrere Mitglieder und unterschiedliche Zugriffsrechte berücksichtigen. Keine automatische Entsperrung einer Abrechnung durch ungelesene Fächer zulassen.
- [ ] Im Spiel testen, wie sich ausschließliches Einlagern von Beute, ein nie geöffnetes Fach, langsames Laden, ein wirklich leeres Fach, Verschieben zwischen Fächern, FC-Wechsel und erneutes Öffnen auswirken.

## Prüfstand nach Veröffentlichung von 0.6.1.45

- [x] Windows-Build, C#-Tests, Rollen, konkurrierende Erfassungen und Abrechnungen, Abbruch und Wiederholung prüfen. Das öffentliche Update-Manifest und die SHA-256-Prüfsumme des Downloads wurden im [Build 45](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50474156349) bestätigt.
- [x] Lagerwert, abholbereite Boote und nächste Rückkehr für zehn FCs mit 40 Booten messen. Drei Serien mit je 2.000 Durchläufen ergaben im Mittel je Serie 64,18 bis 64,78 µs pro Durchlauf und 0 gemessene Bytes neuer verwalteter Speicherbelegung im Testthread. Die Messung umfasst weder Darstellung noch Netzwerk oder Spielzugriffe.
- [ ] Im Spiel Bildrate, Truhenerfassung, Login und gleichzeitigen Betrieb auf mehreren Geräten über längere Zeit prüfen.
- [ ] Die von GitHub gemeldeten veralteten Node.js-Ziele der Build-Aktionen bei der nächsten Workflow-Wartung aktualisieren.

## Weitere Prüf- und Optimierungsdurchläufe

Für das Plugin und das separate Windows-Programm durchführen. Die Projekte und ihre Auslieferung bleiben getrennt.

1. **Fehler reproduzieren und Ausgangswerte messen.** Alle Funktionen beider Anwendungen durchgehen. Start, Login, Rechte, Synchronisierung, Parallelzugriffe, Ausfälle, Lager, Abrechnung, Anzeigen und Meldungen prüfen. CPU-Last, Speicherverbrauch, Antwortzeiten und Anzahl der Serveranfragen unter vergleichbaren Bedingungen erfassen.
2. **Fehler beheben und Leistung optimieren.** Befunde nach Auswirkung priorisieren. Datenverlust und falsche Abrechnungen zuerst behandeln. Datenbankzugriffe, wiederholte Berechnungen, UI-Aktualisierungen und Hintergrundarbeit anhand der Messwerte verbessern.
3. **Vollständig nachtesten und vergleichen.** Alle Prüfungen wiederholen, einschließlich Langzeitbetrieb, Verbindungsabbrüchen, Neustarts und mehreren Geräten. Vorher-Nachher-Werte, offene Fehler und ausstehende Spiel- oder Windows-Tests dokumentieren. Weitere Durchläufe bei Rückfällen oder ungeklärten Befunden einplanen.

## Automatisierung im Plugin

- [x] Testzweig 0.7.1 mit einzeln gestarteter Werkstattreise, Charakterwechsel über Lifestream, frischer FC-Prüfung, Stopp und Zeitlimits vorbereiten.
- [ ] Im Spiel Ankunft, Wechsel zwischen FCs, Hauspfade, Abbruch beim Zonenwechsel und Verhalten bei fehlendem Hauszugang verifizieren. Öffentliche Version bleibt bis zur Freigabe 0.7.0.47.

- [x] [Automatisierungszentrale](AUTOMATISIERUNG.md) mit Installationsprüfung, Schnellinstallation über Dalamud, optionaler Schnittstellenprüfung und lokaler FC-Zuordnung umsetzen.
- [ ] Im Spiel fehlende, deaktivierte und neu geladene Zusatzplugins sowie die Installationssuche, Charakterwechsel und FC-Zuordnung prüfen.

- [ ] Gewünschte Spielabläufe, manuelle Bestätigungen und Abbruchbedingungen festlegen.
- [ ] Einbindung von **Lifestream** und **vnavmesh** prüfen. Verfügbare Schnittstellen, Versionsverträglichkeit und Verhalten bei fehlenden oder deaktivierten Plugins erfassen.
- [ ] Einen einzeln aktivierbaren Beispielablauf mit sichtbarem Status, manueller Stoppmöglichkeit und Zeitlimits entwerfen. Bei Fehlern, Gebietswechseln und fehlenden Voraussetzungen kontrolliert anhalten.
- [ ] Den Ablauf erst nach der Prüf- und Optimierungsphase umsetzen und getrennt testen.
