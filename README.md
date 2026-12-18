# SubmarineTrackerSync

[Entwicklungsplan und Abnahmetests](ROADMAP.md)

Eigenständiges Dalamud-Zusatzplugin für SubmarineTracker 2.0.6.3, API 15. Der Ingame-Test steht noch aus. Das Original bleibt unverändert. Ohne geladenen Tracker pausieren Datenzugriff und Synchronisation.

## Navigation ab 0.5.0

`/sm` öffnet das Hauptfenster. `/stsync` bleibt als Alias verfügbar. Über die Seitenleiste erreichst du Übersicht, U-Boote, Lager, Abrechnung, Team, Verwaltung (je nach Berechtigung), Overlay, Benachrichtigungen und Einstellungen.

| Befehl | Ziel |
| --- | --- |
| `/sadmin` | Verwaltung im Hauptfenster |
| `/slager` | Lager im Hauptfenster |
| `/spay` | Abrechnung im Hauptfenster |
| `/sn` | Eigenes Notizfenster |
| `/sus` oder `/stteam` | Overlay ein- oder ausblenden |

Die Akzentfarbe lässt sich in den Einstellungen ändern. Der Balken einer Fahrt beginnt bei der ersten Beobachtung dieser Rückkehrzeit auf diesem Gerät. Bei einer bereits laufenden Fahrt zeigt er nur den seitdem beobachteten Fortschritt. Der Countdown verwendet die Rückkehrzeit des Trackers.

## Verbindungsstatus im Overlay

Grün bedeutet, dass der letzte vollständige Abgleich innerhalb deines Abrufintervalls liegt. Gelb erscheint bei Überschreitung oder nach dem ersten Fehler. Rot erscheint nach drei fehlgeschlagenen Versuchen in Folge. Die Zeit bezieht sich immer auf den letzten Erfolg. Ohne ersten Erfolg steht dort „Noch kein Abgleich“. Bekannte Timer laufen während einer Verbindungsstörung weiter. Die Wiederholungen laufen bis zum Erfolg im eingestellten Fehlerintervall. Die tatsächliche Dauer eines Versuchs kommt jeweils hinzu.

## Automatischer und manueller Abgleich

Der Tracker reagiert auf Änderungen der lokalen SQLite-Datei und ihres WAL. Er bündelt Schreibvorgänge für 200 ms und startet dann den Abgleich. Läuft bereits ein Abgleich, folgt der nächste danach. Bei Verbindungsfehlern gilt die eingestellte Wartezeit. Der regelmäßige Abruf bleibt als Rückfall erhalten.

Unter `/sm` liest **Synchronisieren** die lokalen Tracker-Daten und den aktuellen Teamstand. Für bereits geteilte FCs bleibt pro Boot-ID der spätere Rückkehrzeitpunkt und der höhere Rang erhalten. Geänderte Werte gehen ans Team. Anschließend wird der Teamstand neu geladen. Dabei wird keine weitere FC freigegeben. Bei vier belegten Plätzen bleiben die Teamboote erhalten. Das Original bleibt schreibgeschützt.

Die gleiche Regel gilt beim Start, bei automatischen Abrufen und beim Abholen. Ein Rückkehrzeitpunkt von 0 oder eine kürzere Fahrt setzt den bisherigen Zeitpunkt nicht zurück. Liegt eine Abholmeldung zur letzten Rückkehr vor, zeigen beide Ansichten „Abgeholt“. Eine spätere Rückkehrzeit hat wieder Vorrang. Abholmeldungen werden unabhängig davon gespeichert.

## Mitglieder und Abholmeldungen

Unter `/sm` einen Anzeigenamen speichern. Der Name ist frei wählbar. Zur Identifikation dient ein persönlicher Schlüssel. **Lokal trennen** behält die Mitgliedschaft. **Team verlassen** entfernt Mitgliedschaft, Zuweisungen und Notiz. Die Leitung muss vorher übergeben.

Jedes Mitglied hat eine eigene einzeilige Teamnotiz mit maximal 100 Zeichen. Mit `/sn` oder unter **Mitglieder → Meine Notiz bearbeiten** das Notizfenster öffnen und **Speichern** wählen. Das Overlay zeigt im aufklappbaren Bereich **Teamnotizen** die eigene Notiz zuerst, dann alle anderen mit Namen. Alle sehen den Text beim nächsten Abruf. Nur die Installation mit dem zugehörigen Mitgliedsschlüssel kann ihn bearbeiten oder löschen. Der Austritt entfernt die Notiz. Keine Geheimnisse eintragen.

