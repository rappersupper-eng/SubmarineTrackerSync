# Submarine Tracker Sync

**Neu in 0.7.0** · Öffne die [Automatisierungszentrale](AUTOMATISIERUNG.md) mit `/sauto`. Sie zeigt an, welche Zusatzplugins installiert sind und öffnet bei Bedarf die passende Suche in Dalamud. Die optionale Vorprüfung startet keine Spielaktionen. Für das Update von 0.6.1 ist keine Datenbankänderung nötig.

Mit diesem Dalamud-Plugin behaltet ihr die U-Boote von bis zu **zehn Freien Gesellschaften (FCs) mit je vier Booten** im Blick. Ihr seht, welches Boot als Nächstes zurückkehrt, wer eine Abholung gemeldet hat und welche Materialien knapp werden. Über die Abrechnung könnt ihr den Beutewert auf die Beteiligten aufteilen und Auszahlungen dokumentieren.

[Ausführliche Anleitung](ANLEITUNG.md) · [Datenbank und Updates](BETRIEB.md) · [Releases](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases)

**Stand der Anleitung** · [0.6.1.45](https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/tag/v0.6.1.45) · Dalamud API 15 · Originaltracker SubmarineTracker 2.0.6.3

## Installation

1. Installiere und aktiviere den Originaltracker **SubmarineTracker**. Lass ihn aktiviert. Ohne ihn pausiert der Abgleich.
2. Öffne im Spiel `/xlsettings` und gehe zu **Experimental → Custom Plugin Repositories**.
3. Füge die folgende Adresse hinzu, aktiviere den Eintrag und speichere die Einstellungen.

   ```text
   https://github.com/rappersupper-eng/SubmarineTrackerSync/releases/latest/download/repo.json
   ```

4. Öffne `/xlplugins`, suche **Submarine Tracker Sync** und installiere das Plugin.
5. Öffne `/sm` → **Einstellungen**. Trage deinen Anzeigenamen ein und klicke auf **Anzeigenamen speichern**.

## Änderungen in 0.6.1

Die Übersicht berechnet Bestände und Rückkehrzeiten mit weniger Zwischenschritten. Bei aktivierten FC-Rechten entfällt ein zusätzlicher Teamabruf, wenn Lager oder Abrechnung den aktuellen Teamstand liefern. Treffen zwei Erfassungen in derselben Sekunde ein, wartet das Plugin bei bekanntem Zeitstempel auf die nächste Sekunde. Wer Migration 006 bereits eingespielt hat, braucht kein weiteres Datenbankupdate.

## Truhenerfassung ab 0.6.0

Für die neue Erfassung ist [Migration 006](BETRIEB.md#migration) erforderlich. Prüfe nach dem Update einmal alle fünf Fächer. Wenn du später nur Beute einlagerst, bestätige **keine ungeöffneten Fächer**. Bei einer Teilaufnahme zeigt das Lager den vorherigen Gesamtstand mit Zeitstempel an. [Anleitung zur Erfassung](ANLEITUNG.md#lager)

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
| `/sauto` | Installation von AutoRetainer, Lifestream und vnavmesh prüfen und Charakter lokal zuordnen |
| `/sadmin` | Verwaltung im Hauptfenster öffnen, abhängig von deinen Rechten |
| `/slager` | Lager und Mindestbestände anzeigen |
| `/spay` | Eigene Auszahlungen und verfügbare Abrechnungen öffnen |
| `/sn` | Eigene Teamnotiz in einem separaten Fenster bearbeiten |
| `/sus` oder `/stteam` | Overlay ein- oder ausblenden |

Unter **/sm → Overlay → Beim Spielstart nach dem ersten Sync öffnen** legst du fest, ob das Overlay nach dem ersten vollständigen Abgleich bereits am Startbildschirm erscheint. Die Option ist standardmäßig aktiv. Das Overlay zeigt die nächste Rückkehr direkt in der Titelleiste. Bei aktiver Option **Bei Rückkehr öffnen** prüft es nach dem Einloggen auch neu abholbereite Boote aus deiner Abwesenheit. Während eines Spielinhalts bleibt es verborgen. Unter **Overlay** passt du die Anzeige an. Unter **Benachrichtigungen** wählst du die Hinweise für deinen eigenen Spielchat.

## Was das Plugin automatisch erledigt

Der Abgleich reagiert auf Änderungen im Originaltracker. Andere Teammitglieder sehen den aktualisierten Stand nach ihrem nächsten erfolgreichen Abruf. Die Datenbank des Originaltrackers wird nur gelesen.

**Im Spiel erledigt ihr selbst** die Abholung, das Versenden der Boote, die Entnahme und den Verkauf der Beute sowie die Gil-Übergabe. Bestätigt die Auszahlung erst nach der Übergabe.

Für Version 0.6.1.45 wurden [Build und technische Tests](https://github.com/rappersupper-eng/SubmarineTrackerSync/actions/runs/50474156349) erfolgreich abgeschlossen. Die Prüfung in FFXIV steht noch aus.
