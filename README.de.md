# God of War Collection für PC

Ein inoffizieller Windows-Port der beiden europäischen PS3-Collections (BCES00791 und BCES01277): God of War,
God of War II, Chains of Olympus und Ghost of Sparta in einem Launcher. Die Spiele werden auf deinem PC aus deiner
eigenen Kopie gebaut. **Hier sind keine Spieldateien enthalten.** Alles Ausführliche steht in der [englischen README](README.md).

## Neu in 0.4.0

- Die Einrichtung zeigt jeden Schritt, die Zeit und die Prozente je Spiel und läuft weiter, während du andere Seiten benutzt
- Ein falscher Ordner fällt sofort beim Auswählen auf, andere Ausgaben werden erkannt
- Jedes Spiel hat ein eigenes Bild aus deiner eigenen Kopie
- FSR 4 auf mehr Radeon-Karten, FSR 3.1 einzeln wählbar
- Viele Einstellungen nennen den Wert des Originalspiels

## Welche Kopien gehen

| Du hast | Geht das? |
|---|---|
| Entpackter Disc-Ordner mit `PS3_GAME` | Ja, Ordner auswählen. Er wird nur gelesen. |
| Jailbreak-Ordner mit `PS3_GAME` | Ja, genauso. |
| Entschlüsselte ISO (`.dec.iso` oder fertige ISO) | Ja, wird einmal entpackt. |
| Verschlüsselte ISO (zum Beispiel Redump) | Erst mit dem Disc-Schlüssel entschlüsseln. |
| PSN-Version, US- oder Asien-Disc | Noch nicht. Darin stecken andere Programme, getestet sind nur die beiden europäischen Discs. Der Launcher erkennt die Ausgabe und sagt es; bitte melden. |

## Einrichten

1. Das ZIP aus [Releases](../../releases/latest) in einen eigenen Ordner mit kurzem Pfad entpacken, zum Beispiel `C:\Games\GoW`.
2. `God of War Collection.exe` starten, ein Spiel wählen und auf **EINRICHTEN** klicken. Warnt Windows vor einem unbekannten Programm: **Weitere Informationen**, **Trotzdem ausführen**.
3. Ordner oder ISO jeder Collection auswählen, die du hast. Eine reicht.
4. **Einrichtung starten**. Der Launcher lädt seine Werkzeuge selbst, entschlüsselt die Programme und baut die Spiele. Mehr musst du nicht installieren.

Alles bleibt im Ordner des Launchers, deine Kopie der Spiele wird nur gelesen. Die Spielstände liegen im Ordner `saves`:
Sichere ihn, bevor du den Launcher-Ordner löschst.

## Stand

Frühe Version. Alle vier Spiele starten und sind bis in die ersten Kämpfe getestet, aber noch keins ist durchgespielt.
Fehler, Wünsche und Rückmeldungen bitte [hier](../../issues/new/choose) oder über die Hilfe-Seite im Launcher, gern auch auf Deutsch.
