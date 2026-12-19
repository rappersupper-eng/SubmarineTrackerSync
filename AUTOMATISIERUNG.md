# Automatisierungszentrale · Entwicklung 0.7.0

Öffne im Spiel `/sm` und wähle **Automatisierung**. Der Kurzbefehl `/sauto` führt direkt zur Seite, falls der Befehl frei ist. Die bisherige Bedienung und die Windows-App bleiben unverändert.

## Fehlende Plugins installieren

Beim Öffnen der Seite prüft die Zentrale alle zwei Sekunden die lokale Plugin-Liste. Das funktioniert auch ohne Teamverbindung und bei ausgeschalteter Schnittstellenprüfung.

- **Nicht installiert** – Über **Schnellinstallation** öffnet sich die Dalamud-Suche mit dem Plugin-Namen. Wähle dort den passenden Eintrag und bestätige die Installation.
- **Kein Treffer** – Wähle **Quelle kopieren** und **Repository-Einstellungen öffnen**. Prüfe die Quelle und füge sie unter „Experimentell“ bei den benutzerdefinierten Plugin-Repositorys mit **+** hinzu. Speichere und öffne die Schnellinstallation erneut. Bereits eingetragene Quellen brauchst du nicht erneut hinzuzufügen.
- **Installiert, aber nicht geladen** – Über **In Dalamud verwalten** lässt sich das Plugin aktivieren oder prüfen. Bei einem Fehler in der Schnittstelle steht ebenfalls die Verwaltung zur Verfügung.
- **Installationsstatus unbekannt** – Über **Jetzt prüfen** die Plugin-Liste neu einlesen. Bei fehlgeschlagener Erkennung erscheint kein Installationsangebot.

Die Quellen folgen den Installationshinweisen von [AutoRetainer](https://github.com/PunishXIV/AutoRetainer#installation), [Lifestream](https://github.com/NightmareXIV/Lifestream#installation) und [vnavmesh](https://github.com/awgil/ffxiv_navmesh#installation). Die Zentrale trägt keine Quelle selbst ein und installiert keine Plugins im Hintergrund.

## Was die Zentrale prüft

Aktiviere **Schnittstellen prüfen**. Bei geöffneter Zentrale wird der Zustand alle zwei Sekunden abgefragt. **Jetzt prüfen** fordert eine neue Abfrage im nächsten Framework-Update an. Bei geschlossener Seite oder ausgeschalteter Option gibt es keine automatischen Abfragen der drei Zusatzplugins.

| Plugin | Abfrage | Möglicher Grund für eine Sperre |
| --- | --- | --- |
| AutoRetainer | Registrierte Charaktere, Beschäftigung, MultiMode | Aktiver Charakter unbekannt oder laufender Auftrag |
| Lifestream | Reiseaktivität | Reise läuft |
| vnavmesh | Navigationsdaten, laufender Pfad und Wegsuche über SimpleMove | Daten fehlen oder Bewegung läuft |

Alle drei Erweiterungen sind optional. Ein fehlender oder fehlerhafter Anbieter blockiert die gemeinsame Vorprüfung. Die anderen Anzeigen und der normale Tracker bleiben nutzbar. Es werden ausschließlich lesende Schnittstellen verwendet.

## Lokale Zuordnung

1. Melde dich auf dem Charakter der gewünschten FC an. Registriere ihn in AutoRetainer und synchronisiere dein Team mit aktiven FC-Rechten.
2. Prüfe den angezeigten Charakternamen und die aktive FC. Wähle **Diesen Charakter zuordnen**. Eine vorhandene Zuordnung muss vor einem Wechsel über **Lokale Zuordnung lösen** entfernt werden.
3. Sobald die Prüfung bestanden ist, zeigt die Zentrale dies an. Die Zusammenfassung nennt andernfalls den nächsten offenen Punkt. Der Prüfverlauf enthält höchstens acht Einträge und wird beim Verlassen der Seite verworfen.

Die Konfiguration speichert pro FC eine lokale Charakter-ID und die Einstellung für die Prüfung. Keine Charakterlisten oder Zuordnungen gehen an Supabase. Das Ausschalten löscht die Zuordnungen nicht. Die Zuordnung ersetzt keine Rechteprüfung im Spiel.

## Grenzen dieser Version

Eine erfolgreiche Vorprüfung bestätigt die abgefragten Zustände und mindestens ein laut Teamstand abholbereites Boot. Sie bestätigt weder Werkstattzugang noch Gegenstände, Routen, Reparaturmaterial oder Truhenrechte. Es gibt keinen Charakterwechsel, Teleport, Bewegungsbefehl, Abholvorgang oder Inventartransfer. Für den Test ist keine neue Datenbankmigration erforderlich.

## Testplan

Die Testanwendung unter `tests/TimerTests.csproj` nutzt nachgebildete IPC-Antworten. Sie prüft Anmeldung, Registrierung, Busy-Zustände, MultiMode, fehlende oder abgeschaltete Plugins, einzelne ausgefallene Kanäle, Erholung, FC-Zuordnung, Rechte, Datenalter und Rückkehrstatus. Aufruf mit .NET 10 über `dotnet run --project tests/TimerTests.csproj -c Release`.

Im Spiel gesondert prüfen, ob der Kurzbefehl und die Menüseite funktionieren, die Anzeige bei Plugin-Neuladen aktualisiert wird, ein Charakterwechsel alte Anzeigen verwirft und die lokale Zuordnung einen Neustart übersteht. Bei einem Fehler darf keine Spielaktion ausgelöst werden.
