using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Thea1200Konfigurator
{
    sealed class Spiel
    {
        public int Id;
        public string Name;
        public bool Whd;             // .lha statt Disketten
        public bool Neu;             // ausgewählt, aber noch nicht übernommen
        public bool Eigen;           // liegt allein in seinem Ordner unter „OMEGA Games“
        public string Basis;         // Pfad ohne Endung für das Bild neben dem Spiel
        public string Modell = "";   // A500, A600, A1200, ohne, eigen
        public string Bild;          // Bilddatei neben dem Spiel
        public byte[] NeuesBild;     // geladen, aber noch nicht gespeichert
        public List<string> Dateien = new List<string>();
    }

    /// <summary>Erkennt Spiele in Dateinamen. Ohne Dateizugriff, damit es sich leicht prüfen lässt.</summary>
    static class Erkennung
    {
        static readonly Regex Diskette = new Regex(
            @"[\s_\-]*[\(\[]?\b(?:disk|disc|diskette|dsk)[\s_\-]*(\d{1,2}|[a-h])(?:[\s_]*(?:of|von|-)[\s_]*\d{1,2})?(?![a-z0-9])[\)\]]?",
            RegexOptions.IgnoreCase);
        static readonly Regex Endziffer = new Regex(@"^(.*[^\s_\-])\s*[\-_]\s*(\d{1,2})$");

        public static List<Spiel> Gruppiere(IEnumerable<string> pfade, IDictionary<string, string> whdNamen)
        {
            var spiele = new List<Spiel>();
            var disketten = new List<Tuple<string, int, string>>(); // Schlüssel, Nummer, Pfad
            var alle = pfade.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var p in alle)
            {
                var n = Path.GetFileNameWithoutExtension(p);
                if (Endung(p) == ".lha")
                {
                    string name;
                    if (whdNamen == null || !whdNamen.TryGetValue(n, out name)) name = WhdTitel(n);
                    spiele.Add(new Spiel { Name = Sauber(name), Whd = true, Dateien = { p } });
                    continue;
                }
                var ort = Path.GetDirectoryName(p) + "|";
                var m = Diskette.Match(n.Replace('_', ' '));
                if (m.Success && m.Index > 0)
                {
                    disketten.Add(Tuple.Create(ort + n.Substring(0, m.Index), Nummer(m.Groups[1].Value), p));
                    continue;
                }
                m = Endziffer.Match(n);
                // „Name-1“ zählt nur als Diskette, wenn es auch „Name-2“ gibt.
                if (m.Success && alle.Count(q => { var z = Endziffer.Match(Path.GetFileNameWithoutExtension(q));
                        return z.Success && Path.GetDirectoryName(q) == Path.GetDirectoryName(p) && z.Groups[1].Value.Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase); }) > 1)
                    disketten.Add(Tuple.Create(ort + m.Groups[1].Value, int.Parse(m.Groups[2].Value), p));
                else
                    disketten.Add(Tuple.Create(ort + n, 0, p));
            }
            foreach (var g in disketten.GroupBy(d => d.Item1, StringComparer.OrdinalIgnoreCase))
            {
                // Doppelte Nummern sind andere Fassungen desselben Spiels: eigene Einträge daraus machen.
                var fassungen = new List<SortedDictionary<int, string>>();
                foreach (var d in g.OrderBy(d => d.Item3.Length)) // „(Disk 1)“ vor „(Disk 1)[a]“
                {
                    var f = fassungen.FirstOrDefault(x => !x.ContainsKey(d.Item2));
                    if (f == null) fassungen.Add(f = new SortedDictionary<int, string>());
                    f[d.Item2] = d.Item3;
                }
                for (int i = 0; i < fassungen.Count; i++)
                {
                    var s = new Spiel { Name = Titel(g.Key.Substring(g.Key.LastIndexOf('|') + 1)), Dateien = fassungen[i].Values.ToList() };
                    if (i > 0) s.Name += " (" + (i + 1) + ")";
                    s.Modell = Modell(string.Join(" ", s.Dateien.Select(Path.GetFileNameWithoutExtension)));
                    spiele.Add(s);
                }
            }
            return spiele.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static string Endung(string p) { return Path.GetExtension(p).ToLowerInvariant(); }

        static int Nummer(string s)
        {
            int n;
            return int.TryParse(s, out n) ? n : char.ToLowerInvariant(s[0]) - 'a' + 1;
        }

        public static string Modell(string name)
        {
            return Regex.IsMatch(name, @"(?<![A-Za-z])(AGA|A1200|A4000|CD32)(?![A-Za-z])", RegexOptions.IgnoreCase) ? "A1200" : "A500";
        }

        public static string Titel(string n)
        {
            var t = Regex.Replace(n.Replace('_', ' '), @"\([^)]*\)|\[[^\]]*\]", " ");
            t = Regex.Replace(t, @"[\(\[].*$", "");
            t = Regex.Replace(t, @"\s+v\d+(\.\d+)*[a-z]?\s*$", "", RegexOptions.IgnoreCase);
            t = Sauber(t);
            return t == "" ? Sauber(n) : t;
        }

        /// <summary>„TurricanII_v1.3_AGA_0123“ wird zu „Turrican II“.</summary>
        static string WhdTitel(string n)
        {
            var t = Regex.Replace(n, @"_v\d.*$", "", RegexOptions.IgnoreCase).Replace('_', ' ');
            t = Regex.Replace(t, @"(?<=[a-z])(?=[A-Z0-9])|(?<=[A-Z])(?=[A-Z][a-z])", " ");
            return Sauber(t);
        }

        /// <summary>Macht aus einem Titel einen Namen, der auch als Datei- und Ordnername taugt.</summary>
        public static string Sauber(string t)
        {
            t = t.Replace(":", " -");
            foreach (var c in Path.GetInvalidFileNameChars()) t = t.Replace(c, ' ');
            t = Regex.Replace(t, @"\s+", " ").Trim(' ', '.', '-');
            if (Regex.IsMatch(t, @"^(con|prn|aux|nul|com\d|lpt\d)$", RegexOptions.IgnoreCase)) t += " Spiel";
            return t.Length > 80 ? t.Substring(0, 80).TrimEnd(' ', '.', '-') : t;
        }
    }

    /// <summary>Die Spiele auf dem Stick.</summary>
    sealed class Bibliothek
    {
        // Diesen Ordner versteht auch das Zusatzmenü „OMEGA Carousel“.
        public const string Ordnername = "OMEGA Games";
        public readonly string Wurzel;
        public List<Spiel> Spiele = new List<Spiel>();
        int naechste = 1;
        Dictionary<string, string> whdNamen;

        public Bibliothek(string wurzel) { Wurzel = wurzel; }
        string Ziel { get { return Path.Combine(Wurzel, Ordnername); } }

        public Spiel Finde(int id) { return Spiele.First(s => s.Id == id); }

        public Dictionary<string, string> WhdNamen()
        {
            if (whdNamen != null) return whdNamen;
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var x = Path.Combine(Wurzel, @"THEA1200\whdboot\game-data\whdload_db.xml");
            if (File.Exists(x))
                foreach (Match m in Regex.Matches(File.ReadAllText(x), "<game filename=\"([^\"]+)\"[^>]*>\\s*<name>([^<]+)</name>"))
                    d[WebUtility.HtmlDecode(m.Groups[1].Value)] = WebUtility.HtmlDecode(m.Groups[2].Value);
            return whdNamen = d;
        }

        /// <summary>Liest vorhandene Spiele neu ein. Noch nicht übernommene bleiben in der Liste.</summary>
        public void Lade()
        {
            var alt = Spiele.Where(s => !s.Neu).ToDictionary(s => s.Dateien[0], s => s.Id, StringComparer.OrdinalIgnoreCase);
            var liste = Spiele.Where(s => s.Neu).ToList();
            var gefunden = new List<Spiel>();
            Sammle(Wurzel, gefunden, false);
            foreach (var o in new[] { "Games", "Programs", "Demos" }.Select(n => Path.Combine(Wurzel, n)).Where(Directory.Exists)) Sammle(o, gefunden, false);
            if (Directory.Exists(Ziel))
            {
                Sammle(Ziel, gefunden, false);
                foreach (var o in Directory.GetDirectories(Ziel)) Sammle(o, gefunden, true);
            }
            foreach (var s in gefunden)
            {
                int id;
                s.Id = alt.TryGetValue(s.Dateien[0], out id) ? id : naechste++;
            }
            liste.AddRange(gefunden.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase));
            Spiele = liste;
        }

        void Sammle(string ordner, List<Spiel> liste, bool eigenerOrdner)
        {
            var dateien = Directory.GetFiles(ordner).Where(p => !Path.GetFileName(p).StartsWith(".") && !Path.GetFileName(p).StartsWith("OMEGA Carousel")).ToList();
            var spiele = Erkennung.Gruppiere(dateien.Where(p => Erkennung.Endung(p) == ".adf" || Erkennung.Endung(p) == ".lha"), WhdNamen());
            foreach (var s in spiele)
            {
                var erste = s.Dateien[0];
                s.Basis = Path.Combine(ordner, Path.GetFileNameWithoutExtension(erste));
                s.Eigen = eigenerOrdner && spiele.Count == 1;
                if (s.Eigen) s.Name = Path.GetFileName(ordner);
                if (!s.Whd && (s.Dateien.Count > 1 || s.Eigen))
                {
                    var liste3 = dateien.Where(p => Erkennung.Endung(p) == ".m3u").ToList();
                    var gleich = liste3.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).Equals(s.Name, StringComparison.OrdinalIgnoreCase));
                    if (gleich == null && s.Eigen) gleich = liste3.FirstOrDefault();
                    if (gleich != null) s.Basis = Path.Combine(ordner, Path.GetFileNameWithoutExtension(gleich));
                    else s.Basis = Path.Combine(ordner, s.Name);
                }
                s.Bild = new[] { ".jpg", ".png" }.Select(e => s.Basis + e).FirstOrDefault(File.Exists);
                if (s.Bild == null && s.Eigen)
                    s.Bild = dateien.FirstOrDefault(p => Erkennung.Endung(p) == ".jpg" || Erkennung.Endung(p) == ".png");
                if (!s.Whd)
                {
                    var cfg = CfgPfad(s);
                    s.Modell = "ohne";
                    if (cfg != null)
                    {
                        var t = File.ReadAllText(cfg);
                        // Startdateien für das echte Laufwerk sind keine Spiele.
                        if (Regex.IsMatch(t, @"^floppy0type=([89]|\d\d)", RegexOptions.Multiline)) continue;
                        s.Modell = new[] { "A500", "A600", "A1200" }.FirstOrDefault(m => Konfiguration(m, s.Dateien) == t) ?? "eigen";
                    }
                }
                liste.Add(s);
            }
        }

        static readonly string Entpackt = Path.Combine(Path.GetTempPath(), "THEA1200-Konfigurator-" + Process.GetCurrentProcess().Id);

        /// <summary>Holt die Spiele aus einem ZIP in einen Zwischenordner auf dem PC.</summary>
        static IEnumerable<string> Entpacke(string zip)
        {
            var liste = new List<string>();
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries.Where(e => Erkennung.Endung(e.Name) == ".adf" || Erkennung.Endung(e.Name) == ".lha"))
                {
                    // Je Datei ein Unterordner im ZIP: gleiche Namen aus verschiedenen Ordnern nicht vermischen.
                    var ordner = Path.Combine(Entpackt, Path.GetFileName(zip), Erkennung.Sauber(Path.GetDirectoryName(e.FullName)));
                    Directory.CreateDirectory(ordner);
                    var ziel = Path.Combine(ordner, e.Name);
                    e.ExtractToFile(ziel, true);
                    liste.Add(ziel);
                }
            return liste;
        }

        /// <summary>Entfernt entpackte Dateien, sobald kein wartendes Spiel sie mehr braucht.</summary>
        public void RaeumeAuf()
        {
            if (!Spiele.Any(s => s.Neu) && Directory.Exists(Entpackt)) Directory.Delete(Entpackt, true);
        }

        public List<Spiel> Merke(IEnumerable<string> pfade)
        {
            var bekannt = new HashSet<string>(Spiele.SelectMany(s => s.Dateien), StringComparer.OrdinalIgnoreCase);
            var dateien = new List<string>();
            foreach (var p in pfade)
                if (Directory.Exists(p)) dateien.AddRange(Directory.GetFiles(p, "*", SearchOption.AllDirectories));
                else dateien.Add(p);
            dateien = dateien.SelectMany(p => Erkennung.Endung(p) == ".zip" ? Entpacke(p) : new[] { p }).ToList();
            var neu = Erkennung.Gruppiere(dateien.Where(p => !bekannt.Contains(p) && (Erkennung.Endung(p) == ".adf" || Erkennung.Endung(p) == ".lha")), WhdNamen());
            foreach (var s in neu) { s.Id = naechste++; s.Neu = true; }
            Spiele.InsertRange(0, neu);
            return neu;
        }

        /// <summary>„AGA“ im Namen sagt auch dem OMEGA Carousel, dass es einen Amiga 1200 nehmen soll.</summary>
        static string Zielname(Spiel s, string name)
        {
            name = Erkennung.Sauber(name);
            if (name == "") throw new IOException("Der Name fehlt.");
            if (s.Whd) return name;
            if (s.Modell == "A1200") return Regex.IsMatch(name, "AGA|1200") ? name : name + " (AGA)";
            return s.Modell == "A500" || s.Modell == "A600" ? Regex.Replace(name, @"\s*\(AGA\)$", "") : name;
        }

        /// <summary>Kopiert ein neues Spiel in seinen eigenen Ordner. Vorhandenes wird nie überschrieben.</summary>
        public void Uebernimm(Spiel s)
        {
            var name = Zielname(s, s.Name);
            var ordner = Path.Combine(Ziel, name);
            if (Directory.Exists(ordner)) throw new IOException("„" + name + "“ gibt es auf dem Stick schon. Ändere den Namen.");
            // Erst in einen Zwischenordner, damit nach einem Abbruch kein halbes Spiel in der Liste steht.
            var zwischen = Path.Combine(Wurzel, "~" + name + ".kopie");
            if (Directory.Exists(zwischen)) Directory.Delete(zwischen, true);
            Directory.CreateDirectory(zwischen);
            try
            {
                var neu = new List<string>();
                for (int i = 0; i < s.Dateien.Count; i++)
                {
                    // WHDLoad-Archive behalten ihren Namen, denn daran erkennt das Gerät das Spiel.
                    // Auch einzelne Disketten heißen „-1“: Eine .adf mit gleichnamiger .cfg zeigt OMEGA Carousel nicht bei den Spielen.
                    var n = s.Whd ? Path.GetFileName(s.Dateien[i]) : name + "-" + (i + 1) + ".adf";
                    var ziel = Path.Combine(zwischen, n);
                    File.Copy(s.Dateien[i], ziel);
                    File.SetAttributes(ziel, FileAttributes.Normal);
                    neu.Add(Path.Combine(ordner, n));
                }
                var basis = s.Whd ? Path.GetFileNameWithoutExtension(neu[0]) : name;
                if (s.NeuesBild != null) File.WriteAllBytes(Path.Combine(zwischen, basis + ".jpg"), s.NeuesBild);
                Directory.CreateDirectory(Ziel);
                Directory.Move(zwischen, ordner);
                s.Dateien = neu;
                s.Name = name;
                s.Basis = Path.Combine(ordner, basis);
                if (s.NeuesBild != null) s.Bild = s.Basis + ".jpg";
                s.NeuesBild = null;
                s.Neu = false;
                s.Eigen = true;
                if (!s.Whd) SchreibeStart(s, s.Modell == "ohne" ? null : Konfiguration(s.Modell, neu));
            }
            catch
            {
                if (Directory.Exists(zwischen)) Directory.Delete(zwischen, true);
                throw;
            }
        }

        /// <summary>
        /// Pfad ohne Endung für .m3u und .cfg. Beides liegt direkt unter „OMEGA Games“ und nicht im Ordner des Spiels:
        /// Mit einer .cfg im Ordner zeigt OMEGA Carousel das Spiel ohne Bild und nur mit dem Dateinamen an.
        /// </summary>
        public string Start(Spiel s) { return s.Eigen && !s.Whd ? Path.Combine(Ziel, s.Name) : s.Basis; }

        static IEnumerable<string> CfgImOrdner(Spiel s)
        {
            return s.Eigen && !s.Whd ? Directory.GetFiles(Path.GetDirectoryName(s.Dateien[0])).Where(p => Erkennung.Endung(p) == ".cfg") : new string[0];
        }

        /// <summary>Die geltende Konfiguration oder null. Bis Version 1.2.0 lag sie im Ordner des Spiels.</summary>
        public string CfgPfad(Spiel s)
        {
            if (s.Neu) return null;
            var cfg = Start(s) + ".cfg";
            return File.Exists(cfg) ? cfg : CfgImOrdner(s).FirstOrDefault();
        }

        void SchreibeStart(Spiel s, string cfg)
        {
            var zeilen = s.Dateien.Select(d => s.Name + "/" + Path.GetFileName(d));
            Schreibe(Start(s) + ".m3u", string.Join("\n", zeilen) + "\n");
            if (cfg != null) Schreibe(Start(s) + ".cfg", cfg);
        }

        static string LiesText(string pfad)
        {
            var b = File.ReadAllBytes(pfad);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(1252).GetString(b); }
        }

        static void Schreibe(string pfad, string t) { Ablage.Schreibe(pfad, new UTF8Encoding(false).GetBytes(t)); }

        /// <summary>Ablage bis Version 1.2.0, bei der OMEGA Carousel kein Bild zeigt.</summary>
        public static bool Unpassend(Spiel s)
        {
            return CfgImOrdner(s).Any();
        }

        /// <summary>Benennt ein Spiel auf dem Stick samt allen zugehörigen Dateien um.</summary>
        public void Benenne(Spiel s, string neuerName)
        {
            if (!s.Eigen) throw new IOException("Umbenennen geht nur bei Spielen im Ordner „" + Ordnername + "“.");
            var name = Zielname(s, neuerName);
            string alt = Path.GetDirectoryName(s.Dateien[0]), ordner = Path.Combine(Ziel, name);
            bool gleich = alt.Equals(ordner, StringComparison.OrdinalIgnoreCase);
            if (!gleich && Directory.Exists(ordner)) throw new IOException("„" + name + "“ gibt es auf dem Stick schon.");
            string cfg = null;
            var weg = new List<string>();
            if (!s.Whd)
            {
                var basis = Path.Combine(alt, name);
                var hier = s.Dateien.Select((d, i) => basis + "-" + (i + 1) + ".adf").ToList();
                var begleiter = new[] { ".jpg", ".png", ".nfo" }.Where(e => File.Exists(s.Basis + e)).ToList();
                var belegt = hier.Except(s.Dateien, StringComparer.OrdinalIgnoreCase)
                    .Concat(begleiter.Select(e => basis + e).Where(p => !basis.Equals(s.Basis, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(File.Exists);
                if (belegt != null) throw new IOException("„" + Path.GetFileName(belegt) + "“ ist im Ordner des Spiels schon vorhanden.");
                var dort = hier.Select(p => Path.Combine(ordner, Path.GetFileName(p))).ToList();

                if (s.Modell == "eigen")
                {
                    // Eigene Einstellungen erhalten und nur die Pfade anpassen.
                    cfg = LiesText(CfgPfad(s));
                    for (int i = 0; i < dort.Count; i++) cfg = cfg.Replace(Geraetepfad(s.Dateien[i]), Geraetepfad(dort[i]));
                }
                else if (s.Modell != "ohne") cfg = Konfiguration(s.Modell, dort);
                // Danach überflüssig: die bisherige Playlist und Konfiguration.
                weg.AddRange(new[] { Start(s) + ".cfg", Start(s) + ".m3u" }.Where(File.Exists));
                if (Unpassend(s)) weg.AddRange(Directory.GetFiles(alt).Where(p => Erkennung.Endung(p) == ".cfg" || Erkennung.Endung(p) == ".m3u").Select(p => Path.Combine(ordner, Path.GetFileName(p))));

                // Erst alle auf Zwischennamen, damit sich vertauschte Nummern nicht in die Quere kommen.
                foreach (var d in s.Dateien) File.Move(d, d + ".teil");
                for (int i = 0; i < hier.Count; i++) File.Move(s.Dateien[i] + ".teil", hier[i]);
                foreach (var e in begleiter) if (s.Basis != basis) File.Move(s.Basis + e, basis + e);
                if (s.Bild != null && Path.ChangeExtension(s.Bild, null) == s.Basis) s.Bild = basis + Path.GetExtension(s.Bild);
                s.Dateien = hier;
                s.Basis = basis;
            }
            if (alt != ordner)
            {
                // Nur Groß-/Kleinschreibung zu ändern geht unter Windows bloß über einen Umweg.
                if (gleich) { Directory.Move(alt, alt + ".teil"); Directory.Move(alt + ".teil", ordner); }
                else Directory.Move(alt, ordner);
            }
            s.Dateien = s.Dateien.Select(d => Path.Combine(ordner, Path.GetFileName(d))).ToList();
            s.Basis = Path.Combine(ordner, Path.GetFileName(s.Basis));
            if (s.Bild != null) s.Bild = Path.Combine(ordner, Path.GetFileName(s.Bild));
            s.Name = name;
            if (s.Whd) return;
            // Gleicher Name in anderer Schreibweise: vorher löschen, sonst behielte Windows die alte.
            foreach (var p in weg.Where(p => Path.ChangeExtension(p, null).Equals(Start(s), StringComparison.OrdinalIgnoreCase))) File.Delete(p);
            SchreibeStart(s, cfg);
            foreach (var p in weg.Where(p => !Path.ChangeExtension(p, null).Equals(Start(s), StringComparison.OrdinalIgnoreCase))) File.Delete(p);
        }

        public void SetzeModell(Spiel s, string modell)
        {
            var cfg = CfgPfad(s);
            // Nur selbst bearbeitete Einstellungen aufbewahren, die eigenen lassen sich jederzeit neu erzeugen.
            if (cfg != null && s.Modell == "eigen" && modell != "eigen") Ablage.Sichere(cfg);
            s.Modell = modell;
            if (s.Neu) return;
            if (s.Eigen) Benenne(s, s.Name);
            else if (modell == "ohne") File.Delete(s.Basis + ".cfg");
            else Text(s.Basis + ".cfg", Konfiguration(modell, s.Dateien));
        }

        public void SetzeBild(Spiel s, byte[] jpeg)
        {
            if (s.Neu) { s.NeuesBild = jpeg; return; }
            var ziel = s.Basis + ".jpg";
            File.WriteAllBytes(ziel, jpeg);
            s.Bild = ziel;
        }

        static void Text(string pfad, string t) { File.WriteAllText(pfad, t, new UTF8Encoding(false)); }

        public string Konfiguration(string modell, List<string> disketten)
        {
            const string kick = "kickstart_rom_file=/tmp/mnt/usb0/THEA1200/Kickstarts/";
            var z = new List<string> { "; Spiel von Diskettendatei, erstellt mit THE A1200 Konfigurator" };
            if (modell == "A500")
                z.AddRange(new[] { "manhattan.amiga_model=A500R130", kick + "kick34005.A500", "chipmem_size=1", "bogomem_size=2" });
            else if (modell == "A600")
                z.AddRange(new[] { "manhattan.amiga_model=", "chipset=ecs", "cpu_model=68000", "cpu_24bit_addressing=true", "cachesize=0", kick + "kick37350.A600", "chipmem_size=2", "bogomem_size=0" });
            else
                z.AddRange(new[] { "manhattan.amiga_model=", "chipset=aga", "cpu_model=68020", "cpu_24bit_addressing=true", "cachesize=0", kick + "kick40068.A1200", "chipmem_size=4", "bogomem_size=0" });
            z.AddRange(new[] { "fastmem_size=0", "z3mem_size=0", "nr_floppies=" + Math.Min(2, disketten.Count) });
            z.Add("floppy0=" + Geraetepfad(disketten[0]));
            z.Add("floppy0type=0");
            z.Add("floppy1=" + (disketten.Count > 1 ? Geraetepfad(disketten[1]) : ""));
            z.Add("floppy1type=" + (disketten.Count > 1 ? "0" : "-1"));
            if (disketten.Count > 1)
                for (int i = 0; i < Math.Min(20, disketten.Count); i++) z.Add("diskimage" + i + "=" + Geraetepfad(disketten[i]));
            z.AddRange(new[] { "floppy_speed=100", "use_gui=no", "amiberry.ignore_gui=no", "amiberry.open_gui=F10",
                "joyport0mode=mousenowheel", "joyportname0=MOUSE0", "joyport1mode=djoy", "joyportname1=JOY0", "input.mouse_speed=100", "" });
            return string.Join("\n", z);
        }

        string Geraetepfad(string p)
        {
            return "/tmp/mnt/usb0/" + p.Substring(Wurzel.TrimEnd('\\').Length + 1).Replace('\\', '/');
        }
    }

    static class Ablage
    {
        /// <summary>Schreibt die Datei und bewahrt eine vorhandene, andere Fassung als .bak auf.</summary>
        public static string Schreibe(string pfad, byte[] daten)
        {
            string sicherung = null;
            if (File.Exists(pfad) && !File.ReadAllBytes(pfad).SequenceEqual(daten)) sicherung = Sichere(pfad);
            File.WriteAllBytes(pfad, daten);
            return sicherung;
        }

        public static string Sichere(string pfad)
        {
            string sicherung;
            int n = 1;
            do sicherung = pfad + ".bak" + (n == 1 ? "" : n.ToString()); while (File.Exists(sicherung) && ++n > 0);
            File.Copy(pfad, sicherung);
            return sicherung;
        }
    }

    /// <summary>Sucht Bilder in der freien Sammlung des Projekts libretro.</summary>
    static class Bilder
    {
        const string Quelle = "https://thumbnails.libretro.com/Commodore%20-%20Amiga/";
        static readonly string[] Arten = { "Named_Boxarts", "Named_Titles", "Named_Snaps" };
        static readonly HttpClient netz = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        static List<Tuple<string, string>> index; // Art, Name

        public sealed class Treffer { public string Art, Name; public double Punkte; }

        static async Task<List<Tuple<string, string>>> Index()
        {
            if (index != null) return index;
            var liste = new List<Tuple<string, string>>();
            Directory.CreateDirectory(Programm.Datenordner);
            foreach (var art in Arten)
            {
                var cache = Path.Combine(Programm.Datenordner, "bilder-" + art + ".txt");
                string[] namen = null;
                bool frisch = File.Exists(cache) && File.GetLastWriteTimeUtc(cache) > DateTime.UtcNow.AddDays(-14);
                if (!frisch)
                    try
                    {
                        var html = await netz.GetStringAsync(Quelle + art + "/");
                        namen = Regex.Matches(html, "href=\"([^\"/]+)\\.png\"").Cast<Match>().Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).ToArray();
                        if (namen.Length > 0) File.WriteAllLines(cache, namen); else namen = null;
                    }
                    catch (Exception f) when ((f is HttpRequestException || f is TaskCanceledException) && File.Exists(cache)) { }
                liste.AddRange((namen ?? File.ReadAllLines(cache)).Select(n => Tuple.Create(art, n)));
            }
            return index = liste;
        }

        public static async Task<List<Treffer>> Suche(string name, int anzahl)
        {
            var alle = await Index();
            return await Task.Run(() => alle.Select(t => new Treffer { Art = t.Item1, Name = t.Item2, Punkte = Vergleiche(name, t.Item2) })
                .Where(t => t.Punkte > 0.35)
                .OrderByDescending(t => Math.Round(t.Punkte, 2)).ThenBy(t => Array.IndexOf(Arten, t.Art)).ThenBy(t => t.Name.Length)
                .Take(anzahl).ToList());
        }

        public static async Task<byte[]> Hole(string art, string name)
        {
            if (!Arten.Contains(art)) throw new ArgumentException("Unbekannte Bildart.");
            return Jpeg(await netz.GetByteArrayAsync(Quelle + art + "/" + Uri.EscapeDataString(name) + ".png"), 512);
        }

        public static byte[] Jpeg(byte[] daten, int groesse)
        {
            using (var ein = new MemoryStream(daten))
            using (var b = Image.FromStream(ein))
            {
                double f = Math.Min(1.0, (double)groesse / Math.Max(b.Width, b.Height));
                using (var z = new Bitmap(Math.Max(1, (int)(b.Width * f)), Math.Max(1, (int)(b.Height * f)), PixelFormat.Format24bppRgb))
                using (var aus = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(z))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(b, 0, 0, z.Width, z.Height);
                    }
                    using (var p = new EncoderParameters(1))
                    {
                        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                        z.Save(aus, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), p);
                    }
                    return aus.ToArray();
                }
            }
        }

        static readonly Dictionary<string, string> Roemisch = new Dictionary<string, string>
            { { "ii", "2" }, { "iii", "3" }, { "iv", "4" }, { "v", "5" }, { "vi", "6" }, { "vii", "7" }, { "viii", "8" }, { "ix", "9" } };

        static string Norm(string t)
        {
            t = Regex.Replace(t, @"\([^)]*\)|\[[^\]]*\]", " ").ToLowerInvariant().Replace("&", " and ").Replace("'", "");
            t = new string(t.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return string.Concat(Regex.Split(t, "[^a-z0-9]+").Where(w => w != "" && w != "the" && w != "aga" && w != "ecs" && w != "cd32")
                .Select(w => Roemisch.ContainsKey(w) ? Roemisch[w] : w));
        }

        static string Haupttitel(string t) { return Regex.Split(t, @"\s+-\s+")[0]; }

        /// <summary>1 = gleicher Titel, ab 0,9 = gleicher Haupttitel, darunter nur ähnlich.</summary>
        public static double Vergleiche(string gesucht, string kandidat)
        {
            string a = Norm(gesucht), b = Norm(kandidat);
            if (a == "" || b == "") return 0;
            if (a == b) return 1;
            if (a == Norm(Haupttitel(kandidat))) return 0.95;
            if (Norm(Haupttitel(gesucht)) == b) return 0.9;
            var pa = Paare(a); var pb = Paare(b);
            int gemeinsam = pa.Sum(p => { int n; return pb.TryGetValue(p.Key, out n) ? Math.Min(n, p.Value) : 0; });
            double aehnlich = 2.0 * gemeinsam / Math.Max(1, pa.Values.Sum() + pb.Values.Sum());
            if (a.Length > 3 && b.Contains(a)) aehnlich = Math.Max(aehnlich, 0.8);
            return aehnlich * 0.85;
        }

        static Dictionary<string, int> Paare(string s)
        {
            return Enumerable.Range(0, Math.Max(0, s.Length - 1)).Select(i => s.Substring(i, 2)).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        }
    }
}
