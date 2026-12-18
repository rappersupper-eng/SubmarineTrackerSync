# SubmarineTrackerSync – Entwicklungsplan

Stand 18.12.2026 · Ausgangspunkt 0.1.0.12 · Roadmap freigegeben. Nach jeder Version bis zum Weiter pausieren.

**Ziel für 0.2.0** ist eine verlässliche Team- und Rechteverwaltung. Lager und Auszahlungen folgen in eigenen Versionen. Die Versionsnummern sind Zielmarken. Eine Etappe wird freigegeben, sobald ihre Abnahmetests bestanden sind.

## Offene Fehler

- [ ] **Keine automatische Synchronisierung nach der Bootsabholung**

  1. Boot wird abgeholt.
  2. Original-Tracker aktualisiert sich sofort.
  3. Neuer Tracker zeigt weiterhin den alten Status.
  4. Erst ein manueller Klick auf **Sync** aktualisiert den neuen Tracker.

  **Soll:** Automatische Übernahme der Änderungen ohne manuellen Sync.

  **Status:** Im Quellcode umgesetzt. Spieltest mit langem Abrufintervall und zwei kurz nacheinander abgeholten Booten steht aus.

## Reihenfolge

| Etappe | Ergebnis für das Team | Voraussetzung |
|---|---|---|
| 0.1.x | Bestehende Teams sicher aktualisieren, Synchronisation sichtbar machen | Aktueller Stand |
| 0.2.0 | Teamleitung, Offiziere und wirksame FC-Freigaben | Migration und Identitätsprüfung |
| 0.2.1 | Anpassbares Overlay, Reparaturzustand und Chatmeldungen | Gefilterte FC-Daten |
| 0.3.0 | Bestände je FC, Warenwert und Materialwarnungen | FC-Rechte und geprüfte Truhenerfassung |
| 0.4.0 | Manuelle Abrechnung, Entnahmekontrolle und Auszahlungsliste | Bestätigte Bestände und feste Zuordnungen |

**Parallel möglich:** Schon in 0.1.x lokal untersuchen, wann ein Truhenfach vollständig geladen ist und welche Haltbarkeitswerte der Originaltracker liefert. Dafür reichen Testdaten und ein lokaler Test im Spiel. Erst nach Einführung der FC-Rechte werden diese Daten geteilt. Die Lagerarbeit muss nicht auf die optischen Anpassungen warten.

## Regeln für alle Etappen

- Der Originaltracker bleibt unverändert. Der SQLite-Leser greift nur lesend zu. Für die Gildentruhe gibt es einen getrennten Leser, der nur beim Öffnen zugängliche Daten erfasst. Kein automatisches Entnehmen, Verkaufen oder Übergeben von Gil.
- Team, Mitglied, FC, Boot und Gegenstand haben stabile IDs. Namen und Kürzel dienen der Anzeige. Die Mitgliedschaft muss einen Wechsel des Anzeigenamens überstehen. Eine Neuinstallation darf keine doppelte Auszahlung erzeugen.
- Die Oberfläche zeigt denselben berechtigten Datenstand wie Chat, Overlay und Abrechnung. Berechtigungen und Berechnungen werden zentral geprüft. Lokale Einstellungen wie Farbe, Position, Abrufintervall und Benachrichtigungsausgabe bleiben pro Installation erhalten.
- Teamweit synchronisiert werden Rollen, Zuordnungen, Namen, Notizen, FC-Daten, Grenzwerte, Betriebskosten, Abrechnungen und Zahlungsstatus. Mitglieder erhalten nur die für sie freigegebenen Daten.
- Die Verarbeitung eines erneut gesendeten Vorgangs muss dasselbe Ergebnis liefern. Ein unterbrochener Abruf darf keine alten Daten als frische Bestätigung ausgeben.

| Daten | Regel bei mehreren Meldungen |
|---|---|
| Timer und Level | Je FC und Boot getrennt den späteren Rückkehrzeitpunkt und den höheren Rang behalten. Gilt auch beim Start, beim Abholen und beim manuellen Abgleich. |
| Abholmeldung | Letzten lokalen Reisebericht je Boot nach Ereigniszeit speichern, unabhängig vom Timer. Der Melder ist kein verifizierter Spielcharakter. |
| Reparaturzustand | Letzten gültigen Messwert verwenden. Verschleiß und Reparaturen müssen in beide Richtungen sichtbar sein. |
| Truhenbestände | Letzte bestätigte Erfassung je Fach. Entnahmen dürfen Werte senken. Ungeladen, unbekannt und tatsächlich leer unterscheiden. |
| Rollen und Einstellungen | Nur autorisierte Änderungen mit aktueller Revision annehmen. Bei Konflikten neu laden. |
| Abrechnung | Abgeschlossene Beträge und Teilnehmer einfrieren. Zahlungsstatus separat führen. |

