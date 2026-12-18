# SubmarineTrackerSync

[Entwicklungsplan und Abnahmetests](ROADMAP.md)

Eigenständiges Dalamud-Zusatzplugin für SubmarineTracker 2.0.6.3, API 15. Der Ingame-Test steht noch aus. Das Original bleibt unverändert. Ohne geladenen Tracker pausieren Datenzugriff und Synchronisation.

## Verbindungsstatus im Overlay

Grün bedeutet, dass der letzte vollständige Abgleich innerhalb deines Abrufintervalls liegt. Gelb erscheint bei Überschreitung oder nach dem ersten Fehler. Rot erscheint nach drei fehlgeschlagenen Versuchen in Folge. Die Zeit bezieht sich immer auf den letzten Erfolg. Ohne ersten Erfolg steht dort „Noch kein Abgleich“. Bekannte Timer laufen während einer Verbindungsstörung weiter. Die Wiederholungen laufen bis zum Erfolg im eingestellten Fehlerintervall. Die tatsächliche Dauer eines Versuchs kommt jeweils hinzu.

## Automatischer und manueller Abgleich

Der Tracker reagiert auf Änderungen der lokalen SQLite-Datei und ihres WAL. Er bündelt Schreibvorgänge für 200 ms und startet dann den Abgleich. Läuft bereits ein Abgleich, folgt der nächste danach. Bei Verbindungsfehlern gilt die eingestellte Wartezeit. Der regelmäßige Abruf bleibt als Rückfall erhalten.

Unter `/stsync` liest **Jetzt synchronisieren** die lokalen Tracker-Daten und den aktuellen Teamstand. Für bereits geteilte FCs bleibt pro Boot-ID der spätere Rückkehrzeitpunkt und der höhere Rang erhalten. Geänderte Werte gehen ans Team. Anschließend wird der Teamstand neu geladen. Dabei wird keine weitere FC freigegeben. Bei vier belegten Plätzen bleiben die Teamboote erhalten. Das Original bleibt schreibgeschützt.

Die gleiche Regel gilt beim Start, bei automatischen Abrufen und beim Abholen. Ein Rückkehrzeitpunkt von 0 oder eine kürzere Fahrt setzt den bisherigen Zeitpunkt nicht zurück. Liegt eine Abholmeldung zur letzten Rückkehr vor, zeigen beide Ansichten „Abgeholt“. Eine spätere Rückkehrzeit hat wieder Vorrang. Abholmeldungen werden unabhängig davon gespeichert.

## Mitglieder und Abholmeldungen

Unter `/stsync` zuerst den Pflicht-Anzeigenamen speichern (1–32 Zeichen). Bestehende Mitglieder ohne Namen bleiben im Team und synchronisieren nach dem Speichern wieder. Pro Installation wird nach der Verbindung ein Eintrag mit einem zufällig abgeleiteten Kürzel angelegt. Erst nach dem Update und dem ersten Abruf erscheinen bisherige Mitglieder. Alle Einträge bleiben auch offline sichtbar. **Team verlassen** entfernt den eigenen Eintrag, **Lokal trennen** behält ihn. Einladungen bleiben gültig. Namen sind selbst gewählt und keine verifizierten Spielidentitäten.

Jedes Mitglied hat eine eigene einzeilige Teamnotiz mit maximal 100 Zeichen. Mit `/sn` oder unter **Mitglieder → Meine Notiz bearbeiten** das Notizfenster öffnen und **Speichern** wählen. Das Overlay zeigt im aufklappbaren Bereich **Teamnotizen** die eigene Notiz zuerst, dann alle anderen mit Namen. Alle sehen den Text beim nächsten Abruf. Nur die Installation mit dem zugehörigen Mitgliedsschlüssel kann ihn bearbeiten oder löschen. Der Austritt entfernt die Notiz. Keine Geheimnisse eintragen.

Die letzte Abholmeldung steht beim Boot und als Zusammenfassung in der Mitgliederliste. Im Overlay den Mauszeiger über die Zeit halten. Ein neuer lokaler Reisebericht in der loot-Tabelle des Originaltrackers gilt als Meldung der Installation. Gespeichert werden nur der letzte Melder und Zeitpunkt je Boot, keine Gegenstände. Ohne neue lokale Berichte während der Verbindung gibt es keine Zuordnung. Gleichzeitige Beobachter oder importierte Daten können die Zuordnung verfälschen.

## Team und Anzeige

Mit **Anpinnen** im Overlay oder unter `/stsync` sperrst du Position und Größe auf diesem Gerät. Die Sperre bleibt nach einem Neustart aktiv. Die FC-Zeilen zeigen die Zahl bereiter Boote und den nächsten laufenden Timer. Breite Fenster zeigen den letzten Melder als eigene Spalte. Bei wenig Platz zeigt ein Tooltip über der Rückkehrzeit die Abholmeldung. Die Teamnotizen stehen unter der Flotte.

Während eines Spielinhalts bleibt das Overlay verborgen. Ablaufende Timer öffnen es währenddessen nicht. Nach dem Verlassen gilt wieder die bisherige Sichtbarkeit.

**Overlay bei Rückkehr automatisch öffnen** ist in `/stsync` standardmäßig aktiviert. Sobald ein bekannter Team-Timer abläuft, öffnet sich das Overlay unabhängig vom Abrufintervall. Gleichzeitig eintreffende Boote lösen nur ein Öffnen aus. Nach dem Schließen bleibt es bis zur nächsten Rückkehr geschlossen. Beim Start bereits abgelaufene Timer und Boote im Hafen lösen kein Öffnen aus. Die Einstellung gilt lokal. Mit `/sus` oder `/stteam` kannst du das Overlay jederzeit ein- und ausblenden. Ist `/sus` bereits belegt, verwende `/stteam`.