Die letzte Abholmeldung steht beim Boot und als Zusammenfassung in der Mitgliederliste. Im Overlay den Mauszeiger über die Zeit halten. Ein neuer lokaler Reisebericht in der loot-Tabelle des Originaltrackers gilt als Meldung der Installation. Gespeichert werden nur der letzte Melder und Zeitpunkt je Boot, keine Gegenstände. Ohne neue lokale Berichte während der Verbindung gibt es keine Zuordnung. Gleichzeitige Beobachter oder importierte Daten können die Zuordnung verfälschen.

## Team und Anzeige

In `/sm` unter **Overlay** die Schriftgröße, Hintergrunddeckkraft und Timerfarben einstellen. Level, Haltbarkeit, letzter Abholer und Teamnotizen lassen sich separat ausblenden. Bei gelöster Fixierung das Fenster an der Titelleiste verschieben und am Rand skalieren. **Position und Größe zurücksetzen** bringt das Fenster wieder ins Bild.

**Zustand** zeigt die aktuelle Haltbarkeit des schwächsten Bauteils. Rumpf, Heck, Bug und Brücke liefern jeweils 0 bis 30.000 Punkte. Das Minimum geteilt durch 300 ergibt Prozent. Beispiel: 12.000 Punkte entsprechen 40 %. Der Wert berücksichtigt keinen zukünftigen Streckenverschleiß. Fehlt eine Messung, bleibt der letzte gültige Teamwert erhalten. Ohne gültigen Wert erscheint „unbekannt“. Beim Verbinden überschreibt ein vorhandener lokaler Wert keinen vorhandenen Teamwert. Änderungen werden nach dem nächsten Abgleich sichtbar.

Unter **Benachrichtigungen** Rückkehr, Abholungen anderer und neue oder bearbeitete Notizen anderer einzeln einschalten. Alle drei Optionen sind anfangs ausgeschaltet. Die Meldungen erscheinen nur im eigenen Chatfenster. Bei aktiviertem Rückkehrhinweis prüft ein zusätzlicher Abruf die aktuelle FC-Freigabe. Der erste erfolgreiche Abruf nach Verbindungsaufbau oder Ausfall setzt den Vergleichsstand ohne alte Meldungen.

Mit **Anpinnen** im Overlay oder unter `/sm` sperrst du Position und Größe auf diesem Gerät. Die Sperre bleibt nach einem Neustart aktiv. Die FC-Zeilen zeigen die Zahl bereiter Boote und den nächsten laufenden Timer. Breite Fenster zeigen den letzten Melder als eigene Spalte. Bei wenig Platz steht der Melder direkt unter dem Bootsnamen. Ein Tooltip über der Rückkehrzeit zeigt die Abholzeit. Die Teamnotizen stehen unter der Flotte.

Während eines Spielinhalts bleibt das Overlay verborgen. Ablaufende Timer öffnen es währenddessen nicht. Nach dem Verlassen gilt wieder die bisherige Sichtbarkeit.

**Overlay bei Rückkehr automatisch öffnen** ist in `/sm` standardmäßig aktiviert. Sobald ein bekannter Team-Timer abläuft, öffnet sich das Overlay unabhängig vom Abrufintervall. Gleichzeitig eintreffende Boote lösen nur ein Öffnen aus. Nach dem Schließen bleibt es bis zur nächsten Rückkehr geschlossen. Beim Start bereits abgelaufene Timer und Boote im Hafen lösen kein Öffnen aus. Die Einstellung gilt lokal. Mit `/sus` oder `/stteam` kannst du das Overlay jederzeit ein- und ausblenden. Ist `/sus` bereits belegt, verwende `/stteam`.

In `/sm` beim Erstellen einen Teamnamen angeben oder später **Teamnamen speichern** wählen. Nur die Leitung kann den gemeinsamen Namen ändern. Die Anzeige verwendet Gildenkürzel@Welt und die Namen der Boote aus dem Originaltracker. Fehlende Namen werden beim nächsten Abruf aus den lokalen Daten ergänzt. Grün bedeutet alle zurück oder im Hafen, Gelb teilweise zurück und Rot alle unterwegs. Die Kopfzeile zeigt die früheste Rückkehr, wenn noch alle unterwegs sind.