## 0.1.x – Bestand sichern und Grundlagen testen

- [x] Windows-Build und automatisierte C#-Tests für den Sofortabgleich erfolgreich abgeschlossen (GitHub Actions, Läufe 15 und 16). [Testpaket 0.1.0.16](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50290543674) mit geprüfter DLL- und Manifestversion.
- [ ] Spieltest mit zwei Installationen. Abruf auf 300 Sekunden setzen, zwei Boote nacheinander abholen und die lokale Anzeige ohne manuellen Sync prüfen. Auf dem zweiten Gerät die Übernahme beim nächsten Abruf prüfen.
- [ ] Overlay mit offenem und geschlossenem Ausgangszustand beim Betreten und Verlassen eines Inhalts prüfen. Eine Rückkehr während des Inhalts darf das Overlay nicht öffnen.
- [x] [0.1.0.17](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.1.0.17) mit ausdrücklicher Freigabe ohne Spieltest veröffentlicht. Pause vor 0.2.0.

- [x] Die in der bestehenden Datenbank ergänzte Spalte `leader_member_id` und die Mitgliedschaftsprüfung ins Repository übernehmen. Keine persönlichen Zuordnungen, Einladungen oder Zugangsdaten veröffentlichen. Die vorhandene Leitung bei der Migration erhalten.
- [x] Erste nummerierte SQL-Migration und Installationsskript lokal mit Neuinstallation und Upgrade prüfen.
- [x] Lokales PostgreSQL-Backup mit synthetischen Testdaten in einem separaten Cluster wiederhergestellt. Leitung, Mitglied, Notiz, Boot und Abholmeldung nach der Migration geprüft. Vor der Rollenfreigabe bleibt ein Ingame-Test mit zwei Installationen offen.
- [x] Den Build von der fest eingestellten Versionsreihe `0.1.0` lösen. Paket, DLL und Manifest müssen dieselbe Version ausweisen. Die bestehende Adresse der `repo.json` bleibt gültig.
- [x] SQLite-Leser, Supabase-Aufrufe, Zusammenführen der Werte und Anzeige voneinander trennen. Bestehende Befehle `/stsync`, `/stteam`, `/sus` und `/sn` weiter unterstützen.
- [x] Im Overlay Zeit seit dem letzten erfolgreichen Abruf anzeigen. Grün innerhalb des Intervalls, Gelb bei Überschreitung oder erstem Fehler, Rot nach zwei zusätzlich gescheiterten Wiederholungen. Bei Erfolg zurücksetzen. Vor dem ersten Erfolg „Noch kein Abgleich“ anzeigen. Bei Ausfall bekannte Timer weiterzählen lassen.

**Abnahme:** Bei 300 Sekunden Abruf und 10 Sekunden Wiederholung schlagen die Versuche bei 300, 310 und 320 Sekunden fehl. Erwartet werden Gelb, Gelb, Rot. Der nächste Erfolg setzt auf Grün. Ein Update erhält lokale Einstellungen und Teamdaten.

## 0.2.0 – Identität, Rollen und FC-Zugriff

**[0.2.0.21 veröffentlicht](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.2.0.21)** – Windows-Build, C#-Tests und PostgreSQL-17-Tests einschließlich paralleler Übergabe bestanden. Veröffentlichung ohne Spieltest freigegeben. Bestehende Teams werden nur nach Bestätigung durch die Leitung in `/sadmin` umgestellt. Die Prüfung mit zwei Spielclients steht aus.

