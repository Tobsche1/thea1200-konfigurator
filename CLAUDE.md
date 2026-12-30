# THE A1200 Konfigurator

**Dieses Repo ist öffentlich:** keine ROMs, keine AmigaOS-Dateien, keine privaten Angaben. Commits nur mit der GitHub-noreply-Adresse.

- `app/konfigurator.html`: komplette Oberfläche und Logik, läuft auch allein im Browser. Die Zeilenliste ist die einzige Quelle, unbekannte Zeilen bleiben erhalten. Vorlagen sind als JSON eingebettet.
- `app/Programm.cs`: Fenster (WinForms, .NET Framework 4.8, WebView2), Speichern mit `.bak`, Update. Alle DLLs stecken in der EXE.
- `app/Spiele.cs`: Spiele erkennen und gruppieren, Bibliothek, Bildsuche. `app/Fenster.Spiele.cs`: Verbindung zur Oberfläche (Nachrichten `spiele.*`).
- Hinzufügen kopiert sofort auf den Stick (Ziehen von `.adf`, `.lha`, ZIP oder Ordner in beide Reiter), erst danach kommen die Bilder. Was nicht kopiert werden kann, bleibt als „noch nicht auf dem Stick“ stehen.
- Ablage je Spiel: `OMEGA Games/<Name>/<Name>-1.adf…` + `.m3u` (immer, auch bei einer Diskette), dazu `.cfg` und `.jpg`. Passt zu Media Access (ab Firmware 1.0.3) und zum fremden Zusatzmenü „OMEGA Carousel“. `.lha` behalten ihren Namen, weil WHDLoad sie daran erkennt.
- **OMEGA Carousel** (Regeln aus README und Programm 0.9.4 gelesen): Eine `.cfg` mit gleichem Namen neben `.adf` oder `.lha` gilt als eigene Einrichtung und steht dort unter F3 statt bei den Spielen; deshalb „-1“. „AGA“ oder „1200“ im Namen heißt A1200, deshalb hängt `Zielname` „(AGA)“ an. Die `.cfg` selbst wertet es für Spiele nicht aus. Spiele aus Version 1.1.0 passt der Knopf „Spiele anpassen“ an.
- `app/Karussell.cs` lädt die feste Fassung 0.9.4 („existing-stick“) vom Autor, prüft SHA-256, ersetzt nichts und lässt die „Extra“-Ordner weg (darin steckt eine `thea1200_system.uae`). Neue Fassung: Name und Prüfsumme dort ändern, vorher den Inhalt prüfen. Nicht selbst weiterverteilen.
- Bilder: thumbnails.libretro.com, automatisch nur bei gleichem Titel oder Haupttitel (Punkte ab 0,9).
- Testen immer mit `--ort=Ordner`, sonst nimmt das Programm den eingesteckten echten Stick.
- Am Gerät noch ungeprüft (30.12.2026): `.cfg` neben Spiele-`.m3u`, Pfade in der `.m3u`, OMEGA Carousel neben unserem 3.9-Stick.
- Update: Das Programm liest `version.json` aus dem neuesten GitHub-Release, prüft SHA-256, benennt die laufende EXE um und startet neu. Die Dateinamen im Release dürfen sich nicht ändern.
- Neue Version: Änderungen committen und pushen, dann `veroeffentlichen.ps1 -Version 1.0.1 -Neues "Was neu ist"`. Versionsnummern immer dreistellig.
- Update testen: mit `-p:Testquelle=1` bauen, dann kommt es von `http://127.0.0.1:8765/`.
- Einheiten: `chipmem_size` in 512 KB, `bogomem_size` in 256 KB, übrige Speicher in MB.
