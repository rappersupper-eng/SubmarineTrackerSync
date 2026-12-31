# Automatisierungszentrale · Version 0.7.43

## Navigation ab 0.7.54

[MappingTheRealm](https://github.com/PunishXIV/MappingTheRealm) aus `https://love.puni.sh/ment.json` installieren und mit `/mtr` einrichten. Der Tracker nutzt die native MTR-Schnittstelle für Fußwege. Nach dem Gebietswechsel auf die Bodendaten warten. Vor dem ersten Auftrag den Wegtest unter `/sauto` durchführen. Bei der Umstellung andere Navigationsaufträge beenden und vnavmesh deaktivieren. Für andere Plugins wie Lifestream kann die Kompatibilitätsschicht von MTR nötig sein. Ihren Status zeigt `/mtr vnavipc`.

MTR meldet den Abschluss der Bewegung asynchron. Der Tracker prüft zusätzlich die Entfernung zum Ziel und fordert bei einem Abbruch nur den Stopp der eigenen MTR-Route an. Lifestream behält die Anreise und die gespeicherten Hauswege.


Unter **/sauto** findest du vier Bereiche.

- **Einrichtung** prüft Zusatzplugins und ordnet den aktiven Charakter zu.
- **Gilden** zeigt die gewählte Gilde mit Auftrag, Simulation und Einlagerungsregeln.
- **Sicherheit** enthält Inventarreserve, Wartezeiten und Aktionsgrenzen.
- **Verlauf** zeigt den letzten Abschlussbericht, Einlagerungen und das Sicherheitsprotokoll.

**Ein Klick startet genau eine Gilde.** Öffne das Overlay mit `/sus` oder `/stteam`. Unter dem Namen einer bereiten, eingerichteten FC erscheint die Schaltfläche **Start** mit der gewählten Aktion. Sie bleibt auch bei eingeklappter Bootstabelle sichtbar. Ein Hinweis zeigt an, ob ein Charakterwechsel nötig ist.

**Start im Titelmenü**
Aktiviere vorab die Automatisierung, die Schnittstellenprüfung und die Anzeige des Overlays beim Start. Ordne jeder FC den gewünschten Charakter unter `/sauto` zu. Warte im Titelmenü auf den Teamabgleich und klicke bei der gewünschten FC auf **Anmelden** mit der gewählten Aktion. Lifestream benötigt das freie Titelmenü. Gehe aus der Charakterauswahl zuerst zurück. Nach der Anmeldung prüft das Plugin die Charakter-ID, die Gilde und die aktuellen Teamrechte erneut. Simulation und reine Inventareinlagerung benötigen weiterhin einen eingeloggten Charakter.

Unter `/sauto` richtest du die Zuordnung und den Auftrag pro FC ein. Die erste Option folgt der Einlagerungsfreigabe. Die beiden anderen Optionen beschränken den Auftrag auf die Abholung ohne Einlagerung oder die reine Reise.

Login, Rückkehr, Öffnen des Overlays, Synchronisierung und Entsperren starten keine Aufträge. Während eines Auftrags ist kein weiterer Start möglich. Nach Abschluss oder Abbruch wird keine andere FC aufgerufen. Ein gestarteter Auftrag läuft beim Ausblenden des Overlays weiter. Mit `/sauto stop` stoppst du die lokale Steuerung. Separat laufende AutoRetainer-Aufträge dort stoppen.

## Vorhandene Beute einlagern

Unter **/sauto → Gilden** steht die Freigabe **Einlagerung für diese FC freigeben** direkt beim Auftrag. Sie ist unabhängig von der Sortierung. Für künftige Fahrten wähle **Abholen und einlagern** und prüfe im Overlay die Aufschrift **Start • Abholen + einlagern**.

Für eine bereits abgeschlossene Runde bleibe mit dem zugeordneten Charakter in der eigenen Werkstatt. Prüfe zuerst die Behalten-Regeln und die Fachzuordnung. Nur wenn **Nur neue Beute** ausgeschaltet ist, kann der Tracker vorhandene Verkaufsartikel übertragen. Das schließt ältere Bestände der acht konfigurierten Artikel ein. Öffne **/sus**, deaktiviere bei Bedarf **Nur bereit** und drücke bei der Gilde **Vorhandene Beute einlagern**. Das funktioniert auch mit null fälligen Booten. Es gibt keinen Charakterwechsel, Teleport oder Pultzugriff. Sicherheitsprüfung, Mengenreserven und Bestätigung jeder Verschiebung bleiben aktiv.

## Höhenprüfung

Der Verlauf zeigt die horizontale Entfernung und den Höhenunterschied zur Grundstücksmarkierung getrennt. Weicht die Markierung um mehr als 4 m von der Spielerhöhe ab und liegt sie horizontal höchstens 22 m entfernt, sucht der Tracker vor dem Eingang nach dem Boden. Fehlt dort ein Treffer, dient die Spielerhöhe nur als Ausgangswert für die Wegsuche. Die Wegprüfung bleibt aktiv. Die ursprüngliche Markierung dient weiter der Grundstückskontrolle. Für die Interaktion zählen die echte Position der erkannten Tür, höchstens 3,5 m Abstand und das bestätigte eigene Gildengrundstück.

## Gartenweg

Außerhalb des eigenen Grundstücks wird bei einer bestätigten Markierung über 22 m horizontaler Distanz einmal der FC-Teleport gewählt. Im eigenen Garten oder nach dieser Reise kann bei 22 bis 38 m ein einzelner bodengeprüfter Zwischenpunkt helfen. Anschließend wird die Tür neu gesucht. Ohne eindeutige Zuordnung wird kein Dialog bestätigt.

Liefert Mapping the Realm nach drei Versuchen keinen passenden Weg und fehlt ein geeigneter gespeicherter FC-Weg, prüft der Tracker bei höchstens 22 m Abstand die lokale Spielgeometrie. Er prüft die direkte Strecke, zwei Wege mit Zwischenpunkt und bei Bedarf zwei seitliche Zielpunkte auf Boden, Stufen und Hindernisse. Diese Stichproben erkennen nicht jedes Hindernis. Mapping the Realm erhält für den lokalen Gartenweg höchstens einen Bewegungsauftrag mit den geprüften Punkten. Lifestream bleibt für die Anreise und gespeicherte Hauswege zuständig. Ohne bestätigte Strecke bleibt der Charakter stehen. Bei fehlendem Fortschritt greift der bestehende Stopp nach acht Sekunden. Die Türinteraktion setzt weiterhin die Bestätigung des eigenen Gildengrundstücks voraus.

## Weg zur Haustür

Fehlt die Tür nach Ankunft, wartet der Tracker zunächst bis zu 2,5 Sekunden auf die Spielobjekte. Er fragt Mapping the Realm nach einem begehbaren Punkt vor dem Eingang. Ist die Route leer oder endet zu weit entfernt, prüft er mit den eingestellten Pausen bis zu zwei weitere Zugänge. Nur ein geprüfter Weg löst Bewegung aus. Der maximale Abstand für die Interaktion bleibt bei 3,5 Spielmetern.

Wenn Mapping the Realm keine Route findet oder noch lädt, kann der Tracker einen in Lifestream gespeicherten Weg zum Gildenhaus nutzen. Charakter, Wohngebiet, Bezirk, Grundstück sowie Start und Ziel müssen passen. Private Wege werden abgelehnt. Nach beendeter Wegsuche ohne Bewegung fordert der Tracker bei Abbruch die Freigabe der Gilde an. Im Verlauf unter /sauto steht der konkrete Ablehnungsgrund.

## Fällige Reise mit altem Timer

Seit 0.7.28 entscheidet AutoRetainer am Pult selbst, welche Boote abgearbeitet werden. Der manuelle Overlay-Start für fällige Boote bleibt bestehen.

## Pultfreigabe und Anreise

Der Tracker prüft Charakter, FC, Pultstart, Luftschiffe, Inventarschutz und freien Platz. Er öffnet das Pult einmal und lässt AutoRetainer arbeiten. Für Wegsuche und Zielwahl gelten jeweils 250 ms Wartezeit zuzüglich Schonmodus. Die Wegsuche muss abgeschlossen sein und das anvisierte Ziel wird vor dem Öffnen erneut geprüft. Für die Interaktion und die Bestätigung bleibt der normale Abstand aktiv.

Ist die Tür im eigenen Wohnbezirk nicht geladen, kann die Entfernung zum Grundstückseingang aus Lifestream den Teleport bei mehr als 65 Spielmetern erlauben. Im eigenen Garten bleibt der Teleport gesperrt.

## Türsuche

Der Tracker kann zur Eingangsmarkierung des bestätigten Gildengrundstücks gehen, während die Haustür noch lädt. Er prüft die tatsächliche Tür vor der Zielwahl. In der Werkstatt und im Haus berücksichtigt er die Sprache des Clients. Im Eingangsmenü wählt er nur den eindeutigen Werkstatteintrag.

Wenn der Eingang im Haus fehlt oder Mapping the Realm noch keine Navigationsdaten hat, prüft der Tracker nach drei Sekunden einmal, ob Lifestream einen passenden gespeicherten Innenweg hat. Er verwendet nur diesen lokalen Weg und löst dabei keinen Teleport aus. Im Verlauf unter /sauto erscheinen die Schritte der Türsuche. Offene fremde Dialoge werden nicht bestätigt.

## Start vor dem Gildenhaus

Auf dem eigenen FC-Grundstück oder horizontal bis 22 Spielmeter von seiner bestätigten Haustür entfernt startet der normale Auftrag oder Wegtest direkt zu Fuß. Dazu müssen Welt, Wohngebiet, Bezirk, Grundstück und die Position der Haustür erkennbar sein. Bei unklarer Zuordnung erfolgt kein Teleport aus dem Wohngebiet.

Endet Lifestream nach der Anreise vor dem Gildenhaus, kann der Tracker nach zwei Sekunden ohne aktiven Reiseauftrag mit Mapping the Realm weiterlaufen. Die Haustür muss am Eingang des eigenen Grundstücks liegen und die Nachfrage muss zum Hauseintritt passen. Im Haus wird die Zuordnung vor dem Weg zur Werkstatt erneut geprüft. Bei Abbruch gibt es keinen automatischen Neustart.

## Start im Gildenhaus

Beim normalen Start und beim Wegtest prüft der Tracker den Standort des Zielcharakters. Im eigenen Gildenhaus geht er mit Mapping the Realm direkt zum Eingang und wählt die Werkstatt. Kein Teleport und kein erneuter Hauseintritt. Wer schon in der Werkstatt ist, überspringt auch den Eingang. Bei unbekannter Hauszuordnung oder fehlendem Menüeintrag hält der Auftrag an. Bei entfernter Anreise übernimmt zunächst Lifestream.

Unter **/sauto → Verlauf** stehen die Gründe für Abbrüche am Pult und während der Reise. Eine belegte Gilde wird nicht automatisch neu gestartet.

## Pultdiagnose

Ohne Menü oder AutoRetainer-Aktivität endet die Überwachung nach 15 Sekunden. Bleibt nach dem Menü die Aktivität 30 Sekunden lang aus, stoppt der Tracker ohne Einlagerung. Es gibt keinen zweiten Klick.

## Wegtest

1. In AutoRetainer MultiMode und automatisches Entsenden beim Öffnen des Werkstattpults (SubsAutoResend2) ausschalten und während des Tests ausgeschaltet lassen. Andere automatische Menüaktionen vorher deaktivieren.
2. Unter **/sauto → Gilden** die Simulation einschalten. Im Overlay **/sus** bei der gewünschten Gilde **Wegtest starten** drücken. Ein zugeordneter Charakter, Teamfreigabe mit Migration 007, Lifestream und Mapping the Realm werden benötigt. Auch bei 0 bereiten Booten möglich.
3. Der Wegtest wechselt bei Bedarf den Charakter. Er reist wirklich zur Werkstatt (mögliche Gil-Kosten), öffnet die U-Boot-Verwaltung, prüft die Liste und geht zurück. Kein einzelnes Boot wird ausgewählt. Anschließend öffnet er die Gildentruhe und endet. Truhe selbst schließen. Bei unklaren Menüs oder Abbruch offene Fenster selbst schließen. Notstopp mit /sauto stop.
4. Für den normalen Betrieb Simulation ausschalten und die ursprüngliche AutoRetainer-Einstellung bei geschlossenem Pult wiederherstellen. Der Wegtest ändert diese Einstellung nicht.

## Einmal alles simulieren

1. Melde dich außerhalb eines Inhalts an und aktiviere unter **/sauto → Einrichtung** die Schnittstellenprüfung. Warte auf einen gültigen Teamabgleich.
2. Unter **Gilden** die gewünschte FC auswählen und **Simulation** einschalten. **Nur Prüfbericht erstellen (ohne Bewegung)** erzeugt den Modellbericht. Der Filter **Nur bereit** pausiert im Testmodus.
3. Das Ergebnis unter **Gilden** gilt für diesen Klick. Bei geänderten Einstellungen erneut prüfen. Der kopierbare Bericht kann Gilden- und Charakternamen enthalten. Er wird nicht automatisch übertragen.
4. Zum Beenden **Simulation** ausschalten. Das startet keinen Auftrag. Für einen echten Start sind weiterhin ein eigener Klick im Overlay, ein bereites Boot und die normalen Freigaben nötig.

**Ausgelesen** werden verfügbare Pluginstatus, FC-Zuordnung, AutoRetainer-Pläne und Timer. Platz und Hausstatus sind nur für den aktiven Zielcharakter auslesbar. Fehlende Daten werden gekennzeichnet. Die Simulation führt den Modelltest auch ohne bestätigte Charakterzuordnung durch.

**Simuliert** werden Freigabefristen, Charakterwechsel, Hausreise, Weg zur Werkstatt, Stillstand, Abholung, Reparatur eines Beispieldefekts, erneute Entsendung, Einlagerung mit Bestätigung und Notstopp. Die virtuelle Uhr springt zur letzten Rückkehr. Die echte Uhr und die Teamdaten bleiben unverändert. Selbst bei reinen Reiseaufträgen oder deaktivierter Einlagerung prüft der Test alle Schritte. Er verwendet fünf NQ-Stücke je Verkaufsartikel und fünf leere Testfächer. Die Regeln gelten nur für die Kopie. Ein nicht sicher teilbarer Stapel bleibt im Testinventar.

Der Test reserviert keine Gilde, steuert keine Spielfigur, öffnet kein Pult und bewegt keine echten Gegenstände. Er prüft weder die tatsächliche Beute noch die Ausführung durch AutoRetainer, den Hausweg oder freie Truhenplätze und Zugriffsrechte im Spiel. Für den Teamabgleich und unabhängig laufende Plugins gelten die bisherigen Einstellungen.

## Diagnose ab 0.7.9

Öffne **/sm → Diagnose**. Update und Darstellung zeigen Durchschnitt und Spitze je Aufruf im letzten Messfenster von etwa zwei Sekunden. Hintergrundaufträge und die Zeiten externer Plugins werden nicht einzeln erfasst. CPU bezieht sich auf den Spielprozess und alle verfügbaren Kerne. Der Speicherwert beruht auf der letzten .NET-Speicherbereinigung. Fehlende Messwerte heißen „unbekannt“.

Die Lastwarnung erscheint nach drei auffälligen Messfenstern. Als Startwerte gelten 85 % Prozess-CPU, 90 % Speicherlast oder 4 ms für die Summe der beiden mittleren Plugin-Laufzeiten. Im Chat erscheint höchstens eine Warnung in zwei Minuten. Die Warnung ändert den laufenden Auftrag nicht.

Die HTTP-Statistik zählt die tatsächlich gestarteten Teamserveranfragen und eingegangenen Antworten in den letzten 60 Sekunden, nach Sekunden gruppiert. Die Antwortzeit enthält keine künstlichen Wartezeiten. Verbindungsfehler ohne Antwort erhöhen nur die Fehlerzahl. Die Statistik enthält keine internen Aktionen von Drittplugins oder Spielserverpakete.

Die lokale Fehlerliste gruppiert die letzten bis zu 256 Kombinationen aus FC, Zielcharakter und Fehlerart dieser Sitzung. **Anonymisierte Diagnose kopieren** legt JSON in der Zwischenablage ab. Es enthält Version, Zeitpunkt, Messwerte, Wartezeiten und zusammengefasste Fehlerzahlen. Das separate Ereignisprotokoll unter /sauto ist kein Teil dieses Exports.


## Flottenanalyse ab 0.7.8

Öffne **/sm → Flottenanalyse**. Die Rangfolge nutzt den Nettoertrag der zugänglichen abgeschlossenen Abrechnungen im aktuellen Kalendermonat. Die Tages- und Wochenwerte richten sich nach dem lokalen Abschlussdatum. Die Woche beginnt am Montag. Das ist keine Schätzung noch nicht verkaufter Beute.

Pro FC lässt sich der geplante Verbrauch je Bootsfahrt für Treibstoff und Reparaturmaterial eintragen. Grundlage sind bestätigte Vollbestände. Die vier Bauteilwerte stammen aus der lokalen Tracker-Datenbank. Für entfernte Boote bleibt ohne lokale Werte nur das bekannte Teamminimum.

Das lokale Fahrtenbuch vergleicht manuell eingetragene Fahrten gleicher Route über alle zugänglichen Gilden. Trage den Ertrag für jede Route einheitlich ein. Die Auswertung teilt den Gesamtertrag durch die gesamte Fahrtdauer. Die Routen werden nicht aus den Teamabrechnungen abgeleitet. Der Abschlussbericht unter **/sauto** zählt bestätigte Entsendungen und Einlagerungen der letzten Runde auf diesem Gerät.


## Einlagerung ab 0.7.7

Unter **Einlagerung einrichten** wählst du pro FC alle vier Endzeilen. Der letzte Bereich endet bei bisherigen Einstellungen in Zeile 10. Die Zeilen darunter sind bei aktiver Reihensortierung für automatische Einlagerungen gesperrt. Die farbige Vorschau zeigt den Plan der Boxen. Während der Einlagerung zeigt die Truhenvorschau den zuletzt gelesenen Inhalt der geprüften Fächer. Die Maus über einer belegten Zelle zeigt das Item.

**Überlauf** ist standardmäßig aus. Bei vollem Bereich im gelesenen Hauptfach dürfen Artikel mit **Auto** denselben Bereich eines ausdrücklich gewählten weiteren Fachs nutzen. Ein unzugängliches Hauptfach, feste Fächer und **Behalten** erlauben keinen Überlauf.

**Behalten je Qualität** schützt den eingestellten Mindestbestand je Artikel getrennt für NQ und HQ. Zusammen mit **Nur neue Beute** gilt die höhere der beiden geschützten Mengen. Der Rest kann größer sein, wenn ein Stapel nicht sicher teilbar ist. Unter **Bestätigte Einlagerungen** bleiben bis zu 200 bestätigte Bewegungen lokal mit Datum, Charakter, Gilde, Menge und Platz sichtbar. Die Liste wird zum Rundenende gespeichert und kann lokal gelöscht werden.


Öffne im Spiel `/sm` und wähle **Automatisierung**. Der Kurzbefehl `/sauto` führt direkt zur Seite, falls der Befehl frei ist. Die bisherige Bedienung und die Windows-App bleiben unverändert.

## Schutzfunktionen

1. **Simulation** bietet einen Prüfbericht und im Overlay einen separaten Wegtest. Der normale Teamabgleich bleibt aktiv.
2. **Lokaler Doppelstartschutz** lässt pro Plugin nur einen Auftrag zu. Ab 0.7.30 entfällt die gildenweite Reservierung. Nach einem Abbruch gibt es keine Wartefrist der Datenbank. Vor dem Neustart laufende Bewegungen und AutoRetainer prüfen. Starts auf mehreren Rechnern selbst abstimmen. Notstopp und Fehlersperre bleiben aktiv.
3. **Eingriffe** über WASD, Leertaste, Escape oder einen linken oder rechten Klick außerhalb der ImGui-Bedienung stoppen die lokale Runde bei erfasster Eingabe. Die Anzeige muss aktiv sein. Alternative Tasten und Controller werden nicht vollständig erfasst. Nach Prüfung manuell entsperren und neu starten. Laufende AutoRetainer-Aufträge dort stoppen.
4. **Stillstand** beendet die eigene Mapping the Realm-Bewegung in der Werkstatt, wenn sich die Figur acht Sekunden lang weniger als einen halben Spielmeter vom Messpunkt entfernt. Die internen Wege von Lifestream sind davon ausgenommen.
5. **Inventarreserve** verlangt vor Pultöffnung mindestens fünf freie Plätze, einstellbar von 1 bis 140. Der tatsächliche Platzbedarf der Fahrt kann höher sein.
6. **Neustart** nach einer unterbrochenen Runde sperrt neue Aufträge. Erst aktive Zusatzplugins und Bestände kontrollieren, dann manuell freigeben. Wenn der Startvermerk nicht gespeichert werden kann, beginnt keine Fahrt.

## Fehlende Plugins installieren

Öffne **/sm → System → Plugin-Verwaltung**. Submarine Tracker ist das Pflichtplugin aus dem normalen Dalamud-Katalog. Für die Automatisierung werden AutoRetainer, Lifestream und Mapping the Realm angezeigt. Die Installation bestätigst du selbst in Dalamud.

Bei geöffneter Seite prüft die Zentrale alle zwei Sekunden die lokale Plugin-Liste. Das funktioniert auch ohne Teamverbindung und bei ausgeschalteter Schnittstellenprüfung.

- **Nicht installiert** – Über **Schnellinstallation** öffnet sich die Dalamud-Suche mit dem Plugin-Namen. Wähle dort den passenden Eintrag und bestätige die Installation.
- **Kein Treffer bei einem Zusatzplugin** – Wähle **Quelle kopieren & Einstellungen öffnen**. Prüfe die Quelle und füge sie unter „Experimentell“ bei den benutzerdefinierten Plugin-Repositorys mit **+** hinzu. Speichere und öffne die Schnellinstallation erneut. Bereits eingetragene Quellen brauchst du nicht erneut hinzuzufügen.
- **Installiert, aber nicht geladen** – Über **In Dalamud verwalten** lässt sich das Plugin aktivieren oder prüfen. Bei einem Fehler in der Schnittstelle steht ebenfalls die Verwaltung zur Verfügung.
- **Installationsstatus unbekannt** – Über **Jetzt prüfen** die Plugin-Liste neu einlesen. Bei fehlgeschlagener Erkennung erscheint kein Installationsangebot.

Die Quellen folgen den Installationshinweisen von [AutoRetainer](https://github.com/PunishXIV/AutoRetainer#installation), [Lifestream](https://github.com/NightmareXIV/Lifestream#installation) und [Mapping the Realm](https://github.com/PunishXIV/MappingTheRealm#installation). Die Zentrale trägt keine Quelle selbst ein und installiert keine Plugins im Hintergrund.

## Was die Zentrale prüft

Aktiviere **Schnittstellen prüfen**. Bei geöffneter Zentrale wird der Zustand alle zwei Sekunden abgefragt. **Jetzt prüfen** fordert eine neue Abfrage im nächsten Framework-Update an. Ohne laufenden Auftrag und bei geschlossener Seite oder ausgeschalteter Option gibt es keine automatischen Abfragen der drei Zusatzplugins.

| Plugin | Abfrage | Möglicher Grund für eine Sperre |
| --- | --- | --- |
| AutoRetainer | Registrierte Charaktere, Beschäftigung, MultiMode | Aktiver Charakter unbekannt oder laufender Auftrag |
| Lifestream | Reiseaktivität | Reise läuft |
| Mapping the Realm | Bodendaten im aktuellen Gebiet, laufende Route, Bewegung und Wegsuche | Daten fehlen oder Bewegung läuft |

Alle drei Erweiterungen sind optional. Ein fehlender oder fehlerhafter Anbieter blockiert die gemeinsame Vorprüfung. Die anderen Anzeigen und der normale Tracker bleiben nutzbar. Die reine Zustandsprüfung löst keine Spielaktion aus. Für die Werkstattreise sind AutoRetainer und Lifestream erforderlich. Mapping the Realm ist optional. Wenn es geladen ist, darf keine andere Wegsuche oder Bewegung laufen.

## Lokale Zuordnung

1. Melde dich auf dem Charakter der gewünschten FC an. Registriere ihn in AutoRetainer und synchronisiere dein Team mit aktiven FC-Rechten.
2. Prüfe den angezeigten Charakternamen und die aktive FC. Wähle **Diesen Charakter zuordnen**. Eine vorhandene Zuordnung muss vor einem Wechsel über **Lokale Zuordnung lösen** entfernt werden.
3. Sobald die Prüfung bestanden ist, zeigt die Zentrale dies an. Die Zusammenfassung nennt andernfalls den nächsten offenen Punkt. Der Prüfverlauf enthält höchstens acht Einträge und wird beim Verlassen der Seite verworfen.

Die Konfiguration speichert pro FC eine lokale Charakter-ID und die Einstellung für die Prüfung. Keine Charakterlisten oder Zuordnungen gehen an Supabase. Das Ausschalten löscht die Zuordnungen nicht. Die Zuordnung ersetzt keine Rechteprüfung im Spiel.

## Zur Werkstatt reisen

1. Stelle sicher, dass der Zielcharakter in AutoRetainer registriert ist und die lokale FC-Zuordnung stimmt. Schalte MultiMode aus und beende laufende Reisen. Der Charakter benötigt Werkstattzugang, einen erreichbaren FC-Hausätheryten und ausreichend Gil. Verwende die Heimatwelt.
2. Richte in Lifestream beim **FC-Haus** den Weg vom Ätheryten zum Eingang ein. Bei Hindernissen im Haus hinterlege zusätzlich den Weg zum Werkstatteingang. Prüfe den Weg vor dem ersten Einsatz mit `/li workshop` auf dem Zielcharakter. Ohne funktionierenden Hauseingangspfad kann die Reise bereits nach dem Teleport enden.
3. Unter `/sauto` die Schnittstellenprüfung aktivieren und für die FC **Nur zur Werkstatt** einstellen. Öffne das Overlay mit `/sus` und drücke **Start • Zur Werkstatt** direkt bei der gewünschten FC. Der Auftrag kann den Charakter wechseln und der Teleport Gil kosten.
4. AutoRetainer liefert Name und Heimatwelt zur gespeicherten Charakter-ID. Lifestream übernimmt den Charakterwechsel. Nach der Anmeldung werden Charakter-ID, FC und Teamstand erneut geprüft. Erst danach erhält Lifestream den Auftrag `workshop` für Teleport, Hauseingang und Werkstatt. Die reine Reise endet im Werkstattgebiet.

## U-Boote abholen, reparieren und entsenden

Wähle unter **Gilden → Overlay-Auftrag** die Option **Abholen ohne Einlagerung**. Klicke im Overlay der gewünschten FC auf **Start • Abholen + entsenden**. Die Fahrt umfasst bei Bedarf den Charakterwechsel. Prüfe vorab die Einstellungen auf dem Zielcharakter.

1. Aktiviere in AutoRetainer die gewünschten U-Boote und das erneute Entsenden beim Öffnen des Werkstattpults (`SubsAutoResend2`). Für dieselbe Route wähle **Redeploy**. Auch Level-, Freischalt- und Routenpläne werden übernommen. Halte beim Öffnen keine Taste zum Unterdrücken oder reinen Abholen gedrückt.
2. Deaktiviere Luftschiffe, automatische Neuregistrierung und Verkauf nach Reisen. Verwende einen Inventarplan ohne Wegwerfliste. Prüfe auch Einstellungen für Teilewechsel. Das Plugin ändert deine AutoRetainer-Konfiguration nicht.
3. Sorge für FC-Berechtigungen, genügend freien Inventarplatz, Treibstoff und Reparaturmaterial. Die Zahl der benötigten Plätze und Materialien hängt von der Reise ab. AutoRetainer repariert Teile mit Haltbarkeit null vor dem erneuten Entsenden. Eine separate Bestätigung der Reparatur liefert die Schnittstelle nicht.
4. Bei mehr als 3,5 Einheiten Abstand zum Pult braucht der Auftrag Mapping the Realm. Für den Weg und die Prüfung am Pult stehen zusammen 45 Sekunden zur Verfügung. Ohne Mapping the Realm kannst du selbst ans Pult gehen und dort den Auftrag starten.
5. Die Auswahl der U-Boote, Reparaturen und Entsendungen richten sich nach den Einstellungen in AutoRetainer. Der Tracker prüft am Pult keine einzelnen Namen, Pläne oder Timer.

**Das Pult wird einmal geöffnet.** Nach erkannter AutoRetainer-Aktivität wartet der Tracker bis zu fünf Minuten auf das Ende. AutoRetainer, Menüs, Charakter und Inventar müssen fünf Sekunden durchgehend frei sein. Jede neue Aktivität setzt diese Wartezeit zurück. Danach folgt bei erteilter Freigabe die Einlagerung. Der Verlauf zählt beendete AutoRetainer-Abläufe. Der Leerlauf bestätigt keine einzelne Entsendung. Ergebnisse in AutoRetainer prüfen.

## Verkaufsgegenstände einlagern

Öffnet sich beim Verschieben ein Mengendialog, prüft das Plugin die Zuordnung zur Truhe, das aktive Fach, die Bestände und die geplante Menge. Die Bestätigung erfolgt höchstens einmal. Erst wenn beide Bestände die Verschiebung stabil bestätigen, wird weiter eingelagert. Bei einer Sperre zuerst Inventar und Zielfach prüfen. Den alten Dialog abbrechen, bevor du die Sperre manuell freigibst.

1. Aktiviere unter **Gilden** die Freigabe für die gewünschte FC und prüfe unter **Einlagerung einrichten** jede Zuordnung. Die Einstellungen werden lokal pro FC gespeichert. Andere Mitglieder übernehmen sie nicht.
2. **Auto** sucht in den zugänglichen Fächern zuerst gleichartige Stapel und dann freie Plätze. **Fach 1** bis **Fach 5** binden das Item an genau ein Fach. **Behalten** schließt das Item aus. HQ und NQ bleiben getrennt. Bei Platzmangel in einem festen Fach bleibt der Rest im Inventar.
3. Schalte in der FC die Einlagerung frei und wähle den ersten Overlay-Auftrag **Abholen und einlagern**. Im Overlay drückst du **Start • Abholen + einlagern**. Dieser Auftrag schließt Reparatur und erneutes Entsenden ein.
4. Prüfe den Abschlussbericht. Für jede weitere FC ist ein eigener Klick im Overlay erforderlich.

**Nur neue Beute** ist je FC zuschaltbar. Vor dem Öffnen des Pults und nach Abschluss der Pultaktionen vergleicht der Tracker die Mengen pro Artikel und Qualität. Er überträgt höchstens den Zuwachs. Bei 20 vorhandenen und 5 neuen Stücken in einem gemeinsamen Stapel mit 25 bleibt der Stapel liegen. Bei sinkendem Bestand bricht die Runde ab. Andere Zugänge im selben Zeitraum lassen sich nicht von Reisebeute unterscheiden. Währenddessen keine anderen Inventaraktionen ausführen.

**Ohne die Option wird auch vorher vorhandene Beute übertragen.** Es gilt der vollständige Bestand in den vier normalen Inventartaschen des jeweils eingeloggten Zielcharakters. Maßgeblich sind die acht Verkaufsartikel im Preiskatalog mit den IDs 22500 bis 22507. Die Herkunft lässt sich dabei nicht unterscheiden. Treibstoff, Reparaturmaterial, alle anderen Items, Gil, Kristalle, Satteltaschen und Gehilfen bleiben unangetastet.

Nach bestätigter Entsendung wartet das Plugin auf das Ende der Pultaktionen. Gibt es nichts einzulagern, ist dieser Auftrag erledigt. Sonst sucht es die Gildentruhe in der Werkstatt und verwendet bei Bedarf Mapping the Realm. Ohne erreichbare Werkstatttruhe stoppt der Auftrag. Die Figur benötigt die entsprechenden Einlagerungsrechte. Die Spieloberfläche bestimmt die zugänglichen Fächer und das Spiel entscheidet über die Berechtigung zum Verschieben.

Während des Vorgangs keine Items bewegen oder Fächer wechseln. Jede Bewegung geht aus dem Inventar in die Truhe. Die nächste Bewegung wartet auf zwei übereinstimmende Prüfungen von Quelle und Ziel im Abstand von mindestens 450 Millisekunden. Vor dem Schließen werden Inventar und zuletzt verwendetes Zielfach erneut geprüft. Bei einer Rücknahme stoppt die Runde ohne automatischen Wiederholungsversuch. **Einlagerungsprotokoll** zeigt die letzten 50 lokalen Meldungen dieser Pluginsitzung. Bei einem Fehler prüfe beide Bestände im Spiel. Bereits abgeschlossene Transfers bleiben bestehen. Die bestehende Lagererfassung läuft weiter und ihre Bestätigungsregeln bleiben aktiv. Eine lokale Transferbestätigung gilt nicht als vollständiger Lagerabgleich oder Auszahlung.

### Nach Schmuckart in Reihen sortieren

Öffne unter `/sauto` die **Einlagerung einrichten** der gewünschten FC. Aktiviere **Nach Schmuckart in Reihen sortieren**. Ohne diese Option bleibt die bisherige Platzwahl aktiv.

- **Eine Box** – Wähle die erste Box und lasse die zweite auf **Gemeinsam**. In jedem Bereich steht Silber oben und Gold unten. Bei ungerader Zeilenzahl erhält Silber eine Zeile mehr. Bei nur einer Zeile bleibt Gold im Inventar. Vorhandene Stapel außerhalb der zugewiesenen Zeilen werden weder verschoben noch aufgefüllt.
- **Zwei Boxen** – Wähle ein zweites Fach. Bei **Auto** kommt die gewöhnliche Variante in die erste Box und die teurere in die zweite. Beide verwenden dieselben Zeilen.
- **Ausnahmen** – **Behalten** gilt weiterhin. Ein fest gewähltes Fach muss zur Auswahl gehören. Andernfalls ist der Start für diese FC gesperrt. Ändere das betroffene Item auf **Auto** oder eines der ausgewählten Fächer.

| Schmuckart | Startzeile | Reserve | Plätze je Box |
|---|---:|---|---:|
| Halsketten | 1 | 2 | 10 |
| Ringe | 3 | 4 | 10 |
| Armreife | 5 | 6 und 7 | 15 |
| Ohrringe | 8 | 9 und 10 | 15 |

**Letzte Zeile freihalten** setzt die Endzeilen auf 2 / 4 / 7 / 9. Die Reihenfolge und Fachwahl bleiben erhalten. Bei der Standardreihenfolge ergibt sich im gemeinsamen Fach folgende Belegung.

| Schmuckart | Silber | Gold |
|---|---|---|
| Halsketten | 1 | 2 |
| Ringe | 3 | 4 |
| Armreife | 5–6 | 7 |
| Ohrringe | 8 | 9 |

Zeile 10 bleibt für manuelle Verwendung reserviert, auch im Überlauf. Der vierte Regler lässt sich bis Zeile 4 absenken. Frühere Grenzen rücken bei Bedarf mit, sodass für jede Schmuckart mindestens eine Zeile bleibt. Die Reservierung gilt bei eingeschalteter Reihensortierung. Abrechnungsfächer und Materialzählung bleiben unverändert.

Mit **Hoch** verschiebst du eine Schmuckart in den vorherigen Bereich. **Standardreihenfolge** stellt die Tabelle wieder her. Die Reihenfolge gilt für beide Boxen der jeweiligen FC.

Das Plugin füllt passende Stapel innerhalb des Bereichs zuerst auf. Anschließend nutzt es freie Plätze von links nach rechts und dann die nächste Zeile. Nach fünf vollen Armreifstapeln in Zeile 5 füllt es beispielsweise den angebrochenen Stapel in Zeile 6. Sind alle Plätze im Bereich belegt, bleibt der Rest im Inventar. Das Plugin verschiebt keine vorhandenen Truhenbestände. Die Anzeige und das Protokoll nennen Fach, Zeile und Spalte. Die Zuordnung setzt die Standardansicht mit fünf Spalten ohne zusätzliche Anzeigesortierung voraus.

## Sicherheitssteuerung und Diagnose

**Notstopp** im Statusfenster oder `/sauto stop` beendet die lokale Steuerung und sperrt weitere Starts. Der Befehl funktioniert auch ohne laufenden Auftrag, sofern er registriert ist. Die Sperre wird in der lokalen Konfiguration gespeichert. Bei Schreibfehlern zeigt das Plugin einen Hinweis. Öffne `/sauto`, kontrolliere Bewegung, AutoRetainer und offene Transfers und wähle **Geprüft • manuell entsperren**. Dadurch startet kein Auftrag. Der normale Stopp eines einzelnen Auftrags bleibt möglich.

**Bereits übermittelte Aktionen können noch abgeschlossen werden.** Einen eigenen laufenden Reiseauftrag versucht das Plugin über Lifestream zu stoppen. Die eigene Wegsuche oder Bewegung wird zum Abbruch aufgefordert. Bereits begonnene Pultaktionen müssen in AutoRetainer selbst beendet werden. Bei unklarer Übertragung zuerst beide Bestände im Spiel prüfen.

Unter **/sauto → Sicherheit** kannst du die Werte vor dem Start anpassen. Sie gelten für den einzelnen FC-Auftrag.

| Einstellung | Standard | Verhalten |
|---|---|---|
| Mindestabstand | 2 Sekunden | Im Schonmodus 250 bis 10.000 ms, sonst 2 bis 10 Sekunden nach Bewegungsstart und Spielinteraktionen. Nach Wegsuche und Zielwahl gelten 250 ms. Die Zuschläge des Schonmodus kommen jeweils hinzu. Keine nachgeholten Aktionen nach einer Pause. |
| Aktionslimit | 300 | 1 bis 300. Die nächste Aktion über dem Limit sperrt die Steuerung. |
| Gesamtdauer | 30 Minuten | Eine längere Runde wird gesperrt. Die kürzeren Zeitlimits der einzelnen Schritte gelten weiter. |
| Fehlerfolge | 3 | Jeder Fehler beendet die Runde. Drei fehlgeschlagene Runden in Folge sperren weitere Starts. Eine erfolgreiche Runde setzt den Zähler zurück. |
| Unbestätigte Verschiebung | Sofortige Sperre | Auch beim normalen Stopp mit offenem Transfer. Kein erneutes Senden. |

Gezählt werden Charakterwechsel, Werkstattreise, Wegsuche, Bewegungsstart, Zielwahl, Öffnen von Pult und Truhe, Fachwechsel, Einlagern und Schließen der Truhe. Auch abgelehnte Versuche nach einer Freigabe zählen. Abbruchbefehle müssen nicht auf die Mindestpause warten. Lokale Zustandsabfragen, der Teamabgleich und die internen Aktionen anderer Plugins haben eigene Abläufe. Der Zähler misst keine Netzwerkpakete und bietet keinen Schutz vor Kontosanktionen.

Ein fehlgeschlagener Teamabgleich beendet die Runde. Bei einem überfälligen Abgleich wartet die Steuerung mit neuen Aktionen und bricht zehn Sekunden nach Fälligkeit ab. Vor Pult und Truhe sowie bei Truhenaktionen wartet sie auf freie Inventarvorgänge. Ein unerwarteter Wechsel des bestätigten Fachs oder Änderungen an anderen Inventarplätzen während der Einlagerung beenden den Auftrag. Spieleingaben werden nicht allgemein überwacht.

Das Diagnoseprotokoll hält bis zu 100 Einträge mit Uhrzeit, Rundennummer, Aktionszähler und Ereignis im Arbeitsspeicher. **Diagnose kopieren** schreibt es in die Zwischenablage. **Protokoll leeren** löscht die Einträge ohne die Sperre oder die Zähler aufzuheben. Keine automatische Übermittlung und kein Speichern dieses Protokolls auf der Festplatte. Das separate Einlagerungsprotokoll bleibt erhalten.

### Server-Schonmodus

Unter **/sauto → Sicherheit** bei aktivem Schonmodus den **Mindestabstand (ms)** wählen. Der alte Sekundenwert gilt bis zur ersten Änderung. Danach bleiben beide Einstellungen getrennt. 250 ms plus 100 ms ergeben mindestens 350 ms. Menüs, Bestätigungen, Ladevorgänge und langsame Antworten können die Wartezeit verlängern.

Unter **/sauto → Sicherheit** ist der Modus standardmäßig mit **100 ms** aktiv. Stelle vor dem Start einen festen Zuschlag von **30 bis 400 ms** ein. Die Einstellung gilt ab der nächsten Automatisierungsrunde und ab dem nächsten Teamabgleich. Der Notstopp bleibt sofort verfügbar.

- **Spielaktionen** warten vor der ersten Aktion und zusätzlich zum Mindestabstand zwischen Aktionen. Bestätigen Inventar und Truhe eine Verschiebung erst nach mehr als 1.500 ms, erhöht sich die Pause. Die Messung umfasst auch die lokale Verarbeitung. Sie ist kein Netzwerk-Ping.
- **Teamserver** erhält vor jeder HTTP-Anfrage eine eigene Pause. Bei mehr als 750 ms Antwortzeit erhöht sich der Zuschlag. Bei Netzwerkfehlern, Zeitüberschreitungen, HTTP 429 und 5xx verdoppelt er sich auf mindestens 500 ms.
- **Dynamischer Zuschlag** je Bereich bis 2.000 ms zusätzlich zum festen Wert. Er steigt bei langsamen Antworten auf mindestens die Hälfte der Schwellenüberschreitung und halbiert sich bei zügigen Bestätigungen. Eine bereits eingeplante Pause bleibt erhalten. Die Diagnose zeigt beide Werte getrennt.
- **HTTP 429 und 503** unterbrechen den automatischen Abgleich gemäß `Retry-After`, im Schonmodus ohne positive Vorgabe für zehn Sekunden. Eine vorgegebene Pause bleibt auch bei abgeschaltetem Modus wirksam. Manuelle Anfragen werden während der Sperre abgewiesen. Vor dem erneuten Senden einer Änderung den Stand kontrollieren.

Die Wartezeiten sind Mindestwerte. Spielzustand und Aktualisierungsintervalle können sie verlängern. Der Modus steuert nur Aufrufe des Trackers. Interne Abläufe von AutoRetainer, Lifestream und Mapping the Realm bleiben unverändert. Eine gesperrte Automatisierung stoppt den unabhängigen Teamabgleich nicht.

### Stopp und Fehlerfälle

Auf dem Weg zum Pult stoppt `/sauto stop` die Wegsuche oder die eigene Bewegung. **Während der Pultaktionen beendet der Befehl die Überwachung und verwirft die Folgeschritte. Stoppe laufende Aktionen direkt in AutoRetainer.** Dessen globale Abbruchfunktion würde auch andere Aufgaben abbrechen.

Bei der Einlagerung stoppt `/sauto stop` weitere Bewegungen und FC-Wechsel. Eine bereits übermittelte Verschiebung kann noch abgeschlossen werden.

Nutze **Reise stoppen** oder `/sauto stop`. Beim Verlassen der Seite bleibt die Reise aktiv und hat ein eigenes Statusfenster. Ein Stopp beendet die Ablaufsteuerung. Bei einem noch laufenden eigenen Auftrag fordert das Plugin Lifestream zum Abbruch auf. Ein bereits ausgelöster Logout oder Teleport kann dennoch abgeschlossen werden. Während der Reise keine weiteren Aufträge an Lifestream senden. Seine Abbruchfunktion wirkt auf die gesamte Warteschlange.

Vor dem Start sind 30 Sekunden für die Prüfung vorgesehen. Für den Wechsel und die Reise gelten jeweils 180 Sekunden, für die Prüfung nach der Anmeldung 45 Sekunden. Ein ohne Ankunft beendeter Weg erhält 12 Sekunden für den Zonenwechsel. Es gibt keinen automatischen Wiederholungsversuch und keine Fortsetzung nach einem Plugin-Neustart. Bei einer falschen FC, entzogenen Rechten, ungeklärtem Ziel oder paralleler Bewegung die Voraussetzungen prüfen und neu starten.

### Testplan

`dotnet run --project tests/TimerTests.csproj -c Release` prüft die Zustandsübergänge mit simulierten Eingaben. Im Spiel gesondert testen, ob der installierte Stand der Zusatzplugins die Daten korrekt übergibt und ob die gewählte Figur das richtige Haus und die Werkstatt erreicht. Je einen Lauf mit und ohne Wechsel, einen manuellen Stopp und einen fehlenden Hauspfad prüfen. Für die Reihensortierung ist keine neue Datenbankmigration nötig.

Für den U-Boot-Auftrag zuerst mit einem aktivierten Boot testen. Prüfe Beute, Reparatur bei einem defekten Teil und neue Rückkehrzeit im Spiel. Danach mit mehreren fälligen Booten, deaktiviertem Pultstart, vollem Inventar und fehlendem Reparaturmaterial prüfen. Eine Teilabholung darf keinen vollständigen Erfolg anzeigen.

Die Tests in `tests/DepositTests.cs` vergleichen Mengen und Ziele für 8.160 Kombinationen aus Artikel, Qualität und Stapelgrößen. Für den Praxistest zunächst nur eine FC und einen Verkaufsartikel mit kleiner Menge freigeben. Vorhandenen Stapel, leeres Fach, volles Fach, fehlende Rechte, manuellen Stopp und die beiden Bestände nach dem Transfer prüfen. Danach bei zwei bereiten FCs nur eine starten. Die zweite muss bis zum nächsten bewussten Klick inaktiv bleiben.
