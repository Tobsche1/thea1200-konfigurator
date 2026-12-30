using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Thea1200Konfigurator
{
    static class Programm
    {
        public const string Titel = "THE A1200 Konfigurator";
        public static readonly string Datenordner = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "THEA1200-Konfigurator");
        public static Version Version { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
        public static string VersionText { get { return Version.ToString(3); } }

        [STAThread]
        static void Main(string[] args)
        {
            // Die WebView2-Bibliotheken stecken in der EXE, damit es bei einer einzigen Datei bleibt.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                using (var r = Ressource(new AssemblyName(e.Name).Name + ".dll"))
                    return r == null ? null : Assembly.Load(Lies(r));
            };
            Start(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Start(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Aktualisierung.RaeumeAuf();
            Application.Run(new Fenster(args.Contains("--update"), args.Where(a => a.StartsWith("--ort=")).Select(a => a.Substring(6)).FirstOrDefault()));
        }

        public static Stream Ressource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        public static byte[] Lies(Stream s)
        {
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
    }

    sealed partial class Fenster : Form
    {
        readonly WebView2 ansicht = new WebView2 { Dock = DockStyle.Fill };
        readonly bool sofortAktualisieren;
        string festerOrt; // --ort=Ordner: statt des Sticks verwenden, etwa zum Testen
        bool darfSchliessen, sucheLaeuft;

        public Fenster(bool sofort, string ort)
        {
            festerOrt = ort;
            sofortAktualisieren = sofort;
            Text = Programm.Titel;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Color.FromArgb(0x54, 0x65, 0x8a);
            StartPosition = FormStartPosition.CenterScreen;
            var platz = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(platz.Width, LogicalToDeviceUnits(1280)), Math.Min(platz.Height, LogicalToDeviceUnits(900)));
            MinimumSize = new Size(480, 400);
            Controls.Add(ansicht);
            Load += async (s, e) => await Lade();
            FormClosing += Schliesse;
        }

        async Task Lade()
        {
            try
            {
                var lader = Path.Combine(Programm.Datenordner, "lader");
                Directory.CreateDirectory(lader);
                var ziel = Path.Combine(lader, "WebView2Loader.dll");
                using (var r = Programm.Ressource("WebView2Loader.dll"))
                {
                    var neu = Programm.Lies(r);
                    if (!File.Exists(ziel) || !File.ReadAllBytes(ziel).SequenceEqual(neu)) File.WriteAllBytes(ziel, neu);
                }
                CoreWebView2Environment.SetLoaderDllFolderPath(lader);
                var umgebung = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Programm.Datenordner, "ansicht"));
                await ansicht.EnsureCoreWebView2Async(umgebung);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(this, "Auf diesem PC fehlt die „Microsoft Edge WebView2 Runtime“. Installiere sie kostenlos von der Microsoft-Seite und starte das Programm danach neu.",
                    Programm.Titel, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            catch (Exception f)
            {
                MessageBox.Show(this, "Das Programm konnte nicht starten:\n\n" + f.Message, Programm.Titel, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
                return;
            }
            var kern = ansicht.CoreWebView2;
            kern.Settings.AreDevToolsEnabled = false;
            kern.Settings.AreBrowserAcceleratorKeysEnabled = false;
            kern.Settings.IsStatusBarEnabled = false;
            kern.NewWindowRequested += (s, e) => e.Handled = true;
            bool erste = true;
            // Nur die eingebaute Seite anzeigen, nie eine andere.
            kern.NavigationStarting += (s, e) => { if (erste) erste = false; else e.Cancel = true; };
            kern.WebMessageReceived += Nachricht;
            using (var r = Programm.Ressource("konfigurator.html"))
            using (var t = new StreamReader(r, System.Text.Encoding.UTF8))
                kern.NavigateToString(t.ReadToEnd());
        }

        void Sende(object o)
        {
            if (!IsDisposed && ansicht.CoreWebView2 != null)
                ansicht.CoreWebView2.PostWebMessageAsJson(new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }.Serialize(o));
        }

        async void Nachricht(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            var m = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 }.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
            var typ = (string)m["typ"];
            if (typ.StartsWith("spiele."))
            {
                var dateien = e.AdditionalObjects;
                BeginInvoke((Action)(async () => await SpieleNachricht(typ, m, dateien)));
                return;
            }
            switch (typ)
            {
                case "bereit":
                    Sende(new { typ = "version", version = Programm.VersionText });
                    await SucheUpdate(false);
                    break;
                case "update":
                    await SucheUpdate(true);
                    break;
                case "speichern":
                    // Erst die Nachricht abschließen, dann den Dialog öffnen (WebView2 erlaubt keine Dialoge im Ereignis).
                    BeginInvoke((Action)(() => Speichere((string)m["name"], Convert.FromBase64String((string)m["daten"]), m["ordner"] as string)));
                    break;
            }
        }

        void Speichere(string name, byte[] daten, string ordner)
        {
            try
            {
                var endung = Path.GetExtension(name);
                using (var d = new SaveFileDialog())
                {
                    d.FileName = name;
                    d.Filter = "Datei für THE A1200 (*" + endung + ")|*" + endung;
                    d.OverwritePrompt = true;
                    var stick = ordner != null && Directory.Exists(ordner) ? ordner : festerOrt ?? FindeStick();
                    if (stick != null) d.InitialDirectory = stick;
                    if (d.ShowDialog(this) != DialogResult.OK)
                    {
                        Sende(new { typ = "gespeichert", ok = false, text = "Nicht gespeichert." });
                        return;
                    }
                    var sicherung = Ablage.Schreibe(d.FileName, daten);
                    var text = "„" + Path.GetFileName(d.FileName) + "“ gespeichert.";
                    if (sicherung != null) text += " Die alte Fassung heißt jetzt „" + Path.GetFileName(sicherung) + "“.";
                    if (!string.Equals(Path.GetFileName(d.FileName), name, StringComparison.OrdinalIgnoreCase))
                        text += " Achtung: Der Name weicht von „" + name + "“ ab.";
                    Sende(new { typ = "gespeichert", ok = true, text });
                }
            }
            catch (Exception f)
            {
                Sende(new { typ = "gespeichert", ok = false, text = "Speichern fehlgeschlagen: " + f.Message });
            }
        }

        static string FindeStick()
        {
            foreach (var l in DriveInfo.GetDrives())
                try
                {
                    if (l.DriveType == DriveType.Removable && l.IsReady && Directory.Exists(Path.Combine(l.Name, "THEA1200"))) return l.Name;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            return null;
        }

        async Task SucheUpdate(bool vonHand)
        {
            if (sucheLaeuft || spieleBeschaeftigt) return;
            sucheLaeuft = true;
            try
            {
                if (vonHand) Sende(new { typ = "meldung", text = "Suche nach Updates…" });
                var neu = await Aktualisierung.Suche();
                if (neu == null)
                {
                    if (vonHand) Sende(new { typ = "meldung", text = "Du hast die neueste Version (" + Programm.VersionText + ")." });
                    return;
                }
                if (!sofortAktualisieren)
                {
                    var frage = "Version " + neu.Version + " ist verfügbar. Du hast " + Programm.VersionText + ".\n\n" + neu.Neues + "\n\nJetzt aktualisieren? Das Programm startet danach neu.";
                    if (await Ungespeichert()) frage += "\n\nAchtung: Deine nicht gespeicherten Änderungen gehen dabei verloren.";
                    if (MessageBox.Show(this, frage, Programm.Titel, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        Sende(new { typ = "meldung", text = "Update nicht installiert." });
                        return;
                    }
                }
                Sende(new { typ = "meldung", text = "Version " + neu.Version + " wird geladen…" });
                await Aktualisierung.Installiere(neu);
                darfSchliessen = true;
                Close();
            }
            catch (Exception f)
            {
                // Beim automatischen Suchen (etwa ohne Internet) nicht stören.
                if (vonHand || !(f is HttpRequestException || f is TaskCanceledException))
                    Sende(new { typ = "meldung", text = "Update nicht möglich: " + (f.InnerException ?? f).Message });
            }
            finally { sucheLaeuft = false; }
        }

        async Task<bool> Ungespeichert()
        {
            return ansicht.CoreWebView2 != null && await ansicht.CoreWebView2.ExecuteScriptAsync("geaendert") == "true";
        }

        async void Schliesse(object sender, FormClosingEventArgs e)
        {
            if (spieleBeschaeftigt && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                SpieleMeldung("Warte kurz, bis der laufende Vorgang fertig ist.");
                return;
            }
            if (darfSchliessen || ansicht.CoreWebView2 == null || e.CloseReason == CloseReason.WindowsShutDown) return;
            e.Cancel = true;
            if (await Ungespeichert() && MessageBox.Show(this, "Deine Änderungen sind noch nicht gespeichert. Trotzdem beenden?",
                    Programm.Titel, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            darfSchliessen = true;
            Close();
        }
    }

    sealed class NeueVersion
    {
        public Version Version;
        public string Sha256, Neues;
    }

    static class Aktualisierung
    {
#if TESTQUELLE
        const string Quelle = "http://127.0.0.1:8765/";
#else
        const string Quelle = "https://github.com/Tobsche1/thea1200-konfigurator/releases/latest/download/";
#endif
        const string Dateiname = "THEA1200-Konfigurator.exe";

        static HttpClient Netz()
        {
            var n = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            n.DefaultRequestHeaders.UserAgent.ParseAdd("thea1200-konfigurator");
            return n;
        }

        /// <summary>Liefert die neuere Version oder null, wenn diese hier aktuell ist.</summary>
        public static async Task<NeueVersion> Suche()
        {
            string text;
            using (var n = Netz()) text = await n.GetStringAsync(Quelle + "version.json");
            var j = new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(text);
            var v = Version.Parse(j["version"]);
            if (!Regex.IsMatch(j["sha256"], "^[0-9a-f]{64}$")) throw new InvalidDataException("Die Versionsangabe ist beschädigt.");
            v = new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
            var hier = Programm.Version;
            if (v <= new Version(hier.Major, hier.Minor, hier.Build)) return null;
            string neues;
            j.TryGetValue("neues", out neues);
            return new NeueVersion { Version = v, Sha256 = j["sha256"], Neues = neues ?? "" };
        }

        public static async Task Installiere(NeueVersion neu)
        {
            byte[] daten;
            using (var n = Netz()) daten = await n.GetByteArrayAsync(Quelle + Dateiname);
            using (var h = SHA256.Create())
                if (BitConverter.ToString(h.ComputeHash(daten)).Replace("-", "").ToLowerInvariant() != neu.Sha256)
                    throw new InvalidDataException("Die geladene Datei ist unvollständig oder verändert. Es wurde nichts ersetzt.");

            string exe = Application.ExecutablePath, frisch = exe + ".neu", alt = exe + ".alt";
            File.WriteAllBytes(frisch, daten);
            if (File.Exists(alt)) File.Delete(alt);
            // Windows erlaubt es, eine laufende EXE umzubenennen, aber nicht, sie zu überschreiben.
            File.Move(exe, alt);
            try
            {
                File.Move(frisch, exe);
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false });
            }
            catch
            {
                if (File.Exists(exe)) File.Delete(exe);
                File.Move(alt, exe);
                throw;
            }
        }

        /// <summary>Entfernt nach einem Update die alte Fassung, sobald das alte Programm beendet ist.</summary>
        public static void RaeumeAuf()
        {
            var alt = Application.ExecutablePath + ".alt";
            if (!File.Exists(alt)) return;
            Task.Run(() =>
            {
                for (int i = 0; i < 40; i++)
                    try { File.Delete(alt); return; }
                    catch (IOException) { Thread.Sleep(250); }
                    catch (UnauthorizedAccessException) { Thread.Sleep(250); }
            });
        }
    }
}
