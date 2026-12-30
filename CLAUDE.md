# THE A1200 Konfigurator

**Dieses Repo ist öffentlich:** keine ROMs, keine AmigaOS-Dateien, keine privaten Angaben. Commits nur mit der GitHub-noreply-Adresse.

- `app/konfigurator.html`: komplette Oberfläche und Logik, läuft auch allein im Browser. Die Zeilenliste ist die einzige Quelle, unbekannte Zeilen bleiben erhalten. Vorlagen sind als JSON eingebettet.
- `app/Programm.cs`: Fenster (WinForms, .NET Framework 4.8, WebView2), Speichern mit `.bak`, Update. Alle DLLs stecken in der EXE.
- Update: Das Programm liest `version.json` aus dem neuesten GitHub-Release, prüft SHA-256, benennt die laufende EXE um und startet neu. Die Dateinamen im Release dürfen sich nicht ändern.
- Neue Version: Änderungen committen und pushen, dann `veroeffentlichen.ps1 -Version 1.0.1 -Neues "Was neu ist"`. Versionsnummern immer dreistellig.
- Update testen: mit `-p:Testquelle=1` bauen, dann kommt es von `http://127.0.0.1:8765/`.
- Einheiten: `chipmem_size` in 512 KB, `bogomem_size` in 256 KB, übrige Speicher in MB.
