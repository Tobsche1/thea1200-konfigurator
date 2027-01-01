# THE A1200 Konfigurator

Windows-Programm zum Erstellen und Ändern von Konfigurationsdateien (`.cfg` und `.uae`) für den THE A1200 von Retro Games.

**[Programm herunterladen](https://github.com/Tobsche1/thea1200-konfigurator/releases/latest/download/THEA1200-Konfigurator.exe)**: eine einzelne EXE, keine Installation.

- Vorlagen für AmigaOS 3.9, den Workbench-Modus und ein echtes Diskettenlaufwerk am Greaseweazle
- Vorhandene Dateien laden und ändern, unbekannte Zeilen bleiben erhalten
- Prüfung auf typische Fehler, oft mit Knopf zum Beheben
- Spiele-Bereich: `.adf`-, `.lha`- und ZIP-Dateien oder Ordner hineinziehen und direkt auf den Stick kopieren, Disketten automatisch zusammenfassen, je Spiel ein Amiga-Modell wählen und ein Bild dazu speichern
- Legt Spiele so ab, dass Media Access sie mit den passenden Einstellungen startet: `OMEGA Games/<Name>.m3u`, die Disketten darunter in `OMEGA Games/Disketten/<Name>/`. Spiele aus älteren Versionen zieht „Spiele anpassen“ um.
- Überschriebene Dateien werden als `.bak` aufbewahrt
- Sucht beim Start nach Updates und installiert sie auf Wunsch

Voraussetzung: Windows 10 oder 11 (64 Bit) mit der Microsoft Edge WebView2 Runtime, die normalerweise schon vorhanden ist. Das Programm ist nicht signiert, deshalb kann Windows beim ersten Start warnen.

Kickstart-ROMs und AmigaOS sind nicht enthalten. Dies ist ein privates Projekt ohne Verbindung zu Retro Games oder den Rechteinhabern von AmigaOS.

Die Spielebilder lädt das Programm aus der Sammlung [libretro-thumbnails](https://thumbnails.libretro.com/). Dabei wird der Name des gefundenen Bildes an diesen Server übertragen. Die Rechte an den Bildern liegen bei den jeweiligen Inhabern.

Das Programm enthält Microsoft WebView2 (siehe `LIZENZ-WebView2.txt`).
