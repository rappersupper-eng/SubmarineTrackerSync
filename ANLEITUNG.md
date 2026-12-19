# Submarine Tracker Sync im Spiel verwenden

[Zur README und Installation](README.md#installation) · [Datenbank und Updates](BETRIEB.md) · Stand 0.7.4.60

| Erste Einrichtung | Im Alltag | Verwaltung |
| --- | --- | --- |
| [Team beitreten](#beitreten) | [Hauptfenster und Befehle](#menue) | [Rollen und FCs](#rechte) |
| [Team gründen](#gruenden) | [Overlay und Timer](#overlay) | [Gildentruhe und Lager](#lager) |
| [Verbindung prüfen](#sync) | [Notizen und Chat](#chat) | [Abrechnung und Auszahlung](#abrechnung) |
| [Gerät wechseln](#geraet) | [Fehlerhilfe](#hilfe) | [Daten und Zugriff](#daten) |

Eine **FC** ist eine Freie Gesellschaft in FFXIV. Ein **Team** im Plugin kann mehrere FCs koordinieren. Die Zuweisung im Plugin bestimmt, welche FC-Daten du siehst und an welchen künftigen Abrechnungen du beteiligt bist. Deine Berechtigungen im Spiel ändern sich dadurch nicht.

<a id="beitreten"></a>

## Menü und Schnellzugriff

Öffne **/sm**. Unter **Flotte** findest du die Übersicht, U-Boote, Automatisierung und Flottenanalyse. **Gilde** bündelt Lager, Abrechnung, Team und die für dich freigegebene Verwaltung. **System** enthält Overlay, Benachrichtigungen, Einstellungen und Diagnose.

Die Suche in der Seitenleiste findet auch Begriffe wie „Truhe“ oder „Reparatur“. In kleinen Fenstern ersetzt ein kompaktes Menü die Seitenleiste. **Overlay öffnen** zeigt nur die Gilden an. Mit **Nur bereit** blendest du Gilden ohne fällige Boote vorübergehend aus. **Auftrag ändern** wechselt direkt zu den Einstellungen dieser Gilde. Nur **Start** löst einen echten Auftrag aus.

## 1. Mit einer Einladung beitreten

1. [Installiere das Plugin](README.md#installation). Prüfe unter `/xlplugins`, ob **SubmarineTracker** und **Submarine Tracker Sync** aktiviert sind.
2. Öffne `/sm` → **Einstellungen**. Wähle einen für dein Team erkennbaren Anzeigenamen mit 1 bis 32 Zeichen, ohne `#` oder Steuerzeichen. Klicke **Anzeigenamen speichern**. Erst danach erscheinen die Verbindungsoptionen.
3. Kopiere die vollständige Einladung aus der privaten Nachricht der Leitung oder eines Offiziers. Sie beginnt mit `STS1:`. Füge sie mit **Strg+V** in **Einladung** ein und wähle **Team beitreten**.
4. Bei einer offenen Anfrage findest du unter **Team** die Schaltfläche **Geräte-ID kopieren**. Gleiche die ID direkt mit der Person ab, die dich aufnimmt.
5. Die Verwaltung nimmt dich auf und weist dir anschließend die vereinbarten FCs zu. Öffne nach dem nächsten Abruf **Übersicht**. Wenn du bereits Mitglied bist und **Keine FC zugewiesen** siehst, fehlt noch der zweite Schritt.
6. Schalte das Overlay mit `/sus` ein. Falls der Befehl belegt ist, verwende `/stteam`.

**Du wechselst den PC?** Lass die Anfrage offen und folge dem [Gerätewechsel](#geraet). Eine Aufnahme als neues Mitglied würde eine zweite Identität anlegen.

<a id="gruenden"></a>

## 2. Als Leitung ein Team gründen

1. Lass den Datenbankbetreiber das [Supabase-Projekt vorbereiten](BETRIEB.md#neu). Für ein bereits bestehendes Team verwendest du dessen Einladung.
2. Speichere unter `/sm` → **Einstellungen** deinen Anzeigenamen. Klappe **Neues Team erstellen (Teamleitung)** auf.
3. Trage optional einen Teamnamen ein. Er darf maximal 40 Zeichen enthalten. Vermeide `#` und Steuerzeichen.
4. Gib die **Projekt-ID** und den **Publishable Key** ein. Bei der Projektadresse `https://PROJEKTID.supabase.co` gehört nur der Teil `PROJEKTID` ins erste Feld. Der öffentliche Schlüssel beginnt mit `sb_publishable_`.
5. Klicke **Team erstellen**. Neue Teams verwenden direkt die FC-Rechte.
6. Öffne **Team**. Prüfe unten die lokalen FCs aus dem Originaltracker anhand von Kürzel, Welt und Bootsanzahl. Klicke bei der gewünschten FC auf **Freigeben**. Die Anzeige wechselt zu **Geteilt** und du erhältst die erste Zuweisung für diese FC.
7. Klicke auf **Einladung kopieren** und sende sie privat an die vorgesehenen Mitglieder. Bearbeite die Anfragen unter `/sadmin` wie in [Abschnitt 3](#rechte) beschrieben.

Zum späteren Umbenennen öffnest du **Team**, änderst **Teamname** und wählst **Teamnamen speichern**. Ein normaler Abgleich gibt keine zusätzlichen FCs frei.

<a id="rechte"></a>

## 3. Rollen und FC-Zuweisungen

| Aufgabe | Mitglied | Offizier | Leitung |
| --- | --- | --- | --- |
| Boote und Lager sehen, Truhe melden | Zugewiesene FCs | Zugewiesene FCs | Zugewiesene FCs |
| Eigene Notiz und eigene Auszahlungen öffnen | Ja | Ja | Ja |
| Einladung kopieren, Anfragen bearbeiten | Nein | Ja | Ja |
| FC-Zuweisungen ändern | Nein | Nur eigene FCs für andere | Alle, auch eigene |
| Mindestbestände, Kosten, Abschlüsse und Zahlungen verwalten | Nein | Zugewiesene FCs | Zugewiesene FCs |
| Neue FC freigeben, Rollen ändern, Team umbenennen oder löschen | Nein | Nein | Ja |
| Erneute Einlagerung vor Leerstand klären | Nein | Nein | Nur mit FC-Zuweisung |

### Neue Mitglieder freischalten

1. Öffne `/sadmin` und vergleiche Name und angezeigten Teil der Geräte-ID mit der Anfrage. Bei Unklarheit frage direkt bei der Person nach.
2. Wähle **Ohne FC aufnehmen** oder **Ablehnen**. Die Aufnahme allein gibt noch keine Bootsdaten frei.
3. Klappe den Eintrag des Mitglieds auf. Setze bei den vereinbarten FCs das Häkchen. Zum Entziehen entfernst du es wieder.
4. Lass das Mitglied unter **Übersicht** prüfen, ob die richtigen FCs erscheinen.

> **Jede FC-Zuweisung zählt für die Gewinnverteilung.** Prüft die Beteiligten vor jedem Abschluss. Bereits festgeschriebene Anteile bleiben bei späteren Änderungen erhalten.

Die Leitung kann unter dem jeweiligen Mitglied **Zum Offizier ernennen**, **Zum Mitglied machen** oder **Leitung übertragen** wählen. Prüfe vor einer Übergabe die Identität und bestätige bewusst. Die bisherige Leitung wird anschließend Offizier. Bei älteren Teams zuerst die [Umstellung auf FC-Rechte](BETRIEB.md#umstellen) lesen.

<a id="menue"></a>

## 4. Hauptfenster und Befehle

`/sm` öffnet das Hauptfenster. Falls der Befehl bereits belegt ist, nutze `/stsync`. Die Seitenleiste wechselt den Inhalt im selben Fenster. Nur Overlay und Notiz sind eigenständig.

| Seite | Was du dort tun kannst |
| --- | --- |
| **Übersicht** | Klicke auf eine Kennzahl, um zur Detailseite zu springen. **Offene Auszahlungen** zeigt deine offenen Anteile. |
| **U-Boote** | Klappe eine FC auf und vergleiche Level, Zustand, Fortschritt, Rückkehr und Melder. |
| **Lager** · `/slager` | Prüfe Erfassungszeit, Fächer, Beute und Material. |
| **Abrechnung** · `/spay` | Sieh deine Zahlungen ein oder öffne als berechtigte Person eine FC-Abrechnung. |
| **Team** | Lies Mitgliedernotizen, prüfe die letzte Abholung und verwalte als Leitung lokale Freigaben. |
| **Verwaltung** · `/sadmin` | Bearbeite Anfragen, Rollen und FC-Zuweisungen. Ohne Verwaltungsrechte führt der Befehl zur Teamseite. |
| **Overlay** | Wähle Spalten, Größe, Position, Deckkraft und Timerfarben. |
| **Benachrichtigungen** | Schalte einzelne Meldungen für deinen Spielchat ein oder aus. |
| [**Automatisierung**](AUTOMATISIERUNG.md) · `/sauto` | Ordne Charaktere zu und wähle den Auftrag. Starte ihn ausschließlich im Overlay bei der gewünschten FC. `/sauto stop` stoppt und sperrt die lokale Steuerung bis zur manuellen Freigabe. Laufende Pultaktionen direkt in AutoRetainer stoppen. |
| **Einstellungen** | Ändere Anzeigenamen, Akzentfarbe, Abrufintervalle und Verbindung. |

**Flottenstatus sortieren.** Klicke in der Übersicht auf **FC**, **Bereit** oder **Rückkehr**. Ein weiterer Klick kehrt die Reihenfolge um. In breiten Fenstern steht zusätzlich **Status** zur Verfügung. Ein Klick auf eine FC-Zeile öffnet die entsprechende Gruppe unter **U-Boote**.

**Farben ändern.** Wähle unter **Einstellungen → Akzentfarbe** eine Farbe für Symbole, Auswahl und Fortschritt. **Eisblau wiederherstellen** setzt sie zurück. Warnfarben bleiben erhalten.

<a id="overlay"></a>

## 5. Overlay und Timer lesen

Mit `/sus` oder `/stteam` blendest du das Overlay ein oder aus. Die nächste laufende Fahrt steht seit 0.5.1 direkt in der Titelleiste. So bleibt sie auch bei eingeklappten FCs sichtbar.

> Nächste Rückkehr · TOX@Shiva · DancerSuS · 02:31:58

In diesem Beispiel kehrt **DancerSuS** in 2 Stunden, 31 Minuten und 58 Sekunden zurück. Die FC-Zeile **1/4 bereit** bedeutet, dass eines von vier Booten zur Abholung bereitsteht. Die FCs sind nach der nächsten Rückkehr angeordnet. Ohne laufende Fahrt lautet der Fenstertitel **U-Boote**.

| Anzeige | Bedeutung |
| --- | --- |
| `02:31:58` | Verbleibende Zeit. Halte die Maus darüber, um Datum und lokale Uhrzeit der Rückkehr zu sehen. |
| **Fertig** | Der Zeitpunkt ist erreicht und es liegt noch keine passende Abholmeldung vor. |
| **Abgeholt** | Ein Reisebericht bestätigt eine Abholung zu oder nach der gespeicherten Rückkehr. |
| **Im Hafen** | Kein laufender Rückkehrzeitpunkt. Das Boot zählt nicht als abholbereit. |
| **Melder** | Letztes meldendes Mitglied. Der Tooltip zeigt Name und Zeitpunkt der Abholmeldung. |

**Fortschritt.** Der Balken beginnt bei der ersten Beobachtung dieser Rückkehrzeit auf deinem Gerät. Wird eine laufende Fahrt erst zur Hälfte entdeckt, startet der Balken trotzdem bei null. Der Countdown nutzt den Rückkehrzeitpunkt des Originaltrackers. Daher können zwei PCs unterschiedliche Balken bei gleicher Restzeit zeigen.

**Zustand** zeigt die aktuelle Haltbarkeit des schwächsten Bauteils. Rumpf, Heck, Bug und Brücke liefern jeweils 0 bis 30.000 Punkte. Das Minimum geteilt durch 300 ergibt Prozent. Bei 12.000 Punkten sind das 40 %. Der Wert berücksichtigt keinen zukünftigen Streckenverschleiß. Fehlt eine Messung, bleibt der letzte gültige Teamwert erhalten. Ohne gültigen Wert erscheint „unbekannt“. Beim Verbinden überschreibt ein vorhandener lokaler Wert keinen vorhandenen Teamwert. Änderungen werden nach dem nächsten Abgleich sichtbar. Bis einschließlich 20 % hebt die Tabelle den Zustand farblich hervor.

### Anzeige anpassen

1. Öffne `/sm` → **Overlay**. Löse **Anpinnen**, verschiebe das Fenster an der Titelleiste und ziehe am Rand, um die Größe zu ändern. Aktiviere **Anpinnen** anschließend wieder.
2. Stelle **Schriftgröße**, **Hintergrunddeckkraft** und die Farben **Zurück** und **Unterwegs** ein.
3. Wähle **Bootsname**, **Level**, **Haltbarkeit**, **Fortschritt**, **Rückkehrzeit** und **Letzter Abholer** einzeln. Bootsname und Rückkehrzeit beeinflussen auch die Titelleiste. Für ein schmales Overlay reichen etwa Bootsname, Haltbarkeit und Rückkehrzeit. **Teamnotizen** ist separat schaltbar.
4. Bei einem verschobenen Fenster wähle **Position und Größe zurücksetzen**.

**Beim Spielstart nach dem ersten Sync öffnen** ist unter **/sm → Overlay** standardmäßig aktiviert. Nach dem ersten vollständigen Teamabgleich öffnet sich das Overlay einmal pro Plugin-Start, auch ohne abholbereite Boote. Sind Originaltracker und Teamverbindung schon am Startbildschirm verfügbar, erscheint es dort vor dem Charakter-Login. Andernfalls wartet es auf den ersten erfolgreichen Abgleich außerhalb eines Spielinhalts. Wenn du es schließt, öffnen spätere Abrufe und der Login es für dieselben bereits angezeigten Boote nicht erneut. Die Einstellung wird lokal gespeichert.

**Start im Overlay** gilt für genau eine FC. Klicke bei der gewünschten Gilde auf **Start**. Das Öffnen des Overlays allein löst keine Spielaktion aus.

**Bei Rückkehr öffnen** ist davon unabhängig und standardmäßig aktiv. Ein bekannter Timer, der während der Sitzung abläuft, öffnet das Overlay. Nach dem Einloggen prüft das Plugin beim ersten vollständigen Teamabgleich, ob während deiner Abwesenheit Boote zurückgekehrt sind. Es öffnet das Overlay einmal für alle neu abholbereiten Boote. Bereits abgeholte Boote und Boote im Hafen zählen nicht. Nach manuellem Schließen öffnen dieselben Rückkehrer das Overlay auch bei einem erneuten Login nicht noch einmal. Beim ersten Start nach dem Update können bereits abholbereite Boote einmalig erscheinen. In Spielinhalten bleibt das Overlay verborgen. Danach gilt wieder die bisherige Sichtbarkeit.

<a id="sync"></a>

## 6. Synchronisierung und Abholungen

Sobald der Originaltracker in seine lokale Datenbank oder deren Änderungsprotokoll schreibt, bündelt das Plugin die Änderungen für 200 Millisekunden. Dann startet es den Abgleich. Diese Zeit beschreibt den Start auf deinem PC. Wie schnell der neue Stand beim Team erscheint, hängt zusätzlich von der Verbindung und dem Abruf auf den anderen Geräten ab. Läuft bereits ein Abgleich, folgt der nächste danach. Bei Verbindungsfehlern gilt die eingestellte Wartezeit. Der regelmäßige Abruf läuft weiter, auch wenn keine lokale Änderung erkannt wird.

Unter `/sm` liest **Synchronisieren** die lokalen Tracker-Daten und den aktuellen Teamstand. Für bereits geteilte FCs bleibt pro Boot-ID der spätere Rückkehrzeitpunkt und der höhere Rang erhalten. Geänderte Werte gehen ans Team. Anschließend wird der Teamstand neu geladen. Dabei wird keine weitere FC freigegeben. Bei vier belegten Plätzen bleiben die Teamboote erhalten. Das Original bleibt schreibgeschützt.

Die gleiche Regel gilt beim Start, bei automatischen Abrufen und beim Abholen. Ein Rückkehrzeitpunkt von 0 oder eine kürzere Fahrt setzt den bisherigen Zeitpunkt nicht zurück. Liegt eine Abholmeldung zur letzten Rückkehr vor, zeigen beide Ansichten „Abgeholt“. Eine spätere Rückkehrzeit hat wieder Vorrang. Abholmeldungen werden unabhängig davon gespeichert.

**Wer hat abgeholt?** Ein neuer lokaler Reisebericht aus der Tabelle `loot` löst die Meldung aus. Je Boot wird die letzte Meldung mit Mitglied und Zeitpunkt gespeichert. Der Reisebericht selbst wird nicht als Beuteliste übertragen. Fehlt der Bericht, bleibt die Zuordnung offen. Gleichzeitige Beobachter oder importierte Daten können den angezeigten Melder beeinflussen.

### Verbindung prüfen

Grün bedeutet, dass der letzte vollständige Abgleich innerhalb deines Abrufintervalls liegt. Gelb erscheint bei Überschreitung oder nach dem ersten Fehler. Rot erscheint nach drei fehlgeschlagenen Versuchen in Folge. Die Zeit bezieht sich immer auf den letzten Erfolg. Ohne ersten Erfolg steht dort „Noch kein Abgleich“. Bekannte Timer laufen während einer Verbindungsstörung weiter. Die Wiederholungen laufen bis zum Erfolg im eingestellten Fehlerintervall. Die tatsächliche Dauer eines Versuchs kommt jeweils hinzu.

Unter **/sm → Einstellungen → Sync-Intervalle** kannst du den regulären Abruf und die Wartezeit nach einem Fehler separat von 5 bis 600 Sekunden einstellen. Mit **Intervalle speichern** gelten die Werte auf diesem PC auch nach einem Neustart. **Standardwerte** stellt 15 Sekunden für den Abruf und 30 Sekunden für die Wiederholung ein. Anschließend speichern.

Die Wartezeit zählt ab Ende des letzten Versuchs. Kürzere Intervalle erhöhen die Zahl der Supabase-Anfragen. Die Timer im Overlay laufen unabhängig davon weiter. Bei einem fehlgeschlagenen ersten Beitritt bitte die Einladung prüfen und erneut beitreten.

Bei gleichzeitigen Änderungen wird der aktuelle Teamstand erneut verglichen. Nach drei Konflikten folgt der nächste Versuch beim nächsten Abruf.

**Test mit zwei PCs.** Prüft, dass beide Mitglieder dieselbe FC sehen. Holt ein Boot ab und beobachtet zuerst den Originaltracker. Sobald dort der neue Bericht vorliegt, sollte das Plugin des abholenden PCs automatisch abgleichen. Prüft auf dem zweiten PC nach bis zu zwei regulären Abrufintervallen dieselbe FC und dasselbe Boot. Wurde es schon wieder losgeschickt, kann dort bereits der neue Countdown stehen.

<a id="chat"></a>

## 7. Teamnotizen und Chatmeldungen

Öffne `/sn` oder **Team → Mitglieder → Meine Notiz bearbeiten**. Schreibe zum Beispiel „Heute ab 20 Uhr übernehme ich die Abholungen“ und klicke **Speichern**. Zeilenumbrüche und Tabulatoren werden zu Leerzeichen. Der Zähler zeigt das Limit von 100 Zeichen. Über **Löschen** entfernst du deine Notiz.

Alle Teammitglieder können die Notiz nach dem nächsten Abruf lesen. Im Overlay steht die eigene Notiz zuerst. Du kannst nur deine eigene Notiz ändern. Trage keine Zugangsdaten ein.

Unter **Benachrichtigungen** legst du fest, welche Hinweise in deinem lokalen Spielchat erscheinen.

| Option | Standard | Auslöser |
| --- | --- | --- |
| Rückkehr | Aus | Ein bekannter Timer läuft ab und die FC-Freigabe wird geprüft. |
| Abholung durch andere | Aus | Ein anderes Mitglied meldet eine Abholung. |
| Neue oder geänderte Notizen anderer | Aus | Ein anderes Mitglied speichert eine neue oder bearbeitete Notiz. |
| Material unter Mindestbestand | Ein | Eine bestätigte Erfassung unterschreitet eine aktive Grenze. |

Der erste erfolgreiche Abruf nach Verbindung oder Ausfall setzt den Vergleichsstand. Alte Ereignisse werden dadurch nicht erneut gemeldet. **Start im Overlay** gilt für genau eine FC. Klicke bei der gewünschten Gilde auf **Start**. Das Öffnen des Overlays allein löst keine Spielaktion aus.

**Bei Rückkehr öffnen** steuert das Overlay unabhängig vom Chat.

<a id="lager"></a>

## 8. Gildentruhe erfassen und Material überwachen

**Voraussetzung.** Das Team benötigt aktive FC-Rechte. Bei älteren Teams prüft die Leitung unter `/sadmin` zuerst die Zuweisungen und bestätigt die Umstellung. Nur zugewiesene Mitglieder synchronisieren die jeweilige Truhe. Die Leitung und Offiziere können Mindestbestände nur für ihre eigenen FCs ändern.

1. Öffne die Gildentruhe und `/slager`. Die Truhe umfasst fünf Gegenstandsfächer mit je 50 Plätzen. Gil und Kristalle werden nicht gelesen. Das Plugin bewegt keine Gegenstände.
2. **Nur Beute einlagern.** Öffne das Beutefach und lasse es nach der letzten Änderung mindestens 1,6 Sekunden ausgewählt. Ab 0.7.6 zählen nur während dieses Besuchs sichtbar ausgewählte und stabil gelesene Fächer. Warte auf die Bestätigung, bevor du wechselst. Bei aktivierter Automatik übernimmt das Plugin stabile Fächer, in denen Beute, Treibstoff oder Reparaturmaterial erkannt wurden. Ein Fach ohne diese Gegenstände bleibt ungeprüft. Bestätige ein ungeöffnetes Fach niemals als leer.
3. **Vollständig erfassen.** Öffne jedes Fach im Spiel und vergleiche es mit der Vorschau. Klicke erst nach dem Laden auf **Fach … geprüft – bestätigen**, wenn die angezeigte Menge stimmt. Das gilt auch für Fächer mit ausschließlich anderen Gegenständen. Für eine manuelle Prüfung aller Fächer deaktiviere die Automatik vor dem Öffnen. Warte auf **5/5** und prüfe den Zeitpunkt beim FC-Eintrag, bevor du die Truhe schließt. Bei geänderten Mengen ist die manuelle Bestätigung für das betroffene Fach erneut erforderlich.

**Fachverwaltung pro FC** (Migration 009). Im Lager wählen Leitung und Offiziere die Anzahl der freigeschalteten Fächer für das gesamte Team. „Automatisch“ verwendet den FC-Rang aus einer bestätigten Truhenerfassung der Leitung oder eines Offiziers. Bis zur ersten Erkennung gelten vorsorglich fünf Fächer. Rang 1–2 ergibt ein Fach, ab 3 sind es drei, ab 10 vier und ab 15 fünf. Fehlende Charakterrechte ändern die Zahl nicht. Bei einer Abweichung die manuelle Einstellung prüfen. Nach einem Wechsel synchronisieren und alle freigeschalteten Fächer gemeinsam erfassen.

Gesperrte Ziele unter Automatisierung → Gilden korrigieren. Die App verschiebt keine Gegenstände. Bei einem offenen Verkauf bleibt die ursprüngliche Fachauswahl zur Bestätigung der Entnahme verbindlich.

Bei einer Teilmeldung bleiben die übrigen Fächer gespeichert. Übersicht, Lager und Abrechnung verwenden pro FC die eingestellten Loot-Ziele einschließlich möglicher Überlauffächer. Jedes relevante Fach muss innerhalb der letzten 24 Stunden erfasst worden sein. Das Lager zeigt den ältesten relevanten Fachstand. Ohne FC-Regel zählen alle freigeschalteten Fächer. Bei fünf Fächern bleibt dann eine gemeinsame Erfassung erforderlich.

Ein Strich bedeutet, dass der Wert der FC offen ist. Eine Teilsumme zählt nur FCs mit geprüftem Wert, auch bei 0 Gil. Fehlen alle Werte, erscheint „Unvollständig“. Materialwarnungen für Treibstoff und Reparaturkits erfordern weiterhin eine gemeinsame Erfassung aller freigeschalteten Fächer innerhalb von 24 Stunden. Ein alter Materialstand dient nur zum Vergleich.

Der Lagerwert umfasst acht Schmuckarten mit den IDs 22500 bis 22507. Das Plugin vergleicht den Stückwert mit der lokalen Spieltabelle. Bei abweichendem Preis oder ungeprüfter HQ-Variante bleibt der Gesamtwert offen. Material zählt nicht zum Beutewert. Namen kommen aus der Spielsprache. Fehlt ein Name, bleibt die Position mit ihrer ID sichtbar.

Unter `/slager` pro FC die Mindestbestände für Treibstoff (10155) und Reparaturmaterial (10373) festlegen und **Mindestbestände speichern (0 = aus)** wählen. Null deaktiviert die jeweilige Überwachung. Rote Hinweise bleiben auch über eingeklappten FCs sichtbar. Der Chat meldet das Unterschreiten einmal und erst nach Erreichen des Grenzwerts erneut. Der erste Abruf setzt den Vergleichsstand. Chatmeldungen lassen sich lokal ausschalten.

**Beispiel für einen Grenzwert.** Bei einem Minimum von 100 ist ein Bestand von 100 ausreichend. Sinkt er auf 99, erscheint die Warnung. Eine weitere Erfassung mit 80 erzeugt keine zweite Chatmeldung. Erst wenn der Bestand wieder mindestens 100 erreicht und anschließend darunter fällt, meldet sich der Chat erneut.

**Wenn die Übersicht „Unvollständig“ zeigt**, öffne jede zugewiesene FC unter `/slager`. Bereits eine fehlende oder nicht bewertbare FC verhindert die Gesamtsumme. Ein bestätigter leerer Bestand dagegen zählt mit 0 Gil.

<a id="abrechnung"></a>

## 9. Beute abrechnen und Gil auszahlen

Öffne `/spay` → **Meine Auszahlungen**. Zu jedem eigenen Anteil siehst du FC, Abrechnungsnummer, Zeitpunkt, Betrag und Zahlungsstatus. Bei **bezahlt** stehen auch die bestätigende Person und der Zeitpunkt dabei. **Neu laden** aktualisiert den Stand.

Für die folgenden Schritte benötigt die handelnde Person Leitungs- oder Offiziersrechte und die betreffende FC-Zuweisung. Die manuelle Klärung ist der zugewiesenen Leitung vorbehalten.

1. **Vorbereiten.** Die Leitung prüft in `/sadmin` die FC-Zuweisungen. Alle zugewiesenen Mitglieder erhalten einen Anteil. Nur zugewiesene Offiziere und die zugewiesene Leitung verwalten die Abrechnung. Die Truhe vor jeder Abrechnung unter `/slager` neu erfassen. Unter **/spay** stehen die benötigten Fächer je FC. Sie folgen den lokalen Einlagerungsregeln einschließlich fester Ziele, Reihen und nutzbarem Überlauf. Freie Platzwahl erfordert alle freigeschalteten Fächer. Ohne konfigurierte Regeln gilt die vollständige gemeinsame Erfassung. Ein auf Behalten gesetzter Artikel erzeugt kein eigenes Ziel. Innerhalb der ausgewählten Fächer zählen alle acht Verkaufsartikel. Der älteste relevante Fachstand bestimmt die Aktualität. Die Windows-App liest dieselbe Plugin-Datei. Auf anderen PCs die angezeigten Ziele vergleichen. Aufnahmen über 24 Stunden, ungeprüfte Preise und HQ-Beute sperren den Abschluss.
2. **Kosten speichern.** Unter `/spay` die FC öffnen und Betriebskosten ausschalten, als feste Gil oder als Prozentsatz mit bis zu zwei Nachkommastellen wählen. Klicke **Kosten speichern**. Prozentuale Kosten werden immer auf ganze Gil abgerundet. Bei 8.000 Gil und 33,33 % fallen 2.666 Gil Kosten an.
3. **Vorschau prüfen.** Die acht Schmuckarten, Stückzahlen, NPC-Preise und Anteile prüfen. Die Summe abzüglich der Kosten wird gleichmäßig geteilt. Verbleibende Gil gehen einzeln in aufsteigender Reihenfolge der festen Mitglieds-IDs an die ersten Beteiligten. Namen und Rollen bestimmen die Reihenfolge nicht. Beute erst nach bestätigtem Abschluss entnehmen.
4. **Abschließen.** Klicke **Abrechnung prüfen**. Vergleiche FC, Betrag und Empfänger noch einmal. **Verbindlich bestätigen** schreibt Bestand, Preise, Kosten, Namen und Anteile fest. Bei zwischenzeitlichen Änderungen den aktuellen Stand erneut prüfen. Bei Verbindungsabbruch zuerst den Verlauf neu laden. Eine schon archivierte Abrechnung bleibt bestehen.
5. **Entnehmen und verkaufen.** Im Spiel die acht Beutearten vollständig entnehmen und verkaufen. Die beim Abschluss gespeicherten Abrechnungsfächer gemeinsam erneut erfassen. Material darf bleiben. Die neue Leerstandsmeldung hebt die Sperre auf. Bei erneuter Einlagerung vor der Erfassung muss die zugewiesene Leitung den Verkauf der alten Beute und die Herkunft der neuen Beute prüfen. Nur dann darf sie unter **Erneute Einlagerung vor Leerstand klären** eine Begründung mit 8 bis 180 Zeichen eingeben, **Klärung prüfen** wählen und verbindlich bestätigen. Das Archiv hält Zeitpunkt, Mitglied und Grund fest.
6. **Auszahlen.** Gil im Spiel manuell übergeben. Erst nach der Übergabe im Verlauf **Auszahlung bestätigen** für die richtige Person wählen, Betrag und Abrechnungsnummer vergleichen und **Verbindlich bestätigen** drücken. Die Entnahme allein markiert keinen Anteil als bezahlt. Mitglieder sehen ihre eigenen offenen und bezahlten Anteile über alle FCs. Frühere Anteile bleiben bei geänderter FC-Zuweisung erhalten. Offene Forderungen oder ausstehende Entnahmen verhindern das Löschen eines Teams.

Die Datenbank prüft die gespeicherten Meldungen. Verkauf und Übergabe im Spiel kann sie nicht selbst beobachten. Zwei gleichzeitig handelnde Personen sollten vor der Gil-Übergabe festlegen, wer auszahlt.

### Rechenbeispiel mit drei Beteiligten

| Schritt | Ergebnis |
| --- | ---: |
| Beutewert | 8.000 Gil |
| 33,33 % Betriebskosten, abgerundet | 2.666 Gil |
| Zu verteilen | 5.334 Gil |
| Anteil pro Person | 1.778 Gil |

Bei **2.665 Gil festen Kosten** bleiben dagegen 5.335 Gil. Die erste Person nach der festen ID-Reihenfolge erhält 1.779 Gil, die beiden anderen jeweils 1.778 Gil. Zusammen ergeben die drei Beträge wieder genau 5.335 Gil.

> **Verbindung bei der Bestätigung verloren?** Öffne `/spay` → **Neu laden**. Vergleiche FC, Abrechnungsnummer und Zahlungsstatus mit dem Verlauf. Kläre mit der auszahlenden Person, ob bereits Gil übergeben wurden. Eine fehlende Serverantwort allein ist kein Grund für eine zweite Übergabe.

<a id="geraet"></a>

## 10. PC wechseln, Verbindung trennen oder Team verlassen

### Bestehende Mitgliedschaft auf einen neuen PC übertragen

1. Installiere auf dem neuen PC beide Plugins, speichere den Anzeigenamen und tritt mit der Einladung bei. Lass die Anfrage **offen**. Die Verwaltung darf sie nicht als neues Mitglied freischalten.
2. Öffne am neuen PC **Team** und klicke **Geräte-ID kopieren**.
3. Am bisherigen PC öffnen Mitglieder **Team → Eigenes Gerät wechseln**. Leitung und Offiziere finden den Bereich unter `/sadmin`.
4. Füge die vollständige 64-stellige Geräte-ID ein. Wähle **Wechsel prüfen**, vergleiche die ID mit deinem neuen Gerät und bestätige mit **Gerät wechseln**.
5. Prüfe am neuen PC nach dem Abruf Rolle, FCs und eigene Anteile. Die bisherige Mitglieds-ID bleibt erhalten. Der alte PC verliert seinen Zugriff.

Wenn das alte Gerät der Leitung nicht mehr verfügbar ist, gilt das [Verfahren zur Wiederherstellung](BETRIEB.md#wiederherstellung).

### Welche Aktion passt?

| Aktion | Folge |
| --- | --- |
| **Einstellungen → Lokal trennen** | Trennt die Verbindung auf diesem PC und verwirft lokal beobachtete Fahrtstarts. Die Teammitgliedschaft bleibt bestehen. Halte die Einladung zum Wiederverbinden bereit. |
| **Einstellungen → Team verlassen → Ja, verlassen** | Entfernt die Mitgliedschaft, FC-Zuweisungen und eigene Notiz. Die Leitung muss ihre Rolle vorher übergeben. Klärt offene Anteile vor dem Austritt. |
| **Verwaltung → Team löschen** | Betrifft das gesamte Team. Nur die Leitung kann dies bestätigen. Offene Forderungen oder ausstehende Entnahmen verhindern die Löschung. |

<a id="hilfe"></a>

## 11. Fehlerhilfe

| Symptom | Was du prüfen kannst |
| --- | --- |
| `/sm` reagiert nicht | Öffne `/xlplugins`, prüfe beide Plugins und versuche `/stsync`. Entferne bei doppelter Installation den alten Entwicklungspfad wie im [Update-Hinweis](BETRIEB.md#update) beschrieben. |
| Das Feld **Einladung** fehlt | Speichere zuerst einen gültigen Anzeigenamen. Bei bestehender Verbindung siehst du stattdessen die Verbindungsaktionen. |
| Der Beitritt scheitert | Kopiere die vollständige Einladung erneut. Prüfe, ob sie beim Einfügen gekürzt wurde und zum richtigen Team gehört. |
| **Keine FC zugewiesen** | Die Leitung prüft **Team → Freigeben** und anschließend die Häkchen beim Mitglied unter `/sadmin`. Auch die Leitung benötigt eigene Zuweisungen. |
| Das Overlay fehlt | Verlasse zuerst den Spielinhalt. Öffne **Overlay → Overlay einblenden** oder **Position und Größe zurücksetzen**. Bei belegtem `/sus` nutze `/stteam`. |
| Eine Spalte fehlt | Aktiviere sie unter **Overlay**. Für eine breitere Ansicht löse **Anpinnen**, ziehe das Fenster größer oder scrolle in der Tabelle horizontal. |
| Die Abholung erscheint nicht | Prüfe zuerst den Originaltracker und die Verbindung. Wähle **Synchronisieren**. Ohne passenden Reisebericht ist keine Abholbestätigung möglich. Vergleiche auf beiden Geräten FC, Boot und Zeitpunkt. |
| Das Overlay meldet Rot | Prüfe Internetverbindung, Projektverfügbarkeit und Mitgliedsrechte. Prüfe bei einem Gerätewechsel, ob du das gültige Gerät verwendest. |
| **Zustand** ist unbekannt | Es liegt noch kein gültiger Wert für alle vier Bauteile vor. Prüfe die Daten im Originaltracker und warte auf einen Abgleich. |
| Kein Rückkehrhinweis | Aktiviere **Benachrichtigungen → Rückkehr**. Teste mit einer noch laufenden Fahrt. Eine Chatmeldung und das automatische Öffnen sind getrennte Optionen. |
| Nur 4/5 Fächer geladen | Prüfe im Spiel den Zugriff auf das fehlende Fach. Eine berechtigte Person muss alle freigeschalteten Fächer in derselben Erfassung laden und die offenen Vorschauen bestätigen. |
| Beutewert bleibt offen | Prüfe Aktualität, HQ-Bestand und ungeprüfte Stückpreise. Kontrolliere bei veralteten Meldungen auch die Systemzeit des meldenden PCs. |
| Unter `/spay` fehlen Bedienelemente | Prüfe Rolle und FC-Zuweisung. Als Mitglied siehst du nur die eigenen Auszahlungen. Bei alten Teams muss die Leitung zuerst die FC-Rechte aktivieren. |
| Abschluss gesperrt | Prüfe den Verlauf und erfasse nach der Entnahme die Truhe vollständig neu. Bei neuer Beute ohne bestätigten Leerstand gilt [Abschnitt 9](#abrechnung). |

Wenn ein Fehler bleibt, notiere Plugin-Version, betroffene Seite, Uhrzeit, Verbindungsstatus, letzte Aktion und den genauen Meldungstext. Schwärze vor dem Teilen eines Screenshots Einladungen, Geräte-IDs und private Teamdaten.

<a id="daten"></a>

## 12. Welche Daten werden verwendet?

- **Lokal** liest das Plugin die Datenbank `SubmarineTracker/submarine-sqlite.db` schreibgeschützt. Die Konfiguration enthält unter anderem Verbindung, Teamcode und persönlichen Schlüssel. Bewahre sie privat auf.
- **Im Team** werden unter anderem Teamname, Anzeigenamen, Rollen, Zuweisungen, Notizen, FC- und Bootskennungen, Kürzel, Welt, Namen, Level, Zustand, Rückkehrzeiten und letzte Abholmeldungen verarbeitet.
- **Für Lager und Abrechnung** kommen erfasste Mengen, Zeitpunkte, meldende Mitglieder, Mindestbestände, Kosten, Anteile, Klärungen und Zahlungsbestätigungen hinzu. Technische Versionsnummern helfen, konkurrierende Änderungen zu erkennen.
- **Zugriff** hängt bei aktivierten FC-Rechten von der Mitgliedschaft und den gespeicherten Zuweisungen ab. Eine Einladung allein erlaubt zunächst eine Anfrage.

[Zurück zum Einstieg](README.md) · [Datenbank und Updates](BETRIEB.md)