1. **Mitglied erkennen.** Die Einladung erlaubt den Beitritt. Für jeden weiteren Zugriff muss das Plugin zusätzlich das individuelle Mitglied nachweisen. Das sichtbare Kürzel allein reicht nicht. Bestehende Mitgliedsschlüssel übernehmen und einen kontrollierten Gerätewechsel vorsehen. Wer den Schlüssel verliert, darf sich die Leitung nicht über den Teamcode zurückholen.
2. **Rechte getrennt speichern.** Mitgliedschaft, Rolle und Zuordnung zwischen Mitglied und FC getrennt von den Bootsdaten führen. Pro Team genau eine Leitung. Bestehende Teams ohne bekannte Leitung erst nach bestätigter Zuordnung umstellen. Keine automatische Übernahme durch den ersten verbundenen Client.
3. **Server umstellen.** Neue Schnittstelle neben der alten entwickeln und mit Testteams prüfen. Für umgestellte Teams die alte Schnittstelle für Lesen und Schreiben sperren. Alte Clients erhalten einen Updatehinweis, soweit sie ihn anzeigen können. Kein Rückfall auf ungefilterte Antworten.
4. **Verwaltung über `/sadmin`.** Neue Mitglieder starten ohne FC. Die Leitung prüft bestehende Zuordnungen vor der Umschaltung. Beim Entzug Daten aus Anzeige und lokalem Zwischenspeicher entfernen, ausstehende Schreibvorgänge für die FC verwerfen.
5. **Übertragung absichern.** Nur die Leitung darf den Teamnamen ändern, Offiziere ernennen oder zurückstufen, die Leitung übertragen und das Team löschen. Übertragung nach Bestätigung in einem Datenbankvorgang. Die bisherige Leitung wird Offizier. Austritt der Leitung erst nach Übergabe.

| Aktion | Leitung | Offizier | Mitglied |
|---|---|---|---|
| Einladen und Mitglieder freischalten | Ja | Ja | Nein |
| FC-Zuordnung verwalten | Ja | Im delegierten Bereich | Nein |
| FC-Daten sehen und synchronisieren | Bei Zuordnung | Bei Zuordnung | Bei Zuordnung |
| Grenzwerte, Kosten, Abrechnung und Zahlungsbestätigung | Bei Zuordnung | Bei Zuordnung | Nein |
| Eigene Auszahlung und eigene Notiz | Ja | Ja | Ja |

**Eine FC-Freigabe bedeutet zugleich Gewinnbeteiligung.** Auch die Leitung erhält keine automatische Beteiligung allein durch ihre Rolle. Die Verwaltung darf die Liste der FCs zur Zuweisung zeigen, ohne damit Bestände, Timer oder Gewinnanteile freizuschalten. Offiziere dürfen sich selbst keine zusätzlichen Rechte geben. Das ist der vorgeschlagene Schutz gegen ungewollte Selbstzuweisung.

**Abnahme:** Drei Testmitglieder erhalten A, A+B und B. Direkt über die Schnittstelle, über alte Clients und in der Oberfläche prüfen, dass fremde Daten weder gelesen noch geschrieben werden können. Rollenwechsel, Austritt, Gerätewechsel und zwei gleichzeitige Übergaben testen. Bei Verbindungsverlust keine Verwaltungsaktion als erfolgreich anzeigen.

## 0.2.1 – Overlay und Benachrichtigungen

[0.2.1.24 veröffentlicht](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.2.1.24) · Technische Tests bestanden. Pause vor 0.3.0.

- [x] Beim Betreten eines Spielinhalts das Overlay automatisch ausblenden. Während des gesamten Inhalts bleibt es verborgen. Beim Verlassen die vorherige Sichtbarkeit wiederherstellen.
- [x] Schriftgröße, Transparenz, Farben, Position, Größe und Fixierung einstellbar machen. Level, Zustand, Abholmeldung und Teamnotizen einzeln ein- und ausblenden.
- [x] Den letzten Melder direkt am Boot anzeigen. Die niedrigste aktuelle Haltbarkeit der vier Bauteile in Prozent anzeigen. Fehlende Werte mit „unbekannt“ kennzeichnen.
- [x] Chatnachrichten für Rückkehr, neue Abholmeldungen anderer Mitglieder und neue oder geänderte Teamnotizen einzeln schaltbar machen. Ereignisse je Boot und Fahrt beziehungsweise je Notizänderung unterscheiden.

**Spieltest ausstehend** – Vorherige Sichtbarkeit nach Verlassen eines Inhalts prüfen und Prozentwert an einem echten Boot vergleichen. Veröffentlichung nach technischen Tests ohne Spieltest freigegeben.

**Abnahme:** Erstverbindung, wiederholte Abrufe und erneute Verbindung erzeugen keine alten oder doppelten Meldungen. Bei zwei gleichzeitigen Rückkehrern öffnet sich das Overlay einmal. Keine Meldung für entzogene FCs.

