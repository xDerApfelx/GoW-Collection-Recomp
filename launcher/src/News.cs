using static Gow.Core;

namespace Gow;

/// <summary>What has changed; newest version first.</summary>
static class News
{
    public static (string Title, string[] Points)[] List =>
    [
        ("0.5.0",
        [
            T("Settings for a single game, clearer steps on the graphics page, and presets that fit your monitor.", "Einstellungen für ein einzelnes Spiel, klarere Stufen auf der Grafik-Seite und Vorgaben passend zum Monitor."),
            T("Click the version number at the top right: try previews, or go back to any older version.", "Klick oben rechts auf die Versionsnummer: Vorschauen ausprobieren oder zu jeder älteren Version zurück."),
            T("Hold instead of mash, save export and import, and the game's textures as PNG files.", "Halten statt hämmern, Spielstände aus- und einpacken und die Texturen des Spiels als PNG."),
            T("New launcher languages: French, Spanish, Italian, Polish and Russian.", "Neue Sprachen im Launcher: Französisch, Spanisch, Italienisch, Polnisch und Russisch."),
            T("God of War 1: button mashing works above 60 FPS too.", "God of War 1: Hämmern klappt auch über 60 FPS."),
            T("The games have to be built again once. Settings, saves and mods stay.", "Die Spiele müssen einmal neu gebaut werden. Einstellungen, Spielstände und Mods bleiben."),
        ]),
        ("0.4.3",
        [
            T("RecompLauncher can set up and start all four games.", "RecompLauncher kann alle vier Spiele einrichten und starten."),
            T("Started from there, this launcher leaves the updates to RecompLauncher.", "Von dort gestartet überlässt dieser Launcher die Updates RecompLauncher."),
            T("Nothing has to be built again if you come from 0.4.0 or later.", "Wer 0.4.0 oder neuer hat, muss nichts neu bauen."),
        ]),
        ("0.4.2",
        [
            T("All known discs of both collections can be tried, the Japanese ones too.", "Alle bekannten Discs beider Sammlungen können ausprobiert werden, auch die japanischen."),
            T("A copy with the PS3 update 01.01 mixed in is noticed as soon as you choose it.", "Eine Kopie mit hineingemischtem PS3-Update 01.01 wird sofort beim Auswählen bemerkt."),
            T("PS2 and PSP copies get a clear answer: only the two PS3 collections work.", "PS2- und PSP-Kopien bekommen eine klare Antwort: Nur die beiden PS3-Sammlungen gehen."),
            T("Nothing has to be built again if you come from 0.4.0 or 0.4.1.", "Wer 0.4.0 oder 0.4.1 hat, muss nichts neu bauen."),
        ]),
        ("0.4.1",
        [
            T("Real covers: you see at once which game is which.", "Echte Cover: Man sieht sofort, welches Spiel welches ist."),
            T("You can try other editions than the European ones. The setup checks whether they fit.", "Du kannst andere Ausgaben als die europäischen ausprobieren. Die Einrichtung prüft, ob sie passen."),
            T("Nothing has to be built again if you come from 0.4.0.", "Wer 0.4.0 hat, muss nichts neu bauen."),
        ]),
        ("0.4.0",
        [
            T("Setup shows what it is doing, with time and percent for each game. You can use the other pages meanwhile.", "Die Einrichtung zeigt, was sie gerade macht, mit Zeit und Prozent für jedes Spiel. Die anderen Seiten bleiben benutzbar."),
            T("A wrong folder is noticed as soon as you choose it.", "Ein falscher Ordner wird sofort beim Auswählen bemerkt."),
            T("Each game has its own picture, taken from your own copy.", "Jedes Spiel hat ein eigenes Bild, aus deiner eigenen Kopie."),
            T("FSR 4 on Radeon RX 6000 and newer, FSR 3.1 as its own choice and as automatic replacement.", "FSR 4 ab Radeon RX 6000, FSR 3.1 einzeln wählbar und als automatischer Ersatz."),
            T("Settings show the value of the original game.", "Die Einstellungen zeigen den Wert des Originalspiels."),
            T("About 0.5 GB less space needed after the setup.", "Nach der Einrichtung rund 0,5 GB weniger Platzbedarf."),
        ]),
        ("0.3.0",
        [
            T("Setup in the launcher: folder, jailbreak folder or decrypted ISO, program files are decrypted automatically.", "Einrichtung im Launcher: Ordner, Jailbreak-Ordner oder entschlüsselte ISO, die Programme werden automatisch entschlüsselt."),
            T("Updates with one click, with a look at what is new.", "Updates mit einem Klick, mit einem Blick auf die Neuerungen."),
            T("The launcher starts in English; German is the second language.", "Der Launcher startet auf Englisch, Deutsch ist die zweite Sprache."),
            T("Nothing else to install: setup, tools and decryption are part of the launcher.", "Nichts weiter zu installieren: Einrichtung, Werkzeuge und Entschlüsselung stecken im Launcher."),
            T("Reports with better logs, and forms for problems, ideas and feedback.", "Berichte mit besseren Protokollen und Formulare für Probleme, Ideen und Rückmeldungen."),
        ]),
        ("0.2.0",
        [
            T("FSR 4 and FSR 3.1 in all four games: sharper picture, calmer edges.", "FSR 4 und FSR 3.1 in allen vier Spielen: schärferes Bild, ruhigere Kanten."),
            T("God of War 1 and 2 fill the whole screen. The black border can be brought back.", "God of War 1 und 2 füllen das ganze Bild. Der schwarze Rand lässt sich zurückholen."),
            T("God of War 1 and 2 in 4K need only a quarter of the graphics power.", "God of War 1 und 2 in 4K brauchen nur noch ein Viertel der Grafikleistung."),
            T("Up to 240 frames per second at the right game speed.", "Bis 240 Bilder pro Sekunde, das Spieltempo bleibt richtig."),
            T("Skip movies with START or always, in all four games.", "Filme überspringen mit START oder immer, in allen vier Spielen."),
            T("New sliders for brightness, contrast and gamma.", "Neue Regler für Helligkeit, Kontrast und Gamma."),
            T("Cheats: invincible, infinite magic, rage always full, many red orbs.", "Cheats: unverwundbar, unendlich Magie, Zorn immer voll, viele rote Kugeln."),
            T("Field of view (FOV) up to +30 % (Graphics page).", "Sichtfeld (FOV) bis +30 % (Seite Grafik)."),
            T("Health bar for the enemy hit last (Game page).", "Lebensbalken für den zuletzt getroffenen Gegner (Seite Spiel)."),
            T("A shortcut for each game.", "Verknüpfung für jedes Spiel einzeln."),
        ]),
    ];
}
