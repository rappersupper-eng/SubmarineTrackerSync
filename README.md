# Submarine Tracker Sync

**0.7.54 · Navigation** · Für lokale Fußwege [MappingTheRealm](https://github.com/PunishXIV/MappingTheRealm#installation) installieren und mit `/mtr` einrichten. Der Tracker benötigt vnavmesh nicht mehr. [Umstellung und Wegtest](AUTOMATISIERUNG.md#navigation-ab-0754)

**0.7.48 · Werkstattpult** · Ist eine Statusabfrage während der Übergabe an AutoRetainer vorübergehend nicht verfügbar, nennt das Protokoll den Kanal. Das Plugin wartet bis zu zehn Sekunden. Erst nach bestätigter Übernahme und fünf durchgehend freien Sekunden geht es weiter. Bei Zeitüberschreitung endet der Auftrag ohne Einlagerung. Pultklicks und Inventaraktionen werden nicht wiederholt.

**0.7.47 · Gildenbuffs** · Sichtbare Listenzeilen werden auf Kommandoname und Zeitangabe geprüft. Unter **/sm → Diagnose** enthält die Kopierfunktion nun auch die Gildenbuff-Messwerte.

**0.7.46 · Gildenbuffs** · Die Erfassung prüft auch verschachtelte Texte im Kommandofenster. Unter **/sm → Diagnose → Gildenbuffs** bleiben die Messwerte des zuletzt erkannten Fensters nach dem Schließen sichtbar. Die Serverrevision zeigt, ob die Datenbank eine neue Messung erhalten hat.

**0.7.45 · Gildenkommandos** · Auf der Heimatwelt außerhalb von Inhalten die aktiven Kommandos im Gesellschaftsfenster zur Erfassung mindestens zehn Sekunden geöffnet lassen. Nach einem Wechsel der Kommandos erneut öffnen. Die Restzeit stammt aus dem Kommandotimer. Flottenlog 1.0.11 bleibt kompatibel.

**0.7.44 · Flottenlog 1.0.11** · Beim Aktivieren und Ausschalten der Gildenbuffs übermittelt Flottenlog jetzt die Sitzungskennung. · Nach 012 die [Migration 013](Supabase/migrations/013_company_buffs.sql) einspielen. In Flottenlog unter Einstellungen einzelne FCs für das Team aktivieren. Nur die Windows-App zeigt Gildenbuffs und meldet freie Plätze oder Abläufe. [Anleitung](Flottenlog/Anleitung.txt)

**0.7.42 · Einmaleinladungen** · [Migration 011](Supabase/migrations/011_one_time_invites.sql) nach 010 und danach [Migration 012](Supabase/migrations/012_copy_invites.sql) anwenden. Voraussetzung sind aktive FC-Rechte und pgcrypto im Schema extensions. Windows-App 1.0.9 bleibt unverändert.

1. Unter **/sadmin → Einmaleinladungen** Startnamen, Gilden und 1 bis 168 Stunden Gültigkeit wählen. Standard sind 24 Stunden. Ohne Auswahl erfolgt die Aufnahme ohne Gilden. Nur die Leitung kann Offiziere einladen. Offiziere dürfen Mitglieder für ihre eigenen Gilden einladen.
2. Unter **/sadmin → Einmaleinladungen** lädt die Liste beim ersten Öffnen automatisch. Bei jeder offenen Einladung kopiert **Einladung kopieren** nur den STS2-Code. Das geht auch nach einem Neustart. Die Leitung sieht alle Einladungen des Teams, Offiziere ihre eigenen. **Einladungen aktualisieren** lädt den aktuellen Stand. Bei Einladungen aus 0.7.41 erzeugt die erste Kopie einen weiteren Code für denselben Eintrag. Der frühere Code funktioniert bis zur gemeinsamen Einlösung, zum Ablauf oder zum Widerruf weiter.
3. Schicke die Einladung privat. Wer sie zuerst einlöst, erhält den vorbereiteten Zugang. Der Name ist keine Identitätsprüfung. Öffnen des Links zeigt eine Anleitung. In **/sm → Einstellungen → Einladung** den vollständigen Link oder den STS2-Code einfügen und **Einladung einlösen** wählen. Die Aufnahme erfolgt sofort. Mit **Anzeigenamen speichern** lässt sich der Name später ändern.
4. Bereits verbundene Geräte bleiben verbunden. Für Gerätewechsel und klassische Anfragen ist STS1 weiterhin verfügbar. Bei unklarer Antwort erst die Mitgliedschaft und den Einladungsstatus prüfen. Eine eingelöste Einladung bleibt verbraucht.

Das Plugin verwendet nach dem Beitritt die bestehende lokale Teamkonfiguration mit Zugangsdaten. Die Konfigurationsdatei niemals weitergeben. Bei der Einladungsverwaltung werden erledigte Einträge nach 90 Tagen bereinigt.

**0.7.40 und Flottenlog 1.0.9** · [Windows x64](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/latest/download/Flottenlog-1.0.9-Windows-x64.zip)

- Betreiber spielen nach 009 die [Migration 010](Supabase/migrations/010_shared_layout.sql) ein.
- Leitung oder zuständige Offiziere öffnen pro Gilde **/slager → Team-Fachregeln → Lokale Fachregeln prüfen** auf dem PC mit den richtigen Einstellungen. Kontrolliere Boxen, feste Artikel, „Behalten“, Zeilen und Überlauf. Wähle **Für diese Gilde veröffentlichen**. Vor der ersten Veröffentlichung gilt die lokale Auswahl.
- Nach dem nächsten Abgleich gilt die Teamregel für alle zugewiesenen Mitglieder einschließlich neuer Geräte. Die Datenbank bestimmt die Fächer bei Vorschau und Abschluss. Bei gesperrten Zielfächern die Zuordnung anpassen. Historische Abschlüsse und Materialbestände bleiben unabhängig.
- **/sm → Einstellungen → Automatisierung aktivieren** ist standardmäßig aus, auch nach dem Update. Beim Abschalten endet der lokale Lauf. Externe Aufträge gegebenenfalls direkt im jeweiligen Plugin stoppen. Die lokale Einlagerungsfreigabe, Reservemengen und „Nur neue Beute“ werden nicht übertragen.


**0.7.36** · Unter **/sm → System → Plugin-Verwaltung** findest du das Pflichtplugin Submarine Tracker und alle drei Automatisierungsplugins. Die Schnellinstallation funktioniert auch ohne Teamverbindung. [Anleitung](AUTOMATISIERUNG.md#fehlende-plugins-installieren)

**0.7.35 und Flottenlog 1.0.8** · Neues U-Boot-Symbol in Weiß und Türkis in Dalamud und Windows. Für die Desktopverknüpfung in `Installieren.cmd` die entsprechende Frage mit **J** beantworten. [Windows x64](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/download/v0.7.38.122/Flottenlog-1.0.8-Windows-x64.zip)

**0.7.33** · [Einlagerung](AUTOMATISIERUNG.md#nach-schmuckart-in-reihen-sortieren) mit vier Endzeilen pro FC. Im gemeinsamen Fach liegt Silber oben und Gold unten. Die Vorlage „Letzte Zeile freihalten“ setzt 2 / 4 / 7 / 9.

**0.7.32** · Teleportentscheidung anhand des horizontalen Abstands zur FC-Tür. Eigene Mengendialoge bei Einlagerungen werden einmal mit der geplanten Stückzahl bestätigt.

**0.7.31** · Kürzere Pausen nach lokaler Wegsuche und Zielwahl. Im Schonmodus ist der Mindestabstand ab 250 ms einstellbar. Vorhandene Werte bleiben erhalten.

**0.7.30** · Keine serverseitige FC-Reservierung. Der lokale Doppelstartschutz bleibt aktiv. Auf mehreren Rechnern die Aufträge für dieselbe FC abstimmen.

**0.7.29** · Geprüfte lokale Gartenwege über vnavmesh mit seitlichen Zielpunkten bei blockiertem Türvorplatz.

**0.7.28** · Direkte Übergabe am Pult an AutoRetainer ohne Boots- und Timerabgleich. Kürzere Wartezeit nach der Türzielwahl. [Ablauf](AUTOMATISIERUNG.md#pultfreigabe-und-anreise)

**0.7.27** · AutoRetainer-Timer werden bei eindeutigen Namen auch mit abweichender Großschreibung und Randabständen erkannt. Fehlende, mehrdeutige und leere Timer werden vor der Pultfreigabe getrennt gemeldet. Bei fehlender Rückkehrzeit den aktuellen Auftrag am Pult kontrollieren.

**0.7.26 und Flottenlog 1.0.6** · Individuelle Fachverwaltung unter Lager. Vor der Nutzung [Migration 009](Supabase/migrations/009_company_capacity.sql) nach 008 einspielen. [Windows-Anleitung](Flottenlog/Anleitung.txt)

**0.7.25** · Übersicht und Lager verwenden die Loot-Fächer jeder FC. Bei fehlenden Werten zeigt die Übersicht eine gekennzeichnete Teilsumme.

**0.7.24** · Abrechnung nach den Loot-Zielen jeder FC. Benötigt [Migration 008](Supabase/migrations/008_loot_pages.sql).

**Version 0.7.23.102** · [Vorhandene Beute einlagern](AUTOMATISIERUNG.md#vorhandene-beute-einlagern)

**Version 0.7.22.100** · [Fällige Reise mit altem Timer](AUTOMATISIERUNG.md#fällige-reise-mit-altem-timer)

**Version 0.7.21.98** · [Unterwegs trotz altem Timer](AUTOMATISIERUNG.md#unterwegs-trotz-altem-timer)

**Version 0.7.20.95** · [Höhenprüfung](AUTOMATISIERUNG.md#höhenprüfung)

**Version 0.7.19.93** · [Gartenweg](AUTOMATISIERUNG.md#gartenweg)

**Version 0.7.18.91** · [Weg zur Haustür](AUTOMATISIERUNG.md#weg-zur-haustür)

**Version 0.7.17.89** · [Pultfreigabe und Anreise](AUTOMATISIERUNG.md#pultfreigabe-und-anreise)

**Version 0.7.16.87** · [Türsuche und Weg zur Werkstatt](AUTOMATISIERUNG.md#türsuche)

**Version 0.7.15.85** · [Vom Grundstück zur Haustür](AUTOMATISIERUNG.md#start-vor-dem-gildenhaus)

**Version 0.7.14.82** · [Direkt vom Gildenhaus zur Werkstatt](AUTOMATISIERUNG.md#start-im-gildenhaus)

**Version 0.7.13.80** · [Wegtest mit echter Bewegung](AUTOMATISIERUNG.md#wegtest)

**Version 0.7.12.77** · [Einmal alles simulieren](AUTOMATISIERUNG.md#einmal-alles-simulieren) unter **/sauto → Gilden**. Auch mit 0 bereiten Booten verfügbar.

**Version 0.7.11.74** · [Menü und Schnellzugriff](ANLEITUNG.md#menü-und-schnellzugriff) · Der Start bleibt auf eine Gilde pro Klick beschränkt.

**Version 0.7.10.72** · Manueller Start ausschließlich im Overlay (`/sus`) pro FC. Keine automatischen Folgeaufträge.

**Version 0.7.9.69** · [Diagnose](AUTOMATISIERUNG.md#diagnose-ab-079) · [Flottenanalyse](AUTOMATISIERUNG.md#flottenanalyse-ab-078) · [Einlagerung](AUTOMATISIERUNG.md#einlagerung-ab-077) · [Schutzfunktionen und Simulation](AUTOMATISIERUNG.md#schutzfunktionen). Echte Automatisierungsaufträge setzen [Migration 007](Supabase/migrations/007_automation.sql) voraus.

**Version 0.7.5.64** · [Sicherheitssteuerung und Diagnose](AUTOMATISIERUNG.md#sicherheitssteuerung-und-diagnose) mit [Server-Schonmodus](AUTOMATISIERUNG.md#server-schonmodus). Die automatisierten Tests wurden bestanden. Ein Praxistest in FFXIV steht noch aus.

**Version 0.7.4.60** · [Reihensortierung für eine oder zwei Boxen](AUTOMATISIERUNG.md#nach-schmuckart-in-reihen-sortieren) pro FC. Aktiviere die Option für jede gewünschte FC unter **/sauto → Einlagerung einrichten**.

Mit **/sauto** kannst du die [Werkstattreise, U-Boote und Gildentruhe einrichten](AUTOMATISIERUNG.md). Die optionale Einlagerung umfasst standardmäßig auch bereits vorhandene Verkaufsgegenstände. Mit **Nur neue Beute** lässt sie sich pro FC auf den Mengenzuwachs begrenzen.

Mit diesem Dalamud-Plugin behaltet ihr die U-Boote von bis zu **zehn Freien Gesellschaften (FCs) mit je vier Booten** im Blick. Ihr seht, welches Boot als Nächstes zurückkehrt, wer eine Abholung gemeldet hat und welche Materialien knapp werden. Über die Abrechnung könnt ihr den Beutewert auf die Beteiligten aufteilen und Auszahlungen dokumentieren.

[Ausführliche Anleitung](ANLEITUNG.md) · [Datenbank und Updates](BETRIEB.md) · [Releases](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases)

**Stand der Anleitung** · [0.7.4.60](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.7.4.60) · Dalamud API 15 · Originaltracker SubmarineTracker 2.0.6.3

## Installation

1. Öffne im Spiel `/xlsettings` und gehe zu **Experimental → Custom Plugin Repositories**.
2. Füge die folgende Adresse hinzu, aktiviere den Eintrag und speichere die Einstellungen.

   ```text
   https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/latest/download/repo.json
   ```

3. Öffne `/xlplugins`, suche **Submarine Tracker Sync** und installiere das Plugin.
4. Bei einer Neuinstallation öffnet sich die Ersteinrichtung automatisch. Mit `/sm` kannst du sie erneut aufrufen. Fehlt **Submarine Tracker**, wähle **Schnellinstallation** und bestätige in Dalamud. Ist er deaktiviert, nutze **In Dalamud verwalten**. Eine weitere Quelle ist nicht nötig.
5. Sobald der Tracker geladen ist, erscheinen die **Einstellungen**. Trage deinen Anzeigenamen ein und klicke auf **Anzeigenamen speichern**.

## Änderungen in 0.6.1

Die Übersicht berechnet Bestände und Rückkehrzeiten mit weniger Zwischenschritten. Bei aktivierten FC-Rechten entfällt ein zusätzlicher Teamabruf, wenn Lager oder Abrechnung den aktuellen Teamstand liefern. Treffen zwei Erfassungen in derselben Sekunde ein, wartet das Plugin bei bekanntem Zeitstempel auf die nächste Sekunde. Wer Migration 006 bereits eingespielt hat, braucht kein weiteres Datenbankupdate.

## Truhenerfassung ab 0.6.0

Für die neue Erfassung ist [Migration 006](BETRIEB.md#migration) erforderlich. Prüfe nach dem Update einmal alle freigeschalteten Fächer. Wenn du später nur Beute einlagerst, bestätige **keine ungeöffneten Fächer**. Bei einer Teilaufnahme zeigt das Lager den vorherigen Gesamtstand mit Zeitstempel an. [Anleitung zur Erfassung](ANLEITUNG.md#lager)

## Wie geht es weiter?

| Deine Situation | Nächster Schritt |
| --- | --- |
| Du hast eine Einladung | [Team beitreten](ANLEITUNG.md#beitreten) und die FC-Zuweisung abwarten. Du brauchst kein eigenes Supabase-Projekt. |
| Du gründest ein Team | [Datenbank einrichten](BETRIEB.md#neu), dann [Team erstellen und FCs freigeben](ANLEITUNG.md#gruenden). |
| Du verwaltest ein bestehendes Team | [Mitglieder und Rechte prüfen](ANLEITUNG.md#rechte). Für ältere Teams gibt es eine [Umstellungsanleitung](BETRIEB.md#umstellen). |
| Du willst Beute abrechnen | [Truhe erfassen](ANLEITUNG.md#lager), dann [Anteile prüfen und Auszahlung dokumentieren](ANLEITUNG.md#abrechnung). |
| Etwas funktioniert nicht | [Fehlerhilfe nach Symptom](ANLEITUNG.md#hilfe) |

> **Einladungen privat halten.** Die vollständige `STS1`-Einladung enthält den geheimen Teamcode. Teile sie nur direkt mit den vorgesehenen Personen. Veröffentliche weder die Einladung noch deine Plugin-Konfiguration.

## Befehle im Spiel

| Befehl | Funktion |
| --- | --- |
| `/sm` oder `/stsync` | Hauptfenster öffnen |
| `/sauto` | Zusatzplugins prüfen, Charakter zuordnen und Overlay-Auftrag konfigurieren |
| `/sauto stop` | Notstopp mit Startsperre, sofern der Kurzbefehl registriert wurde |
| `/sadmin` | Verwaltung im Hauptfenster öffnen, abhängig von deinen Rechten |
| `/slager` | Lager und Mindestbestände anzeigen |
| `/spay` | Eigene Auszahlungen und verfügbare Abrechnungen öffnen |
| `/sn` | Eigene Teamnotiz in einem separaten Fenster bearbeiten |
| `/sus` oder `/stteam` | Overlay ein- oder ausblenden |

Unter **/sm → Overlay → Beim Spielstart nach dem ersten Sync öffnen** legst du fest, ob das Overlay nach dem ersten vollständigen Abgleich bereits am Startbildschirm erscheint. Die Option ist standardmäßig aktiv. Das Overlay zeigt die nächste Rückkehr direkt in der Titelleiste. Bei aktiver Option **Bei Rückkehr öffnen** prüft es nach dem Einloggen auch neu abholbereite Boote aus deiner Abwesenheit. Während eines Spielinhalts bleibt es verborgen. Unter **Overlay** passt du die Anzeige an. Unter **Benachrichtigungen** wählst du die Hinweise für deinen eigenen Spielchat.

## Was das Plugin automatisch erledigt

Der Abgleich reagiert auf Änderungen im Originaltracker. Andere Teammitglieder sehen den aktualisierten Stand nach ihrem nächsten erfolgreichen Abruf. Die Datenbank des Originaltrackers wird nur gelesen.

Mit den eingerichteten Zusatzplugins kannst du Abholung, Reparatur defekter Teile, Entsendung und Einlagerung im Overlay pro FC starten. Entnahme, Verkauf und Gil-Übergabe erledigt ihr selbst. Bestätigt die Auszahlung erst nach der Übergabe.

Für Version 0.7.4.60 wurden [Build und technische Tests](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50483834179) erfolgreich abgeschlossen. Die Prüfung in FFXIV steht noch aus.
