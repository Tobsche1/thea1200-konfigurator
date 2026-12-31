using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Thea1200Konfigurator
{
    /// <summary>Legt das fremde Zusatzmenü „OMEGA Carousel“ auf den Stick. Vorhandene Dateien werden nie ersetzt.</summary>
    static class Karussell
    {
        public const string Seite = "https://retroshop.hilverda.eu/tools/omega-carousel/";
        // Genau diese Fassung wurde geprüft. Neuere holt sich das Menü selbst am Gerät.
        const string Paket = "omega-carousel-0.9.4-beta-existing-stick.zip";
        const string Sha256 = "6ee8ace204405b14328886c4d55b075c6a3dce02e8d9ec05621f235024f9fa85";
        const string Ordner = "OMEGA-car/", Kern = "OMEGA-car/carousel";
        // Ohne die „Extra“-Ordner: Darin steckt eine thea1200_system.uae, die einen eigenen Workbench-Start ersetzen könnte.
        static readonly string[] Startdateien = { "OMEGA Carousel README.txt", "OMEGA Carousel.adf", "OMEGA Carousel.cfg" };

        static string Pfad(string wurzel, string name) { return Path.Combine(wurzel, name.Replace('/', '\\')); }

        public static bool Vorhanden(string wurzel)
        {
            return new[] { Kern, "OMEGA Carousel.adf", "OMEGA Carousel.cfg" }.All(n => File.Exists(Pfad(wurzel, n)));
        }

        public static async Task Installiere(string wurzel)
        {
            byte[] zip;
            using (var netz = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
                try { zip = await netz.GetByteArrayAsync(Seite + Paket); }
                catch (HttpRequestException f)
                {
                    throw new IOException("Das Karussell ließ sich nicht laden. Prüfe die Internetverbindung. Vielleicht gibt es auch eine neue Fassung: " + Seite, f);
                }
            using (var h = SHA256.Create())
                if (BitConverter.ToString(h.ComputeHash(zip)).Replace("-", "").ToLowerInvariant() != Sha256)
                    throw new InvalidDataException("Das geladene Karussell-Paket ist unvollständig oder verändert. Es wurde nichts kopiert.");
            await Task.Run(() => Packe(wurzel, zip));
        }

        /// <summary>
        /// Schaltet das automatische Zuschneiden ab, das bei manchen Spielen das Bild verschiebt und oben abschneidet.
        /// Eigene Einstellungen aus dem Menü (F10) bleiben unberührt.
        /// </summary>
        public static void StelleBildEin(string wurzel)
        {
            var datei = Pfad(wurzel, Ordner + "settings.txt");
            if (!File.Exists(datei)) File.WriteAllText(datei, "crop 1\n");
        }

        static void Packe(string wurzel, byte[] zip)
        {
            using (var z = new ZipArchive(new MemoryStream(zip)))
            {
                var teile = z.Entries.Where(e => Startdateien.Contains(e.FullName));
                // Der Kern kommt zuletzt: Ist er da, ist auch der Rest des Ordners vollständig.
                if (!File.Exists(Pfad(wurzel, Kern)))
                    teile = z.Entries.Where(e => e.FullName.StartsWith(Ordner) && !e.FullName.EndsWith("/") && !e.FullName.Contains("..")).OrderBy(e => e.FullName == Kern).Concat(teile);
                foreach (var e in teile)
                {
                    var ziel = Pfad(wurzel, e.FullName);
                    if (File.Exists(ziel)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(ziel));
                    e.ExtractToFile(ziel + ".teil", true);
                    File.Move(ziel + ".teil", ziel);
                }
            }
        }
    }
}
