# Automatisierungszentrale · Version 0.7.4.60

Öffne im Spiel `/sm` und wähle **Automatisierung**. Der Kurzbefehl `/sauto` führt direkt zur Seite, falls der Befehl frei ist. Die bisherige Bedienung und die Windows-App bleiben unverändert.

## Fehlende Plugins installieren

Beim Öffnen der Seite prüft die Zentrale alle zwei Sekunden die lokale Plugin-Liste. Das funktioniert auch ohne Teamverbindung und bei ausgeschalteter Schnittstellenprüfung.

- **Nicht installiert** – Über **Schnellinstallation** öffnet sich die Dalamud-Suche mit dem Plugin-Namen. Wähle dort den passenden Eintrag und bestätige die Installation.
- **Kein Treffer** – Wähle **Quelle kopieren** und **Repository-Einstellungen öffnen**. Prüfe die Quelle und füge sie unter „Experimentell“ bei den benutzerdefinierten Plugin-Repositorys mit **+** hinzu. Speichere und öffne die Schnellinstallation erneut. Bereits eingetragene Quellen brauchst du nicht erneut hinzuzufügen.
- **Installiert, aber nicht geladen** – Über **In Dalamud verwalten** lässt sich das Plugin aktivieren oder prüfen. Bei einem Fehler in der Schnittstelle steht ebenfalls die Verwaltung zur Verfügung.
- **Installationsstatus unbekannt** – Über **Jetzt prüfen** die Plugin-Liste neu einlesen. Bei fehlgeschlagener Erkennung erscheint kein Installationsangebot.