## Rechteverwaltung mit /sadmin

1. **Bestehendes Team** – Zuerst alle Installationen aktualisieren. Bis zur Aktivierung gilt noch der alte Zugriff per Teamcode. Die hinterlegte Leitung prüft die Mitglieder und weist jeder Person die richtigen FCs zu, auch sich selbst. Jede Zuweisung ist zugleich für die künftige Gewinnbeteiligung maßgeblich.
2. **Umstellen** – Unter `/sadmin` auf **FC-Rechte aktivieren** klicken und bestätigen. Danach sind alte Clients gesperrt. Eine Rückkehr zum alten Zugriff ist in der Oberfläche nicht vorgesehen. Neue Teams starten direkt mit aktiven Rechten.
3. **Freischalten** – Leitung und Offiziere prüfen Anfragen anhand der Geräte-ID mit der anfragenden Person. Neue Mitglieder erhalten zunächst keine FC. Offiziere können anderen nur eigene FCs zuweisen oder entziehen. Die Leitung kann alle Zuordnungen verwalten. Änderungen werden auf anderen Geräten beim nächsten erfolgreichen Abruf sichtbar.
4. **Übergabe** – Nur die Leitung kann Offiziere ernennen, zurückstufen, das Team umbenennen, löschen oder die Leitung übergeben. Nach bestätigter Übergabe wird die bisherige Leitung Offizier.
5. **Gerätewechsel** – Im umgestellten Team auf dem neuen Gerät beitreten. Die Anfrage offen lassen. Die Geräte-ID aus **Team** am bisherigen Gerät unter **Eigenes Gerät wechseln** eingeben und prüfen. Nach Bestätigung verliert das alte Gerät den Teamzugriff. Auf dem neuen Gerät bleibt die bisherige Mitglieds-ID erhalten.

Bei verlorener Leitung oder einem Team ohne hinterlegte Leitung darf nur der Datenbankbetreiber nach unabhängiger Identitätsprüfung die Zuordnung wiederherstellen. Der Teamcode und der Anzeigename genügen dafür nicht. Den alten Gerätezugang sperren und die geprüfte Geräte-ID der bestehenden Mitglieds-ID in einer Transaktion zuordnen. Es gibt keine automatische Übernahme durch den ersten Beitritt.

## Installation über Dalamud

```text
https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/latest/download/repo.json
```

In `/xlsettings` unter **Experimental → Custom Plugin Repositories** diese URL hinzufügen, aktivieren und speichern. Anschließend in `/xlplugins` nach **Submarine Tracker Sync** suchen und installieren. Bei einem Wechsel vom Entwicklungsplugin zuerst dessen DLL-Pfad aus **Dev Plugin Locations** entfernen und Dalamud neu starten. Das Originalplugin SubmarineTracker bleibt installiert und aktiviert.

## Einrichtung

1. Die Teamleitung richtet das Projekt wie unter **Datenbank aktualisieren** beschrieben ein.
2. Alle Mitglieder installieren das Zusatzplugin wie oben beschrieben. Für Updates bleibt die Repository-URL gleich.
3. **Teamleitung** öffnet /sm → Neues Team erstellen, trägt die Projekt-ID und den öffentlichen Publishable Key ein und erstellt das Team. Keine Secret- oder service_role-Schlüssel verwenden. Mit **Einladung kopieren** die gesamte STS1-Einladung privat teilen.
   **Mitglieder** brauchen nur das Plugin mit aktivem Tracker. In /sm die Einladung mit Strg+V einfügen und **Team beitreten** anklicken. Die Verbindung wird nach erfolgreichem Beitritt lokal gespeichert. Die Einladung enthält Projekt-ID, öffentlichen Schlüssel und geheimen Teamcode im Klartext. Nur vertrauenswürdige Einladungen verwenden.
4. Die Leitung prüft die lokale FC in `/sm` und gibt sie frei. Das weist der Leitung die FC zu. Weitere Zuweisungen erfolgen unter `/sadmin`. Maximal zehn FCs mit je vier Booten. `/sus` und `/stteam` schalten das Overlay um.
5. Mit zwei Installationen testen. Nach einer Änderung im Original bis zu zwei Abrufintervalle warten, dann auf beiden PCs Level und Timer vergleichen. Original deaktivieren und prüfen, dass die Anzeige pausiert.

