# THE A1200 Konfigurator

**Dieses Repo ist öffentlich:** keine ROMs, keine AmigaOS-Dateien, keine privaten Angaben. Commits nur mit der GitHub-noreply-Adresse.

- `app/konfigurator.html`: komplette Oberfläche und Logik, läuft auch allein im Browser. Die Zeilenliste ist die einzige Quelle, unbekannte Zeilen bleiben erhalten. Vorlagen sind als JSON eingebettet.
- `app/Programm.cs`: Fenster (WinForms, .NET Framework 4.8, WebView2), Speichern mit `.bak`, Update. Alle DLLs stecken in der EXE.
- `app/Spiele.cs`: Spiele erkennen und gruppieren, Bibliothek, Bildsuche. `app/Fenster.Spiele.cs`: Verbindung zur Oberfläche (Nachrichten `spiele.*`).
- Hinzufügen kopiert sofort auf den Stick (Ziehen von `.adf`, `.lha`, ZIP oder Ordner in beide Reiter), erst danach kommen die Bilder. Was nicht kopiert werden kann, bleibt als „noch nicht auf dem Stick“ stehen.
- Ablage je Spiel (seit 1.2.2, am Gerät bestätigt): `OMEGA Games/<Name>.m3u` (Zeilen `Disketten/<Name>/<Name>-1.adf`) und `OMEGA Games/Disketten/<Name>/` mit `<Name>-1.adf…`, `<Name>-1.cfg` und `<Name>.jpg`. Media Access zeigt keine Endungen, deshalb liegen die Ordner nicht neben den Playlists. `.lha` liegen in `OMEGA Games/<Name>/` und behalten ihren Namen, weil WHDLoad sie daran erkennt.
- **Media Access liest und schreibt die `.cfg` neben der ersten Diskette**, auch beim Start über die Playlist. Ohne sie nimmt es den A1200. Bis 1.2.1 lag sie falsch. „Spiele anpassen“ (`Unpassend`, `Benenne`) zieht beide alten Ablagen um und behält am Gerät geänderte Einstellungen.
- `Konfiguration` schreibt genau das Format, das das Gerät selbst speichert (Byte für Byte verglichen). Beide JIT aus: sonst meldeten A500-Spiele am Gerät „Software Failure“. „A1200V“ (volle Leistung) sind die Werte, mit denen Agony am Gerät flüssig lief. Der Amiga 600 ist am Gerät ungeprüft. `AlteKonfiguration` dient nur dem Wiedererkennen von Dateien bis 1.2.1.
- Gerätedateien nennen nur `manhattan.amiga_model`, kein `cpu_model`/`chipset`. In der Oberfläche darf eine Speicheränderung das Modell dann nicht leeren (`nurModell`), sonst wird aus einem A500 ein A1200.
- OMEGA Carousel wurde in 1.2.2 entfernt (Wunsch des Nutzers). Schon eingerichtete Dateien auf dem Stick bleiben unberührt; `Sammle` blendet sie aus. Das Menü zeigt Spiele mit `.cfg` im Ordner ohne Bild.
- Bilder: thumbnails.libretro.com, automatisch nur bei gleichem Titel oder Haupttitel (Punkte ab 0,9).
- Testen immer mit `--ort=Ordner`, sonst nimmt das Programm den eingesteckten echten Stick.
- Noch ungeprüft: vom Programm selbst kopierte Spiele am Gerät (die Dateien sind gleich aufgebaut wie die von Hand angelegten, die laufen).
- Update: Das Programm liest `version.json` aus dem neuesten GitHub-Release, prüft SHA-256, benennt die laufende EXE um und startet neu. Die Dateinamen im Release dürfen sich nicht ändern.
- Neue Version: Änderungen committen und pushen, dann `veroeffentlichen.ps1 -Version 1.0.1 -Neues "Was neu ist"`. Versionsnummern immer dreistellig.
- Update testen: mit `-p:Testquelle=1` bauen, dann kommt es von `http://127.0.0.1:8765/`.
- Einheiten: `chipmem_size` in 512 KB, `bogomem_size` in 256 KB, übrige Speicher in MB.
