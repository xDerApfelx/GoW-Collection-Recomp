# God of War Collection für PC

Ein inoffizieller Windows-Port **beider** PS3-Collections: vier Spiele, ein Launcher, gebaut auf deinem PC aus deiner eigenen
Kopie.

| Collection | Spiele | Getestete Disc |
|---|---|---|
| God of War Collection | God of War, God of War II | Europa, **BCES00791**, Version 01.00 |
| God of War Collection: Volume II | Chains of Olympus, Ghost of Sparta | Europa, **BCES01277**, Version 01.00 |

Diese beiden europäischen Discs besitzen, benutzen und testen wir selbst. Andere Versionen kannst du gern ausprobieren: Die
Einrichtung prüft, ob sie passen. Bitte sag uns, ob es geht. In den USA heißt Volume II *God of War: Origins Collection*.
Die Originalspiele für PS2 und PSP gehen nicht. Das PS3-Update 01.01 brauchst du nicht: Es bringt nur Remote Play für die PS Vita.

**Hier sind keine Spieldateien enthalten.** Alles Ausführliche steht in der [englischen README](README.md).

## Neu in 0.5.0

- Klick oben rechts auf die Versionsnummer: Vorschauen ausprobieren oder zu jeder älteren Version zurück
- Einstellungen für ein einzelnes Spiel, klarere Grafik-Stufen, Vorgaben passend zum Monitor
- Halten statt hämmern, Spielstände aus- und einpacken, Texturen speichern
- Neue Sprachen im Launcher: Französisch, Spanisch, Italienisch, Polnisch und Russisch
- God of War 1: Hämmern klappt auch über 60 FPS

## Neu in 0.4.3

- [RecompLauncher](https://recomplauncher.com) kann alle vier Spiele einrichten und starten

## Neu in 0.4.2

- Alle bekannten Discs beider Sammlungen lassen sich ausprobieren, auch die japanischen
- Kopien mit hineingemischtem PS3-Update sowie PS2- und PSP-Kopien bekommen sofort eine klare Antwort
- Eine [Checkliste](README.md#checklist) zeigt, was geht und was noch niemand getestet hat

## Neu in 0.4.1

- Echte Cover: Man sieht sofort, welches Spiel welches ist
- Andere Ausgaben lassen sich ausprobieren

## Neu in 0.4.0

- Die Einrichtung zeigt jeden Schritt, die Zeit und die Prozente je Spiel und läuft weiter, während du andere Seiten benutzt
- Ein falscher Ordner fällt sofort beim Auswählen auf, andere Ausgaben werden erkannt
- FSR 4 auf mehr Radeon-Karten, FSR 3.1 einzeln wählbar
- Viele Einstellungen nennen den Wert des Originalspiels

## Welche Kopien gehen

| Du hast | Geht das? |
|---|---|
| Entpackter Disc-Ordner mit `PS3_GAME` | Ja, Ordner auswählen. Er wird nur gelesen. |
| Jailbreak-Ordner mit `PS3_GAME` | Ja, genauso. |
| Entschlüsselte ISO (`.dec.iso` oder fertige ISO) | Ja, wird einmal entpackt. |
| Verschlüsselte ISO (zum Beispiel Redump) | Erst mit dem Disc-Schlüssel entschlüsseln. |
| US-, Asien- oder andere Disc der Collections | Nicht getestet. Ausprobieren und bitte melden, ob es geht. |
| PSN-Version (`.pkg`) | Noch nicht. |

## Einrichten

1. Das ZIP aus [Releases](../../releases/latest) in einen eigenen Ordner mit kurzem Pfad entpacken, zum Beispiel `C:\Games\GoW`.
2. `God of War Collection.exe` starten, ein Spiel wählen und auf **EINRICHTEN** klicken. Warnt Windows vor einem unbekannten Programm: **Weitere Informationen**, **Trotzdem ausführen**.
3. Ordner oder ISO jeder Collection auswählen, die du hast. Eine reicht.
4. **Einrichtung starten**. Der Launcher lädt seine Werkzeuge selbst, entschlüsselt die Programme und baut die Spiele. Mehr musst du nicht installieren.

Alles bleibt im Ordner des Launchers, deine Kopie der Spiele wird nur gelesen. Die Spielstände liegen im Ordner `saves`:
Sichere ihn, bevor du den Launcher-Ordner löschst.

## Stand

Was geht und was noch niemand getestet hat, zeigt die [Checkliste](README.md#checklist), auch für die Discs aus anderen Ländern.

Frühe Version. Alle vier Spiele starten und sind bis in die ersten Kämpfe getestet, aber noch keins ist durchgespielt.
Fehler, Wünsche und Rückmeldungen bitte [hier](../../issues/new/choose) oder über die Hilfe-Seite im Launcher, gern auch auf Deutsch.