## Grenzen

Teamcode und persönlicher Schlüssel liegen in der Plugin-Konfiguration. Diese Datei privat halten. Bei aktivierten Rechten erlaubt der Code allein nur eine Anfrage. Die Serverprüfung bezieht sich auf die gespeicherten Teamdaten. Lokale Daten des Originaltrackers bleiben unverändert.

Der Reader öffnet SubmarineTracker/submarine-sqlite.db neben dem eigenen Konfigurationsordner schreibgeschützt. Übertragen werden Teamname, Gildenkürzel, Welt, Bootsname, FC-ID, Boot-ID, Level, Rückkehrzeit und technische Zugangsdaten und Revisionen. Nummerierung nach Boot-ID. Schemaänderungen des Originals können Anpassungen erfordern.

Unter **/sm → Einstellungen** kannst du den regulären Abruf und die Wartezeit nach einem Fehler separat von 5 bis 600 Sekunden einstellen. Mit **Intervalle speichern** gelten die Werte auf diesem PC auch nach einem Neustart. **Standardwerte** stellt 15 Sekunden für den Abruf und 30 Sekunden für die Wiederholung ein. Anschließend speichern.

Die Wartezeit zählt ab Ende des letzten Versuchs. Kürzere Intervalle erhöhen die Zahl der Supabase-Anfragen. Die Timer im Overlay laufen unabhängig davon weiter. Bei einem fehlgeschlagenen ersten Beitritt bitte die Einladung prüfen und erneut beitreten.

Bei gleichzeitigen Änderungen wird der aktuelle Teamstand erneut verglichen. Nach drei Konflikten folgt der nächste Versuch beim nächsten Abruf.


## Gildentruhe und Lager

**Voraussetzung.** Das Team benötigt aktive FC-Rechte. Die Leitung prüft in `/sadmin` die Zuweisungen und bestätigt die Umstellung. Nur zugewiesene Mitglieder synchronisieren die jeweilige Truhe. Die Leitung und Offiziere können Mindestbestände nur für ihre eigenen FCs ändern.

1. Im Spiel die Gildentruhe öffnen und unter `/slager` den Ladezustand prüfen. Die fünf Gegenstandsfächer nacheinander ansehen und auf „5/5 Fächer“ warten. Gil und Kristalle werden nicht gelesen. Das Plugin bewegt keine Gegenstände.
2. Jedes geladene Fach muss 50 lesbare Plätze haben. Der Leser übernimmt erst eine mindestens 1,6 Sekunden unveränderte Aufnahme. Unter **Fachdetails** stehen Zeitpunkt, meldendes Mitglied und Revision. Ein leeres geladenes Fach zählt als erfasst. Ältere Fächer ergänzen keine Teilaufnahme. Bei fehlenden Rechten kann die Gesamtanzeige deshalb gesperrt bleiben.
3. Nur eine gemeinsame Erfassung aller fünf Fächer bis zu einem Alter von 24 Stunden liefert Gesamtwerte und rote Warnungen. Bei konkurrierenden Änderungen oder einer abgelehnten Meldung die Truhe erneut öffnen. Die Datenbank verwirft veraltete Revisionen und Meldungen, die über 30 Sekunden unterwegs waren. Die Systemzeit muss stimmen.
4. Die acht Schmuckarten sind über die IDs 22500 bis 22507 getrennt. Das Plugin vergleicht den Stückwert mit der lokalen Spieltabelle. Bei abweichendem Preis oder ungeprüfter HQ-Variante bleibt der Gesamtwert offen. Material zählt nicht zum Beutewert. Namen kommen aus der Spielsprache. Fehlt ein Name, bleibt die Position mit ihrer ID sichtbar.
5. Unter `/slager` pro FC die Mindestbestände für Treibstoff (10155) und Reparaturmaterial (10373) festlegen. Null deaktiviert die jeweilige Überwachung. Rote Hinweise bleiben auch über eingeklappten FCs sichtbar. Der Chat meldet das Unterschreiten einmal und erst nach Erreichen des Grenzwerts erneut. Der erste Abruf setzt den Vergleichsstand. Chatmeldungen lassen sich lokal ausschalten.

Die Fächererkennung bei eingeschränkten Spielrechten und die Anzeige auf vier echten Sprachclients sind noch im Spiel zu prüfen.

## Abrechnung und Auszahlung mit /spay