In `/stsync` beim Erstellen einen Teamnamen angeben oder später **Teamnamen speichern** wählen. Alle Mitglieder können den gemeinsamen Namen ändern. Die Anzeige verwendet Gildenkürzel@Welt und die Namen der Boote aus dem Originaltracker. Fehlende Namen werden beim nächsten Abruf aus den lokalen Daten ergänzt. Grün bedeutet alle zurück oder im Hafen, Gelb teilweise zurück und Rot alle unterwegs. Die Kopfzeile zeigt die früheste Rückkehr, wenn noch alle unterwegs sind.

Für bestehende eigene Supabase-Projekte einmal die aktualisierte Datei `Supabase/supabase.sql` ausführen. Bestehende Teams und Einladungen bleiben erhalten.

## Installation über Dalamud

```text
https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/latest/download/repo.json
```

In `/xlsettings` unter **Experimental → Custom Plugin Repositories** diese URL hinzufügen, aktivieren und speichern. Anschließend in `/xlplugins` nach **Submarine Tracker Sync** suchen und installieren. Bei einem Wechsel vom Entwicklungsplugin zuerst dessen DLL-Pfad aus **Dev Plugin Locations** entfernen und Dalamud neu starten. Das Originalplugin SubmarineTracker bleibt installiert und aktiviert.

## Einrichtung

1. Nur die Teamleitung richtet Supabase ein. Im eigenen Supabase-Projekt Supabase/supabase.sql im SQL-Editor ausführen. test.sql ist nur für eine leere lokale Testdatenbank mit den Rollen anon und authenticated vorgesehen.
2. Alle Mitglieder installieren das Zusatzplugin wie oben beschrieben. Für Updates bleibt die Repository-URL gleich.
3. **Teamleitung** öffnet /stsync → Neues Team erstellen, trägt die Projekt-ID und den öffentlichen Publishable Key ein und erstellt das Team. Keine Secret- oder service_role-Schlüssel verwenden. Mit **Einladung kopieren** die gesamte STS1-Einladung privat teilen. Bereits verbundene Teams können nach dem Update direkt eine Einladung kopieren.
   **Mitglieder** brauchen nur das Plugin mit aktivem Tracker. In /stsync die Einladung mit Strg+V einfügen und **Team beitreten** anklicken. Die Verbindung wird nach erfolgreichem Beitritt lokal gespeichert. Die Einladung enthält Projekt-ID, öffentlichen Schlüssel und geheimen Teamcode im Klartext. Jedes Mitglied kann sie weitergeben. Nur vertrauenswürdige Einladungen verwenden.
4. Im Original die Daten einer FC aktualisieren. In /stsync ihre ID prüfen und einmalig freigeben. Maximal zehn FCs mit je vier Booten. Alle Mitglieder teilen danach Änderungen für diese FCs. `/sus` und `/stteam` öffnen und schließen das Overlay.
5. Mit zwei Installationen testen. Nach einer Änderung im Original bis zu zwei Abrufintervalle warten, dann auf beiden PCs Level und Timer vergleichen. Original deaktivieren und prüfen, dass die Anzeige pausiert.

## Grenzen

Der Code liegt in der lokalen Plugin-Konfiguration. Jeder mit dem Code hat Lese- und Schreibzugriff. Lokal trennen löscht keine Cloud-Daten. Keine individuellen Konten, Sperren oder entfernbare FC-Freigaben. Die RPC erlaubt anonyme Teamerstellung. Nur für den privaten Kreis vorgesehen.

Der Reader öffnet SubmarineTracker/submarine-sqlite.db neben dem eigenen Konfigurationsordner schreibgeschützt. Übertragen werden Teamname, Gildenkürzel, Welt, Bootsname, FC-ID, Boot-ID, Level, Rückkehrzeit und technische Zugangsdaten und Revisionen. Nummerierung nach Boot-ID. Schemaänderungen des Originals können Anpassungen erfordern.

Unter **/stsync → Sync-Intervalle** kannst du den regulären Abruf und die Wartezeit nach einem Fehler separat von 5 bis 600 Sekunden einstellen. Mit **Intervalle speichern** gelten die Werte auf diesem PC auch nach einem Neustart. **Standardwerte** stellt 15 Sekunden für den Abruf und 30 Sekunden für die Wiederholung ein. Anschließend speichern.

Die Wartezeit zählt ab Ende des letzten Versuchs. Kürzere Intervalle erhöhen die Zahl der Supabase-Anfragen. Die Timer im Overlay laufen unabhängig davon weiter. Bei einem fehlgeschlagenen ersten Beitritt bitte die Einladung prüfen und erneut beitreten.

Bei gleichzeitigen Änderungen wird der aktuelle Teamstand erneut verglichen. Nach drei Konflikten folgt der nächste Versuch beim nächsten Abruf.


## Datenbank aktualisieren

Neue Projekte verwenden `Supabase/supabase.sql`. Für bestehende Installationen mit Mitgliedern ergänzt `Supabase/migrations/001_leader_membership.sql` die optionale Teamleitung und prüft, dass sie Mitglied des Teams ist. Eine vorhandene Leitung bleibt bestehen. Ein leeres Feld vergibt keine Rechte. Noch keine neuen Rollenzugriffe in dieser Version.

Für Tests ausschließlich eine leere lokale PostgreSQL-Datenbank mit den Rollen anon und authenticated verwenden. Mit psql und ON_ERROR_STOP zuerst das Installationsskript, dann test_upgrade.sql und zuletzt test.sql ausführen. Die Testdateien gehören nicht ins Live-Projekt.