## 0.3.0 – Gildentruhe und Materialwarnungen

[0.3.0.27 veröffentlicht](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.3.0.27) · Windows-Build, C#-Tests und PostgreSQL-Tests bestanden. Ohne Spieltest freigegeben. Pause vor 0.4.0.

- [ ] Spieltest mit eingeschränkten Rechten, Fachwechsel und paralleler Entnahme durchführen. Die Freigabe ohne Spieltest gilt nur mit fünf vollständig geladenen Fächern.
- [x] Beim Öffnen geladene Fächer prüfen. Je FC und Fach den Erfassungszeitpunkt, das meldende Mitglied und die Revision speichern. Bei veralteten, unvollständigen oder widersprüchlichen Daten die Abrechnung sperren. Alte Offline-Meldungen dürfen frische Bestände nicht ersetzen.
- [x] Gegenstände über die numerische FFXIV-Item-ID erkennen. Für den Katalog die Basis-ID verwenden und relevante Qualitätsmerkmale separat erfassen. Normal- und EX-Schmuck als eigene Item-IDs führen. Keine Zuordnung über Namen, Präfixe oder Chattexte.
- [x] Supabase speichert Bestände und Grenzwerte pro FC und Item-ID. Die Clients ermitteln Namen lokal über die Item-Tabelle in der jeweiligen Spielsprache (DE, EN, FR, JA). Das gilt für Lager, Overlay, Chat und Abrechnung. Fehlt ein Name, „Item #ID“ anzeigen und die Menge erhalten. Keine ungeprüften Verkaufspreise in Abrechnungen übernehmen.
- [x] Unter `/slager` Menge, NPC-Stückwert, Einzelwerte und Gesamtwert je FC anzeigen. Die acht Item-IDs und Werte anhand der Spieldaten prüfen. Ein zentraler Katalog versorgt Lager und Abrechnung.
- [x] Treibstoff (10155) und Reparaturmaterial (10373) separat erfassen. Beide zählen nicht zum Beutewert. Pro FC und Material einen gemeinsamen Mindestbestand speichern. Null deaktiviert die Überwachung.
- [x] Nur bei bestätigtem Bestand **unter** dem Grenzwert eine rote Overlaywarnung anzeigen, auch bei eingeklappter FC. Beim Unterschreiten einmal im Chat melden. Bei Erreichen des Grenzwerts Warnung entfernen und erneute Meldung ermöglichen. Fehlende Fächer lösen keinen Nullalarm aus.

| Beute | Normal in Gil | EX in Gil |
|---|---:|---:|
| Geborgenes Halsband | 13.000 | 34.500 |
| Geborgener Ring | 8.000 | 27.000 |
| Geborgener Armreif | 9.000 | 28.500 |
| Geborgener Ohrring | 10.000 | 30.000 |

**Sprachtest:** Dieselbe Truhe mit deutschem und englischem Client erfassen, anschließend französische und japanische Darstellung prüfen. Pro Item-ID müssen Bestand, Schwellenwert und Gil-Wert identisch bleiben. Sprachwechsel dürfen weder doppelte Positionen noch neue Warnungen erzeugen.

**Abnahme:** Bei Grenze 100 die Folge 100 → 99 → 90 → 100 → 99 testen. Das ergibt zwei Chatwarnungen. Zusätzlich mit eingeschränkten Truhenrechten, Entnahmen und gleichzeitig geöffneten Truhen in zwei Clients testen. Eine Verschiebung zwischen Fächern darf keine doppelte Beute erzeugen.

## 0.4.0 – Manuelle Abrechnung und Auszahlung

[0.4.0.30 veröffentlicht](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.4.0.30) · [Build 30](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50346798564) hat Windows-Build, Versionsgleichheit, öffentliche `repo.json` und SHA-256 der heruntergeladenen ZIP bestätigt. C#-Tests und PostgreSQL-17-Tests für parallelen Abschluss, Verbindungsabbruch, Auszahlungen und manuelle Klärung bestanden. Ohne Spieltest freigegeben. Der Test auf zwei Spielclients steht aus. Pause nach 0.4.0.

