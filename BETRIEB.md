# Datenbank, Updates und Teamumstellung

[README](README.md) · [Anleitung für Spieler](ANLEITUNG.md) · Entwicklung 0.7.6

Dieser Teil richtet sich an die Teamleitung und die Person, die das Supabase-Projekt betreibt. Mitglieder mit einer Einladung können direkt [dem Team beitreten](ANLEITUNG.md#beitreten).

| Ausgangslage | Vorgehen |
| --- | --- |
| Neues, leeres Projekt | [Grundinstallation](#neu) |
| Bereits eingerichtetes Projekt | [Datenbankstand prüfen](#migration) |
| Team verwendet noch den alten Teamcode-Zugriff | [FC-Rechte aktivieren](#umstellen) |
| Plugin aktualisieren oder Entwicklungsversion ersetzen | [Update in Dalamud](#update) |
| Gerät der Leitung verloren | [Wiederherstellung](#wiederherstellung) |

<a id="neu"></a>

## Reservierung ab 0.7.6

Nach 006 ergänzt [007_automation.sql](Supabase/migrations/007_automation.sql) die private Reservierungstabelle und die Funktion `public.stracker_lease`. Die Migration ist für echte Automatisierungsaufträge erforderlich. Für alle Teammitglieder denselben Stand verwenden. Die Windows-App benötigt keine Änderung. Die Migration ändert keine bestehenden Bestände oder Abrechnungen. Bei der Rückkehr zur vorherigen Version kann die Tabelle stehen bleiben. Ältere Clients beachten die Sperren jedoch nicht.

## Neues Projekt einrichten

1. Stelle ein leeres Supabase-Projekt bereit. Prüfe vor jedem Schritt, dass du im richtigen Projekt arbeitest.
2. Öffne den SQL-Editor des Projekts. Öffne die verlinkten Dateien der Reihe nach, kopiere jeweils den **vollständigen SQL-Inhalt** und führe ihn einzeln aus. Warte vor dem nächsten Skript auf die erfolgreiche Ausführung.
3. Bei einem Fehler halte an. Notiere Skript und Fehlermeldung. Prüfe den tatsächlichen Datenbankstand, bevor du fortfährst.

| Schritt | Datei | Zweck |
| --- | --- | --- |
| 1 | [supabase.sql](Supabase/supabase.sql) | Basis für Teams, Mitglieder und Flotten |
| 2 | [002_roles.sql](Supabase/migrations/002_roles.sql) | Rollen, Geräte und FC-Zuweisungen |
| 3 | [003_condition.sql](Supabase/migrations/003_condition.sql) | Zustand der U-Boot-Bauteile |
| 4 | [004_chest.sql](Supabase/migrations/004_chest.sql) | Gildentruhen und Mindestbestände |
| 5 | [005_pay.sql](Supabase/migrations/005_pay.sql) | Kosten, Abrechnungen und Auszahlungen |
| 6 | [006_checked_pages.sql](Supabase/migrations/006_checked_pages.sql) | Geprüfte Truhenfächer und letzter vollständiger Bestand |
| 7 | [007_automation.sql](Supabase/migrations/007_automation.sql) | FC-Reservierungen ab 0.7.6 |

Die Basisdatei enthält bereits die Voraussetzung für Migration 002. Für ein neues Projekt entfällt deshalb die historische Migration 001. Die Dateien mit `test_` im Namen gehören ausschließlich in eine getrennte Testdatenbank.

Gib der Leitung die Projekt-ID und den öffentlichen **Publishable Key** mit dem Präfix `sb_publishable_`. Das Plugin akzeptiert für die Projekt-ID 10 bis 40 Kleinbuchstaben oder Ziffern. Gib weder das Datenbankpasswort noch einen Secret- oder `service_role`-Schlüssel ins Plugin ein. Die Leitung kann jetzt [das Team gründen](ANLEITUNG.md#gruenden).

<a id="migration"></a>

## Bestehendes Projekt aktualisieren

Lege vor Änderungen eine Sicherung an und prüfe, ob sie sich in einer separaten Umgebung wiederherstellen lässt. Orientiere dich am tatsächlich ausgeführten Datenbankstand. Die installierte Plugin-Version allein beweist nicht, welche Migrationen bereits gelaufen sind.

| Bekannter Datenbankstand | Noch auszuführende Skripte in Reihenfolge |
| --- | --- |
| Vor 0.1.0.17 | Zunächst auf den Stand 0.1.0.17 bringen. [001_leader_membership.sql](Supabase/migrations/001_leader_membership.sql) betrifft die historische Leitungszuordnung. Bei unklarem Ausgangsstand zuerst die Sicherung prüfen. |
| 0.1.0.17 | 002 → 003 → 004 → 005 → 006 |
| 0.2.0 mit 002 | 003 → 004 → 005 → 006 |
| 0.2.1 mit 003 | 004 → 005 → 006 |
| 0.3.0 mit 004 | 005 → 006 |
| 0.4.0 bis 0.5.3 mit 005 | 006 |
| Ab 0.6.0 mit 006 | Keine weitere Änderung für die geprüfte Erfassung |

**Umstieg auf 006.** Aktualisiere die Datenbank zuerst. Ältere Clients können anschließend keine Truhenmeldungen mehr speichern. Aktualisiert alle Plugin-Installationen. Prüft danach jede FC einmal vollständig. Früher falsch gespeicherte Nullwerte lassen sich aus einem unbekannten Bestand nicht rekonstruieren. Bestehende Abrechnungen bleiben erhalten.

**Nach Migration 002 keine alte Basisinstallation erneut ausführen.** Die Rollenprüfung ist Teil des geänderten Zugriffswegs. Für weitere Schritte verwende ausschließlich die noch fehlenden Migrationen aus der Tabelle zur [Grundinstallation](#neu).

<a id="umstellen"></a>

## Älteres Team auf FC-Rechte umstellen

Die Datenbankmigration und die Aktivierung im Team sind zwei getrennte Schritte. Bis zur Aktivierung gilt für ein älteres Team weiterhin der bisherige Zugriff per Teamcode. Neue Teams starten bereits mit aktiven FC-Rechten.

1. Aktualisiert alle Installationen, bevor die Leitung den bisherigen Zugriff abschaltet.
2. Die hinterlegte Leitung öffnet `/sadmin` und prüft die Mitglieder. Wenn keine Leitung hinterlegt ist, folgt zuerst der [Wiederherstellung](#wiederherstellung).
3. Klappt jedes Mitglied auf und kontrolliert die FC-Zuweisungen. Berücksichtigt auch die Leitung und alle Offiziere. Jede Zuweisung bestimmt zugleich die Beteiligung an künftigen Abrechnungen.
4. Die Leitung wählt **FC-Rechte aktivieren**, liest die Rückfrage und klickt auf **Verbindlich bestätigen**. Ab diesem Zeitpunkt sind alte Clients gesperrt. Die Oberfläche bietet keine Rückkehr zum alten Zugriff.
5. Prüft nach dem nächsten erfolgreichen Abruf mit zwei verschiedenen Mitgliedern, ob nur die jeweils zugewiesenen FCs sichtbar sind. Kontrolliert `/slager` und `/spay` für mindestens eine zugewiesene FC.

<a id="update"></a>

## Update in Dalamud

- **Reguläre Installation.** Öffne `/xlplugins` und aktualisiere **Submarine Tracker Sync**. Die [Repository-Adresse](README.md#installation) bleibt gleich.
- **Wechsel von einer Entwicklungsinstallation.** Entferne zuerst den alten DLL-Pfad des Zusatzplugins aus **Dev Plugin Locations**. Starte Dalamud neu und folge der [Installation](README.md#installation). Lass den Originaltracker installiert und aktiviert.
- **Nach dem Update.** Öffne `/sm`, kontrolliere Version und Verbindungsstatus. Für ein bereits eingerichtetes Team mit Migration 005 musst du weder ein neues Team erstellen noch die Einladung ersetzen.

### Funktionsprüfung im Spiel

- [ ] `/sm` zeigt die erwarteten FCs. Ein Klick auf eine Zeile öffnet die passenden Boote.
- [ ] `/sus` zeigt bei laufender Fahrt die nächste Rückkehr in der Titelleiste. Name und Zeit lassen sich ausblenden.
- [ ] Mit **Beim Spielstart nach dem ersten Sync öffnen** das Spiel neu starten. Vor dem Login den ersten vollständigen Abruf abwarten. Auch ohne Rückkehrer soll das Overlay erscheinen. Schließen und prüfen, dass sich das Fenster beim nächsten Abruf nicht erneut öffnet. Danach die Option ausschalten und den Start wiederholen.
- [ ] Mit deaktivierter Startoption und aktivierter Option **Bei Rückkehr öffnen** vor einer Rückkehr ausloggen. Nach Ablauf der Fahrt einloggen und den ersten vollständigen Abgleich abwarten. Das Overlay soll sich einmal öffnen. Schließen und ohne neue Rückkehr erneut einloggen. Es soll geschlossen bleiben. Auch eine zwischenzeitliche Abholung durch ein anderes Mitglied darf kein Öffnen auslösen.
- [ ] Das vorher sichtbare Overlay verschwindet in einem Spielinhalt und erscheint danach wieder.
- [ ] Eine neue Abholung erreicht gemäß [Test mit zwei PCs](ANLEITUNG.md#sync) die zweite Installation.
- [ ] `/sn` speichert eine harmlose Testnotiz. Ein zweites Mitglied sieht sie nach dem Abruf. Lösche die Testnotiz anschließend.
- [ ] Eine vollständige Truhenerfassung liefert einen Gesamtwert. Prüfe bei eingeschränkten Spielrechten, welche Fächer tatsächlich geladen werden. Prüfe die Gegenstandsnamen in den verwendeten Spielsprachen.
- [ ] Die Abrechnungsvorschau zeigt die erwarteten Beteiligten und Beträge. Für diesen Test genügt die Vorschau. Bestätige keine fiktiven Verkäufe oder Zahlungen im echten Team.

<a id="wiederherstellung"></a>

## Verlorene Teamleitung

Solange das bisherige Gerät noch funktioniert, nutze den [regulären Gerätewechsel](ANLEITUNG.md#geraet). Die neue Anfrage bleibt dabei offen.

Bei verlorenem Leitungszugang oder fehlender hinterlegter Leitung darf nur der Datenbankbetreiber nach unabhängiger Identitätsprüfung die Zuordnung wiederherstellen. Anzeigename und Teamcode reichen dafür nicht aus. Prüfe die bestehende Mitglieds-ID und die neue Geräte-ID. Sperre den alten Gerätezugang und ordne das geprüfte Gerät der bestehenden Mitgliedschaft in einer Transaktion zu. Kontrolliere anschließend Rolle, FC-Zuweisungen und offene Anteile. Es gibt keine automatische Übernahme beim ersten Beitritt.

## Technische Tests für Entwickler

Die [Build-Konfiguration](.github/workflows/build.yml) enthält die verwendeten Testbefehle. Der [Lauf für 0.7.4.60](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50483834179) prüfte die Datenbank, den Windows-Build und das Paket vor der Veröffentlichung.

Für Tests ausschließlich eine leere lokale PostgreSQL-Datenbank mit den Rollen anon und authenticated verwenden. Mit psql und ON_ERROR_STOP zuerst das Installationsskript, dann test_upgrade.sql und zuletzt test.sql ausführen. Die Testdateien gehören nicht ins Live-Projekt. In einem separaten leeren Testcluster das Installationsskript, Migrationen 002 bis 005, `Supabase/test_roles.sql`, `Supabase/test_chest.sql`, Migration 006, `Supabase/test_checked.sql`, `Supabase/test_pay.sql` und `python3 tests/transfer_race.py` ausführen. Der Paralleltest verwendet psql und hinterlässt zwei Testteams.

Die Tests für Timer, Zustände, Lager und Verteilung lassen sich mit `dotnet run --project tests/TimerTests.csproj -c Release` aus dem Repository-Stamm ausführen. Für die automatisierten Tests wird .NET 10 verwendet. Änderungen am Datenbankschema des Originaltrackers können eine Anpassung des schreibgeschützten Lesers erfordern.