1. **Vorbereiten.** Die Leitung prüft in `/sadmin` die FC-Zuweisungen. Alle zugewiesenen Mitglieder erhalten einen Anteil. Nur zugewiesene Offiziere und die zugewiesene Leitung verwalten die Abrechnung. Die Truhe vor jeder Abrechnung unter `/slager` neu erfassen. Alle fünf Fächer müssen gemeinsam geladen sein. Aufnahmen über 24 Stunden, ungeprüfte Preise und HQ-Beute sperren den Abschluss.
2. **Kosten speichern.** Unter `/spay` die FC öffnen und Betriebskosten ausschalten, als feste Gil oder als Prozentsatz mit bis zu zwei Nachkommastellen speichern. Prozentuale Kosten werden immer auf ganze Gil abgerundet. Bei 8.000 Gil und 33,33 % fallen 2.666 Gil Kosten an.
3. **Vorschau prüfen.** Die acht Schmuckarten, Stückzahlen, NPC-Preise und Anteile prüfen. Die Summe abzüglich der Kosten wird gleichmäßig geteilt. Verbleibende Gil gehen einzeln in aufsteigender Reihenfolge der festen Mitglieds-IDs an die ersten Beteiligten. Namen und Rollen bestimmen die Reihenfolge nicht. Beute erst nach bestätigtem Abschluss entnehmen.
4. **Abschließen.** Die Bestätigung schreibt Bestand, Preise, Kosten, Namen und Anteile fest. Bei zwischenzeitlichen Änderungen den aktuellen Stand erneut prüfen. Bei Verbindungsabbruch zuerst den Verlauf neu laden. Eine schon archivierte Abrechnung bleibt bestehen.
5. **Entnehmen und verkaufen.** Im Spiel die acht Beutearten vollständig entnehmen und verkaufen. Die Truhe erneut vollständig erfassen. Material darf bleiben. Die neue Leerstandsmeldung hebt die Sperre auf. Bei erneuter Einlagerung vor der Erfassung muss die zugewiesene Leitung den Verkauf der alten Beute und die Herkunft der neuen Beute prüfen. Nur dann darf sie unter **Erneute Einlagerung vor Leerstand klären** eine Begründung eintragen und die Sperre ausdrücklich aufheben. Das Archiv hält Zeitpunkt, Mitglied und Grund fest.
6. **Auszahlen.** Gil im Spiel manuell übergeben. Im Verlauf die Zahlung pro Person und Abrechnung erst nach der Übergabe bestätigen. Die Entnahme allein markiert keinen Anteil als bezahlt. Mitglieder sehen ihre eigenen offenen und bezahlten Anteile über alle FCs. Frühere Anteile bleiben bei geänderter FC-Zuweisung erhalten. Offene Forderungen oder ausstehende Entnahmen verhindern das Löschen eines Teams.

Die Datenbank prüft die gespeicherten Meldungen. Verkauf und Übergabe im Spiel kann sie nicht selbst beobachten. Zwei gleichzeitig handelnde Personen sollten vor der Gil-Übergabe festlegen, wer auszahlt.

## Datenbank aktualisieren

Für 0.4.0 auf einem 0.3.0-Projekt einmal `Supabase/migrations/005_pay.sql` ausführen. Bei 0.2.1 zuerst Migration 004 ausführen. Neue Projekte beginnen mit `Supabase/supabase.sql` und wenden anschließend 002, 003, 004 und 005 in dieser Reihenfolge an. Bei 0.1.0.17 mit 002 beginnen, bei 0.2.0 mit 003. Ältere Projekte vorab auf den Stand 0.1.0.17 bringen. Vorher sichern. Nach Migration 002 keine alten Installationsskripte mehr ausführen.

Für Tests ausschließlich eine leere lokale PostgreSQL-Datenbank mit den Rollen anon und authenticated verwenden. Mit psql und ON_ERROR_STOP zuerst das Installationsskript, dann test_upgrade.sql und zuletzt test.sql ausführen. Die Testdateien gehören nicht ins Live-Projekt. In einem separaten leeren Testcluster das Installationsskript, Migrationen 002 bis 005, `Supabase/test_roles.sql`, `Supabase/test_chest.sql`, `Supabase/test_pay.sql` und `python3 tests/transfer_race.py` ausführen. Der Paralleltest verwendet psql und hinterlässt zwei Testteams.
