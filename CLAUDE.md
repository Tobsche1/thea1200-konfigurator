# THE A1200 Konfigurator

**Dieses Repo ist öffentlich:** keine ROMs, keine AmigaOS-Dateien, keine privaten Angaben. Commits nur mit der GitHub-noreply-Adresse.

- `app/konfigurator.html`: komplette Oberfläche und Logik, läuft auch allein im Browser. Die Zeilenliste ist die einzige Quelle, unbekannte Zeilen bleiben erhalten. Vorlagen sind als JSON eingebettet.
- `app/Programm.cs`: Fenster (WinForms, .NET Framework 4.8, WebView2), Speichern mit `.bak`, Update. Alle DLLs stecken in der EXE.
- `app/Spiele.cs`: Spiele erkennen und gruppieren, Bibliothek, Bildsuche. `app/Fenster.Spiele.cs`: Verbindung zur Oberfläche (Nachrichten `spiele.*`).
- Ablage je Spiel: `OMEGA Games/<Name>/<Name>.adf` bzw. `<Name>-1.adf` + `.m3u`, dazu `.cfg` und `.jpg`. Das passt zu Media Access (ab Firmware 1.0.3) und zum fremden Zusatzmenü „OMEGA Carousel“. `.lha` behalten ihren Namen, weil WHDLoad sie daran erkennt.
- Bilder: thumbnails.libretro.com, automatisch nur bei gleichem Titel oder Haupttitel (Punkte ab 0,9).
- Testen immer mit `--ort=Ordner`, sonst nimmt das Programm den eingesteckten echten Stick.
- Am Gerät noch ungeprüft (30.12.2026): `.cfg` neben Spiele-`.adf`/`.m3u`, Pfade in der `.m3u`.
- Update: Das Programm liest `version.json` aus dem neuesten GitHub-Release, prüft SHA-256, benennt die laufende EXE um und startet neu. Die Dateinamen im Release dürfen sich nicht ändern.
- Neue Version: Änderungen committen und pushen, dann `veroeffentlichen.ps1 -Version 1.0.1 -Neues "Was neu ist"`. Versionsnummern immer dreistellig.
- Update testen: mit `-p:Testquelle=1` bauen, dann kommt es von `http://127.0.0.1:8765/`.
- Einheiten: `chipmem_size` in 512 KB, `bogomem_size` in 256 KB, übrige Speicher in MB.
