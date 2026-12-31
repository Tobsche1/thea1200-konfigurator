using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace Thea1200Konfigurator
{
    /// <summary>Verbindet den Spiele-Bereich der Oberfläche mit der Bibliothek auf dem Stick.</summary>
    sealed partial class Fenster
    {
        static readonly string OrtDatei = Path.Combine(Programm.Datenordner, "spieleort.txt");
        Bibliothek bibliothek;
        bool spieleBeschaeftigt;
        List<Bilder.Treffer> treffer = new List<Bilder.Treffer>();

        void SpieleMeldung(string text) { Sende(new { typ = "spiele.meldung", text }); }

        async Task SpieleNachricht(string typ, Dictionary<string, object> m, IReadOnlyList<object> dateien)
        {
            // Hineingezogene Spiele nicht verlieren, sondern warten, bis der laufende Vorgang fertig ist.
            while (typ == "spiele.dateien" && spieleBeschaeftigt) await Task.Delay(100);
            if (spieleBeschaeftigt) { SpieleMeldung("Warte kurz, bis der laufende Vorgang fertig ist."); return; }
            spieleBeschaeftigt = true;
            Sende(new { typ = "spiele.arbeitet", an = true });
            try
            {
                if (typ == "spiele.start") { await LadeBibliothek(null); return; }
                if (typ == "spiele.ort") { await WaehleOrt(); return; }
                if (typ == "spiele.dateien" && (bibliothek == null || !Directory.Exists(bibliothek.Wurzel))) await LadeBibliothek(null);
                if (bibliothek == null) { SpieleMeldung("Stecke zuerst den Stick ein oder wähle einen Ordner."); return; }
                object nr;
                var s = m.TryGetValue("id", out nr) && nr != null ? bibliothek.Finde(Convert.ToInt32(nr)) : null;
                switch (typ)
                {
                    case "spiele.waehlen": await Waehle(); break;
                    case "spiele.dateien":
                        await FuegeHinzu((dateien ?? new object[0]).OfType<CoreWebView2File>().Select(f => f.Path).ToList());
                        break;
                    case "spiele.name": 
                        if (s.Neu) s.Name = Erkennung.Sauber((string)m["name"]);
                        else { await Task.Run(() => bibliothek.Benenne(s, (string)m["name"])); SpieleMeldung("Umbenannt in „" + s.Name + "“."); }
                        SendeSpiel(s);
                        break;
                    case "spiele.karussell": await RichteKarussellEin(); break;
                    case "spiele.modell":
                        var modell = (string)m["modell"];
                        await Task.Run(() => bibliothek.SetzeModell(s, modell));
                        SendeSpiel(s);
                        SpieleMeldung(s.Neu ? "" : "„" + s.Name + "“: Einstellung gespeichert.");
                        break;
                    case "spiele.entfernen": if (s.Neu) bibliothek.Spiele.Remove(s); bibliothek.RaeumeAuf(); SendeListe(); break;
                    case "spiele.uebernehmen": await KopiereMitBildern(bibliothek.Spiele.Where(x => x.Neu).ToList()); break;
                    case "spiele.bilder": SpieleMeldung(await LadeBilder(bibliothek.Spiele.Where(x => x.Bild == null && x.NeuesBild == null).ToList())); break;
                    case "spiele.bildsuche": await SucheBilder(s, (string)m["text"]); break;
                    case "spiele.bildnehmen":
                        var t = treffer[Convert.ToInt32(m["nr"])];
                        await SpeichereBild(s, await Bilder.Hole(t.Art, t.Name));
                        SpieleMeldung("Bild für „" + s.Name + "“ gespeichert.");
                        break;
                    case "spiele.bilddatei": await EigenesBild(s); break;
                    case "spiele.ordner": Process.Start("explorer.exe", "/select,\"" + s.Dateien[0] + "\""); break;
                    case "spiele.cfg":
                        var cfg = bibliothek.CfgPfad(s);
                        Sende(new { typ = "spiele.cfg", name = Path.GetFileName(cfg), ordner = Path.GetDirectoryName(cfg), playlist = File.Exists(bibliothek.Start(s) + ".m3u"), text = File.ReadAllText(cfg) });
                        break;
                }
            }
            catch (Exception f)
            {
                SpieleMeldung("Das hat nicht geklappt: " + (f.InnerException ?? f).Message);
            }
            finally
            {
                spieleBeschaeftigt = false;
                Sende(new { typ = "spiele.arbeitet", an = false });
            }
        }

        async Task LadeBibliothek(string wurzel)
        {
            if (wurzel == null)
            {
                // Ein in dieser Sitzung gewählter Ort bleibt, sonst zählt der eingesteckte Stick.
                wurzel = festerOrt ?? (bibliothek != null && Directory.Exists(bibliothek.Wurzel) ? bibliothek.Wurzel : FindeStick());
                if (wurzel == null && File.Exists(OrtDatei)) wurzel = File.ReadAllText(OrtDatei);
                if (wurzel == null || !Directory.Exists(wurzel)) { bibliothek = null; Sende(new { typ = "spiele.liste", ort = (string)null, spiele = new object[0] }); return; }
            }
            if (bibliothek == null || !string.Equals(bibliothek.Wurzel, wurzel, StringComparison.OrdinalIgnoreCase)) bibliothek = new Bibliothek(wurzel);
            await Task.Run(() => bibliothek.Lade());
            SendeListe();
            foreach (var s in bibliothek.Spiele.ToList()) await SendeBild(s);
        }

        async Task WaehleOrt()
        {
            using (var d = new FolderBrowserDialog { Description = "Wähle den USB-Stick (oder einen Ordner auf dem PC). Die Spiele kommen dort in den Ordner „" + Bibliothek.Ordnername + "“." })
            {
                if (bibliothek != null) d.SelectedPath = bibliothek.Wurzel;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                festerOrt = null;
                File.WriteAllText(OrtDatei, d.SelectedPath);
                await LadeBibliothek(d.SelectedPath);
            }
        }

        async Task Waehle()
        {
            using (var d = new OpenFileDialog { Multiselect = true, Title = "Spiele auswählen", Filter = "Amiga-Spiele (*.adf, *.lha, *.zip)|*.adf;*.lha;*.zip" })
                if (d.ShowDialog(this) == DialogResult.OK) await FuegeHinzu(d.FileNames);
        }

        /// <summary>Merkt sich die Spiele und kopiert sie gleich auf den Stick. Was nicht geht, bleibt in der Liste stehen.</summary>
        async Task FuegeHinzu(ICollection<string> pfade)
        {
            SpieleMeldung("Lese die Dateien…");
            var neu = await Task.Run(() => bibliothek.Merke(pfade));
            SendeListe();
            if (neu.Count == 0) SpieleMeldung("Keine neuen Spiele gefunden. Möglich sind .adf und .lha, auch in einem Ordner oder einer ZIP-Datei.");
            else await KopiereMitBildern(neu);
        }

        async Task KopiereMitBildern(List<Spiel> spiele)
        {
            var text = await Uebernimm(spiele);
            // Erst danach die Bilder: Ohne Internet sind die Spiele trotzdem auf dem Stick.
            var ohneBild = spiele.Where(s => !s.Neu && s.Bild == null).ToList();
            if (ohneBild.Count > 0) text += " " + await LadeBilder(ohneBild);
            bibliothek.RaeumeAuf();
            SendeListe();
            SpieleMeldung(text);
        }

        async Task<string> Uebernimm(List<Spiel> neu)
        {
            var fehler = new List<string>();
            int fertig = 0;
            foreach (var s in neu)
            {
                SpieleMeldung("Kopiere " + (fertig + fehler.Count + 1) + " von " + neu.Count + ": " + s.Name);
                try { await Task.Run(() => bibliothek.Uebernimm(s)); fertig++; SendeSpiel(s); }
                catch (Exception f) when (f is IOException || f is UnauthorizedAccessException) { fehler.Add(s.Name + ": " + f.Message); }
            }
            return (fertig == 1 ? "1 Spiel" : fertig + " Spiele") + " kopiert." + (fehler.Count > 0 ? " Nicht kopiert: " + string.Join(" ", fehler) : "");
        }

        async Task<string> LadeBilder(List<Spiel> spiele)
        {
            int gefunden = 0, nr = 0;
            foreach (var s in spiele)
            {
                SpieleMeldung("Suche Bild " + ++nr + " von " + spiele.Count + ": " + s.Name);
                try
                {
                    var t = (await Bilder.Suche(s.Name, 1)).FirstOrDefault();
                    // Nur bei gleichem Titel selbst zuordnen, ähnliche Treffer wählt der Nutzer aus.
                    if (t == null || t.Punkte < 0.9) continue;
                    await SpeichereBild(s, await Bilder.Hole(t.Art, t.Name));
                    gefunden++;
                }
                catch (Exception f) when (f is HttpRequestException || f is TaskCanceledException)
                {
                    return "Die Bildersammlung ist gerade nicht erreichbar. Klicke später auf „Fehlende Bilder laden“.";
                }
            }
            return gefunden + " von " + spiele.Count + (spiele.Count == 1 ? " Bild" : " Bildern") + " gefunden." + (gefunden < spiele.Count ? " Klicke das Spiel an, um selbst ein Bild zu suchen." : "");
        }

        async Task RichteKarussellEin()
        {
            var unpassend = bibliothek.Spiele.Where(Bibliothek.Unpassend).ToList();
            if (!Karussell.Vorhanden(bibliothek.Wurzel))
            {
                if (MessageBox.Show(this, "„OMEGA Carousel“ ist ein kostenloses Zusatzmenü eines anderen Entwicklers. Es zeigt deine Spiele mit Bildern.\n\n"
                    + "• Es ist noch eine Beta (0.9.4) und läuft mit vollen Rechten auf dem THE A1200. Benutzung auf eigene Gefahr.\n"
                    + "• Es wird von retroshop.hilverda.eu geladen (20 MB) und nach " + bibliothek.Wurzel + " kopiert.\n"
                    + "• Vorhandene Dateien werden nicht ersetzt. Dein Workbench-Start bleibt, wie er ist.\n\nJetzt laden und einrichten?",
                    Programm.Titel, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { SpieleMeldung("Karussell nicht eingerichtet."); return; }
                SpieleMeldung("Lade das Karussell und kopiere es auf den Stick. Das kann ein paar Minuten dauern…");
                await Karussell.Installiere(bibliothek.Wurzel);
            }
            Karussell.StelleBildEin(bibliothek.Wurzel);
            foreach (var s in unpassend) await Task.Run(() => bibliothek.Benenne(s, s.Name));
            SendeListe();
            SpieleMeldung("Das Karussell ist eingerichtet." + (unpassend.Count > 0 ? " Angepasst: " + string.Join(", ", unpassend.Select(s => s.Name)) + "." : ""));
        }

        async Task SucheBilder(Spiel s, string text)
        {
            SpieleMeldung("Suche Bilder für „" + text + "“…");
            treffer = await Bilder.Suche(text, 9);
            var bilder = await Task.WhenAll(treffer.Select(async t =>
            {
                try { return Convert.ToBase64String(Bilder.Jpeg(await Bilder.Hole(t.Art, t.Name), 200)); }
                catch (Exception) { return null; } // Ein einzelnes defektes Bild soll die Suche nicht abbrechen.
            }));
            Sende(new { typ = "spiele.treffer", id = s.Id, treffer = treffer.Select((t, i) => new { nr = i, name = t.Name, bild = bilder[i] }).Where(x => x.bild != null).ToArray() });
            SpieleMeldung(treffer.Count == 0 ? "Kein passendes Bild gefunden. Versuche den englischen Titel oder nimm ein eigenes Bild." : "Klicke auf das passende Bild.");
        }

        async Task EigenesBild(Spiel s)
        {
            using (var d = new OpenFileDialog { Title = "Bild auswählen", Filter = "Bilder|*.jpg;*.jpeg;*.png;*.bmp;*.gif" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                await SpeichereBild(s, Bilder.Jpeg(File.ReadAllBytes(d.FileName), 512));
                SpieleMeldung("Bild für „" + s.Name + "“ gespeichert.");
            }
        }

        async Task SpeichereBild(Spiel s, byte[] jpeg)
        {
            await Task.Run(() => bibliothek.SetzeBild(s, jpeg));
            await SendeBild(s);
        }

        async Task SendeBild(Spiel s)
        {
            if (s.Bild == null && s.NeuesBild == null) return;
            string b;
            try { b = await Task.Run(() => Convert.ToBase64String(Bilder.Jpeg(s.NeuesBild ?? File.ReadAllBytes(s.Bild), 360))); }
            catch (Exception) { return; } // Unlesbares Bild: Platzhalter stehen lassen.
            Sende(new { typ = "spiele.bild", id = s.Id, bild = b });
        }

        object Daten(Spiel s)
        {
            return new { id = s.Id, name = s.Name, eigen = s.Eigen, whd = s.Whd, neu = s.Neu, modell = s.Modell, cfg = bibliothek.CfgPfad(s) != null,
                dateien = s.Dateien.Select(Path.GetFileName).ToArray() };
        }

        void SendeSpiel(Spiel s) { Sende(new { typ = "spiele.spiel", spiel = Daten(s) }); }

        void SendeListe()
        {
            Sende(new { typ = "spiele.liste", ort = bibliothek.Wurzel, karussell = Karussell.Vorhanden(bibliothek.Wurzel), anpassen = bibliothek.Spiele.Count(Bibliothek.Unpassend), spiele = bibliothek.Spiele.Select(Daten).ToArray() });
        }
    }
}