1. Unter `/spay` pro FC einen frischen und vollständigen Truhenstand auswählen. Es zählt der tatsächliche Bestand der acht Beutearten. Die Loot-Historie dient nicht als Abrechnungsgrundlage.
2. Vorschau mit Stückzahlen, Preisen, Bruttowert, Betriebskosten, verteilbarem Gewinn, Beteiligten und Beträgen anzeigen. Betriebskosten je FC deaktiviert, prozentual oder als fester Gil-Betrag. Keine negative Verteilung und kein Abschluss ohne Beteiligte.
3. Beim Bestätigen Rechte, Bestandsrevision, Kosten und Empfänger erneut prüfen. Bei Änderungen neue Vorschau fordern. Pro FC nur eine Abrechnung für denselben Bestand zulassen, auch bei Doppelklick oder zeitgleichen Bestätigungen.
4. Beträge in ganzen Gil gleichmäßig auf alle zum Abschluss zugewiesenen Mitglieder verteilen. Rest-Gil einzeln nach aufsteigender Mitglieds-ID in fester Reihenfolge verteilen. Die Summe aller Anteile plus Kosten muss exakt dem Bruttowert entsprechen.
5. Bestätigte Abrechnung mit Werten und Mitglieds-IDs archivieren. Spätere Änderungen an Rollen, Namen oder Preisen ändern keine abgeschlossenen Beträge. Persönliche Auszahlungen über die beteiligten FCs summieren.
6. Alle acht Gegenstandsarten manuell entnehmen und verkaufen. Erst ein neuer, vollständiger Nullbestand dieser acht Arten hebt die Sperre auf. Material darf in der Truhe bleiben. Bei neuer Einlagerung vor bestätigtem Leerstand darf nur die zugewiesene Leitung den Vorgang nach Prüfung mit Begründung klären.
7. Gil im Spiel manuell auszahlen und je Empfänger mit Zeitpunkt und bestätigender Person dokumentieren. Eine bestätigte Entnahme ist keine Zahlungsbestätigung. Offene Forderungen bleiben erhalten.

**Abnahme:** A verteilt 1.000 Gil auf Spieler 1 und 2, B verteilt 600 Gil auf Spieler 2 und 3. Erwartet werden 500, 800 und 300 Gil. Zusätzlich nicht teilbare Beträge, Teilentnahme, fehlendes Fach, Rechtewechsel nach Abschluss, Doppelbestätigung und Verbindungsabbruch testen.

## 0.5.0 – Gemeinsames Hauptfenster und Overlay

[0.5.0.33](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.5.0.33) veröffentlicht. [Technische Tests und öffentliche Downloadprüfung](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50353580395) bestanden.

- [x] Beschriftete Seitenleiste mit einfarbigen Symbolen und frei wählbarer Akzentfarbe.
- [x] Lager, Abrechnung und Verwaltung als direkte Ziele im Hauptfenster. Notizen und Overlay bleiben eigenständig.
- [x] Übersicht und Fortschritt ab erster lokaler Sichtung. Keine Änderung der Rückkehrzeiten.
- [ ] Im Spiel Fenstergrößen, Lesbarkeit, Befehle, Spalten und automatisches Ausblenden in Inhalten prüfen. Veröffentlichung ohne Spieltest freigegeben.

## Entscheidungen vor der jeweiligen Freigabe

- **0.2.0 entschieden** – Offiziere verwalten nur eigene FCs für andere Mitglieder. Bei verlorenem Leitungsschlüssel übernimmt ausschließlich der Datenbankbetreiber nach Identitätsprüfung die Wiederherstellung.
- **Für 0.3.0 entschieden** – Alle fünf Gegenstandsfächer müssen gemeinsam geladen sein. Teilaufnahmen liefern keinen Gesamtwert und keine Warnungen.
- **Für 0.4.0 entschieden** – Prozentuale Betriebskosten immer abrunden. Rest-Gil in fester Mitgliedsreihenfolge verteilen. Manuelle Klärung durch die Leitung dokumentieren. Veröffentlichung nach bestandenen technischen Tests ohne Spieltest freigegeben.

## Freigabe jedes Updates

Änderungen zuerst mit getrennten Testteams prüfen. Danach Datenbankerweiterungen, kompatiblen Client und zuletzt die neue Funktion freigeben. Im Fehlerfall die betroffene Funktion deaktivieren und gespeicherte Abrechnungen erhalten. Einen alten Client mit ungefiltertem Zugriff auf geschützte Teams niemals als Rückfalllösung zulassen. Abschließend Build, Versionsnummer, öffentliche `repo.json`, ZIP und den Ingame-Test mit zwei Installationen dokumentieren.