Die Quellen folgen den Installationshinweisen von [AutoRetainer](https://github.com/PunishXIV/AutoRetainer#installation), [Lifestream](https://github.com/NightmareXIV/Lifestream#installation) und [vnavmesh](https://github.com/awgil/ffxiv_navmesh#installation). Die Zentrale trägt keine Quelle selbst ein und installiert keine Plugins im Hintergrund.

## Was die Zentrale prüft

Aktiviere **Schnittstellen prüfen**. Bei geöffneter Zentrale wird der Zustand alle zwei Sekunden abgefragt. **Jetzt prüfen** fordert eine neue Abfrage im nächsten Framework-Update an. Ohne laufenden Auftrag und bei geschlossener Seite oder ausgeschalteter Option gibt es keine automatischen Abfragen der drei Zusatzplugins.

| Plugin | Abfrage | Möglicher Grund für eine Sperre |
| --- | --- | --- |
| AutoRetainer | Registrierte Charaktere, Beschäftigung, MultiMode | Aktiver Charakter unbekannt oder laufender Auftrag |
| Lifestream | Reiseaktivität | Reise läuft |
| vnavmesh | Navigationsdaten, laufender Pfad und Wegsuche über SimpleMove | Daten fehlen oder Bewegung läuft |

Alle drei Erweiterungen sind optional. Ein fehlender oder fehlerhafter Anbieter blockiert die gemeinsame Vorprüfung. Die anderen Anzeigen und der normale Tracker bleiben nutzbar. Die reine Zustandsprüfung löst keine Spielaktion aus. Für die Werkstattreise sind AutoRetainer und Lifestream erforderlich. vnavmesh ist optional. Wenn es geladen ist, darf keine andere Wegsuche oder Bewegung laufen.

## Lokale Zuordnung

1. Melde dich auf dem Charakter der gewünschten FC an. Registriere ihn in AutoRetainer und synchronisiere dein Team mit aktiven FC-Rechten.
2. Prüfe den angezeigten Charakternamen und die aktive FC. Wähle **Diesen Charakter zuordnen**. Eine vorhandene Zuordnung muss vor einem Wechsel über **Lokale Zuordnung lösen** entfernt werden.
3. Sobald die Prüfung bestanden ist, zeigt die Zentrale dies an. Die Zusammenfassung nennt andernfalls den nächsten offenen Punkt. Der Prüfverlauf enthält höchstens acht Einträge und wird beim Verlassen der Seite verworfen.

Die Konfiguration speichert pro FC eine lokale Charakter-ID und die Einstellung für die Prüfung. Keine Charakterlisten oder Zuordnungen gehen an Supabase. Das Ausschalten löscht die Zuordnungen nicht. Die Zuordnung ersetzt keine Rechteprüfung im Spiel.

## Zur Werkstatt reisen

1. Stelle sicher, dass der Zielcharakter in AutoRetainer registriert ist und die lokale FC-Zuordnung stimmt. Schalte MultiMode aus und beende laufende Reisen. Der Charakter benötigt Werkstattzugang, einen erreichbaren FC-Hausätheryten und ausreichend Gil. Verwende die Heimatwelt.
2. Richte in Lifestream beim **FC-Haus** den Weg vom Ätheryten zum Eingang ein. Bei Hindernissen im Haus hinterlege zusätzlich den Weg zum Werkstatteingang. Prüfe den Weg vor dem ersten Einsatz mit `/li workshop` auf dem Zielcharakter. Ohne funktionierenden Hauseingangspfad kann die Reise bereits nach dem Teleport enden.
3. Öffne `/sauto` und aktiviere **Schnittstellen prüfen**. Wähle unter **Freigegebene Flotten** eine zugeordnete FC mit mindestens einem abholbereiten Boot. **Zur Werkstatt** startet die Reise direkt. **Charakter wechseln und zur Werkstatt** meldet dich vom aktuellen Charakter ab und startet den Wechsel. Der Teleport kann Gil kosten.
4. AutoRetainer liefert Name und Heimatwelt zur gespeicherten Charakter-ID. Lifestream übernimmt den Charakterwechsel. Nach der Anmeldung werden Charakter-ID, FC und Teamstand erneut geprüft. Erst danach erhält Lifestream den Auftrag `workshop` für Teleport, Hauseingang und Werkstatt. Die reine Reise endet im Werkstattgebiet.

## U-Boote abholen, reparieren und entsenden

Wähle unter **Freigegebene Flotten** den separaten Knopf **Abholen, reparieren und entsenden** bei der gewünschten FC. Dieser Auftrag umfasst die Reise einschließlich eines gegebenenfalls nötigen Charakterwechsels. Prüfe vorab die Einstellungen auf dem Zielcharakter.

1. Aktiviere in AutoRetainer die gewünschten U-Boote und das erneute Entsenden beim Öffnen des Werkstattpults (`SubsAutoResend2`). Für dieselbe Route wähle **Redeploy**. Auch Level-, Freischalt- und Routenpläne werden übernommen. Halte beim Öffnen keine Taste zum Unterdrücken oder reinen Abholen gedrückt.
2. Deaktiviere Luftschiffe, automatische Neuregistrierung und Verkauf nach Reisen. Verwende einen Inventarplan ohne Wegwerfliste. Prüfe auch Einstellungen für Teilewechsel. Das Plugin ändert deine AutoRetainer-Konfiguration nicht.
3. Sorge für FC-Berechtigungen, genügend freien Inventarplatz, Treibstoff und Reparaturmaterial. Die Zahl der benötigten Plätze und Materialien hängt von der Reise ab. AutoRetainer repariert Teile mit Haltbarkeit null vor dem erneuten Entsenden. Eine separate Bestätigung der Reparatur liefert die Schnittstelle nicht.
4. Bei mehr als 4,25 Einheiten Abstand zum Pult braucht der Auftrag vnavmesh. Für den Weg und die Prüfung am Pult stehen zusammen 45 Sekunden zur Verfügung. Ohne vnavmesh kannst du selbst ans Pult gehen und dort den Auftrag starten.
5. Die Zentrale vergleicht Namen und Rückkehrzeiten aller aktivierten U-Boote mit dem Teamstand. Mindestens eines muss fällig sein. Ein Boot ohne laufenden oder abgeschlossenen Timer, ein unklarer Name oder ein reiner Abholplan blockiert die Übergabe. Bei veralteten Daten zuerst die Angaben in AutoRetainer und SubmarineTracker aktualisieren.

**Das Pult wird einmal geöffnet.** AutoRetainer entscheidet über die Reihenfolge und kann auch während des Ablaufs zurückkehrende, aktivierte Boote bearbeiten. Die Zentrale überwacht die zu Beginn fälligen aktivierten Boote maximal fünf Minuten. Erst neue zukünftige Rückkehrzeiten für alle diese Boote bestätigen die Entsendung. Ein fehlender Timer oder eine Abholung allein genügt nicht. Bei einer Störung prüfe die offenen Boote und AutoRetainer, bevor du erneut startest. Der bisherige Knopf endet nach der Überwachung. Für die Einlagerung steht ein eigener Knopf bereit.

## Verkaufsgegenstände einlagern

1. Öffne unter **Freigegebene Flotten** bei der gewünschten FC **Einlagerung einrichten**. Aktiviere die Freigabe und prüfe jede Zuordnung. Die Einstellungen werden lokal pro FC gespeichert. Andere Mitglieder übernehmen sie nicht.
2. **Auto** sucht in den zugänglichen Fächern zuerst gleichartige Stapel und dann freie Plätze. **Fach 1** bis **Fach 5** binden das Item an genau ein Fach. **Behalten** schließt das Item aus. HQ und NQ bleiben getrennt. Bei Platzmangel in einem festen Fach bleibt der Rest im Inventar.
3. Wähle **Abholen, reparieren, entsenden und einlagern**. Die beiden bisherigen Reiseknöpfe und der bisherige U-Boot-Auftrag öffnen keine Truhe.
4. Für eine Runde über mehrere FCs aktiviere vor dem Start **Nach Einlagerung weitere freigegebene, bereite FCs abarbeiten**. Die Start-FC kommt zuerst. Weitere bereits fällige, zugeordnete und für die Einlagerung freigegebene FCs werden jeweils höchstens einmal berücksichtigt. Die Checkbox setzt sich beim Start zurück. Neue Rückkehrer starten keine weitere Runde. Nach einer Störung wird die Runde abgebrochen.

**Auch vorher vorhandene Beute wird übertragen.** Es gilt der vollständige Bestand in den vier normalen Inventartaschen des jeweils eingeloggten Zielcharakters. Maßgeblich sind die acht Verkaufsartikel im Preiskatalog mit den IDs 22500 bis 22507. Die Herkunft lässt sich dabei nicht unterscheiden. Treibstoff, Reparaturmaterial, alle anderen Items, Gil, Kristalle, Satteltaschen und Gehilfen bleiben unangetastet.

Nach bestätigter Entsendung wartet das Plugin auf das Ende der Pultaktionen. Gibt es nichts einzulagern, ist dieser Auftrag erledigt. Sonst sucht es die Gildentruhe in der Werkstatt und verwendet bei Bedarf vnavmesh. Ohne erreichbare Werkstatttruhe stoppt der Auftrag. Die Figur benötigt die entsprechenden Einlagerungsrechte. Die Spieloberfläche bestimmt die zugänglichen Fächer und das Spiel entscheidet über die Berechtigung zum Verschieben.

Während des Vorgangs keine Items bewegen oder Fächer wechseln. Jede Bewegung geht aus dem Inventar in die Truhe. Die nächste Bewegung wartet auf zwei übereinstimmende Prüfungen von Quelle und Ziel im Abstand von mindestens 450 Millisekunden. Vor dem Schließen werden Inventar und zuletzt verwendetes Zielfach erneut geprüft. Bei einer Rücknahme stoppt die Runde ohne automatischen Wiederholungsversuch. **Einlagerungsprotokoll** zeigt die letzten 50 lokalen Meldungen dieser Pluginsitzung. Bei einem Fehler prüfe beide Bestände im Spiel. Bereits abgeschlossene Transfers bleiben bestehen. Die bestehende Lagererfassung läuft weiter und ihre Bestätigungsregeln bleiben aktiv. Eine lokale Transferbestätigung gilt nicht als vollständiger Lagerabgleich oder Auszahlung.

### Nach Schmuckart in Reihen sortieren

Öffne unter `/sauto` die **Einlagerung einrichten** der gewünschten FC. Aktiviere **Nach Schmuckart in Reihen sortieren**. Ohne diese Option bleibt die bisherige Platzwahl aktiv.

- **Eine Box** – Wähle die erste Box und lasse die zweite auf **Gemeinsam**. Beide Varianten einer Schmuckart verwenden denselben Bereich mit getrennten Stapeln.
- **Zwei Boxen** – Wähle ein zweites Fach. Bei **Auto** kommt die gewöhnliche Variante in die erste Box und die teurere in die zweite. Beide verwenden dieselben Zeilen.
- **Ausnahmen** – **Behalten** gilt weiterhin. Ein fest gewähltes Fach muss zur Auswahl gehören. Andernfalls ist der Start für diese FC gesperrt. Ändere das betroffene Item auf **Auto** oder eines der ausgewählten Fächer.

| Schmuckart | Startzeile | Reserve | Plätze je Box |
|---|---:|---|---:|
| Halsketten | 1 | 2 | 10 |
| Ringe | 3 | 4 | 10 |
| Armreife | 5 | 6 und 7 | 15 |
| Ohrringe | 8 | 9 und 10 | 15 |

Mit **Hoch** verschiebst du eine Schmuckart in den vorherigen Bereich. **Standardreihenfolge** stellt die Tabelle wieder her. Die Reihenfolge gilt für beide Boxen der jeweiligen FC.

Das Plugin füllt passende Stapel innerhalb des Bereichs zuerst auf. Anschließend nutzt es freie Plätze von links nach rechts und dann die nächste Zeile. Nach fünf vollen Armreifstapeln in Zeile 5 füllt es beispielsweise den angebrochenen Stapel in Zeile 6. Sind alle Plätze im Bereich belegt, bleibt der Rest im Inventar. Das Plugin verschiebt keine vorhandenen Truhenbestände. Die Anzeige und das Protokoll nennen Fach, Zeile und Spalte. Die Zuordnung setzt die Standardansicht mit fünf Spalten ohne zusätzliche Anzeigesortierung voraus.

### Stopp und Fehlerfälle

Auf dem Weg zum Pult stoppt `/sauto stop` die Wegsuche oder die eigene Bewegung. **Während der Pultaktionen beendet der Befehl die Überwachung und verwirft die Folgeschritte. Stoppe laufende Aktionen direkt in AutoRetainer.** Dessen globale Abbruchfunktion würde auch andere Aufgaben abbrechen.

Bei der Einlagerung stoppt `/sauto stop` weitere Bewegungen und FC-Wechsel. Eine bereits übermittelte Verschiebung kann noch abgeschlossen werden.

Nutze **Reise stoppen** oder `/sauto stop`. Beim Verlassen der Seite bleibt die Reise aktiv und hat ein eigenes Statusfenster. Ein Stopp beendet die Ablaufsteuerung. Bei einem noch laufenden eigenen Auftrag fordert das Plugin Lifestream zum Abbruch auf. Ein bereits ausgelöster Logout oder Teleport kann dennoch abgeschlossen werden. Während der Reise keine weiteren Aufträge an Lifestream senden. Seine Abbruchfunktion wirkt auf die gesamte Warteschlange.

Vor dem Start sind 30 Sekunden für die Prüfung vorgesehen. Für den Wechsel und die Reise gelten jeweils 180 Sekunden, für die Prüfung nach der Anmeldung 45 Sekunden. Ein ohne Ankunft beendeter Weg erhält 12 Sekunden für den Zonenwechsel. Es gibt keinen automatischen Wiederholungsversuch und keine Fortsetzung nach einem Plugin-Neustart. Bei einer falschen FC, entzogenen Rechten, ungeklärtem Ziel oder paralleler Bewegung die Voraussetzungen prüfen und neu starten.

### Testplan

`dotnet run --project tests/TimerTests.csproj -c Release` prüft die Zustandsübergänge mit simulierten Eingaben. Im Spiel gesondert testen, ob der installierte Stand der Zusatzplugins die Daten korrekt übergibt und ob die gewählte Figur das richtige Haus und die Werkstatt erreicht. Je einen Lauf mit und ohne Wechsel, einen manuellen Stopp und einen fehlenden Hauspfad prüfen. Für die Reihensortierung ist keine neue Datenbankmigration nötig.

Für den U-Boot-Auftrag zuerst mit einem aktivierten Boot testen. Prüfe Beute, Reparatur bei einem defekten Teil und neue Rückkehrzeit im Spiel. Danach mit mehreren fälligen Booten, deaktiviertem Pultstart, vollem Inventar und fehlendem Reparaturmaterial prüfen. Eine Teilabholung darf keinen vollständigen Erfolg anzeigen.

Die Tests in `tests/DepositTests.cs` vergleichen Mengen und Ziele für 8.160 Kombinationen aus Artikel, Qualität und Stapelgrößen. Für den Praxistest zunächst nur eine FC und einen Verkaufsartikel mit kleiner Menge freigeben. Vorhandenen Stapel, leeres Fach, volles Fach, fehlende Rechte, manuellen Stopp und die beiden Bestände nach dem Transfer prüfen. Erst danach die Mehrfachrunde mit zwei FCs prüfen.
