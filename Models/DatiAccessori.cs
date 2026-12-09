using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace InvioSchedineAlloggiatiWeb.Models
{
    /// <summary>
    /// Dati accessori delle schedine (non previsti dal tracciato AlloggiatiWeb), salvati in un file
    /// CSV (separatore ';', UTF-8) accanto al file delle schedine: Schedine_x.txt => Schedine_x.citytax.csv.
    /// Una riga per schedina, nello stesso ordine; Cognome, Nome e DataNascita servono a verificare
    /// la corrispondenza con la schedina.
    /// </summary>
    public static class DatiAccessori
    {
        private static readonly string[] Colonne =
        {
            "Cognome", "Nome", "DataNascita",
            "CodiceFiscale", "DataRilascioDoc",
            "StatoResidenza", "ComuneResidenza", "ProvinciaResidenza", "IndirizzoResidenza", "CapResidenza",
            "CodRiduzione",
        };

        public static string PercorsoFile(string fileSchedine) =>
            Path.Combine(Path.GetDirectoryName(fileSchedine) ?? "",
                         Path.GetFileNameWithoutExtension(fileSchedine) + ".citytax.csv");

        /// <summary>
        /// Salva i dati accessori; se nessuna schedina ne ha, elimina l'eventuale file esistente.
        /// </summary>
        public static void Salva(string fileSchedine, IList<RecordSchedina> schedine)
        {
            string path = PercorsoFile(fileSchedine);
            if (!schedine.Any(s => s.HaDatiAccessori))
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }

            var righe = new List<string> { string.Join(";", Colonne) };
            righe.AddRange(schedine.Select(s => string.Join(";", new[]
            {
                s.Cognome, s.Nome, s.DataNascita,
                s.CodiceFiscale, s.DataRilascioDoc,
                s.StatoResidenza, s.ComuneResidenza, s.ProvinciaResidenza, s.IndirizzoResidenza, s.CapResidenza,
                s.CodRiduzione,
            }.Select(Pulisci))));
            File.WriteAllLines(path, righe, new UTF8Encoding(true));
        }

        /// <summary>
        /// Carica i dati accessori, se il file esiste, e li applica alle schedine corrispondenti.
        /// Restituisce un messaggio di esito, oppure null se il file non esiste.
        /// </summary>
        public static string Carica(string fileSchedine, IList<RecordSchedina> schedine)
        {
            string path = PercorsoFile(fileSchedine);
            if (!File.Exists(path)) return null;

            string[] righe = File.ReadAllLines(path, Encoding.UTF8);
            if (righe.Length == 0) return null;

            var intestazione = righe[0].Split(';').Select(c => c.Trim()).ToList();
            int Col(string nome) => intestazione.IndexOf(nome);

            int applicate = 0, scartate = 0;
            for (int i = 1; i < righe.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(righe[i])) continue;
                string[] v = righe[i].Split(';');
                string Val(string nome) { int c = Col(nome); return c >= 0 && c < v.Length ? v[c].Trim() : ""; }

                int idx = i - 1;
                if (idx >= schedine.Count ||
                    !Uguale(schedine[idx].Cognome, Val("Cognome")) ||
                    !Uguale(schedine[idx].Nome, Val("Nome")) ||
                    !Uguale(schedine[idx].DataNascita, Val("DataNascita")))
                {
                    scartate++;
                    continue;
                }

                var s = schedine[idx];
                s.CodiceFiscale      = Val("CodiceFiscale");
                s.DataRilascioDoc    = Val("DataRilascioDoc");
                s.StatoResidenza     = Val("StatoResidenza");
                s.ComuneResidenza    = Val("ComuneResidenza");
                s.ProvinciaResidenza = Val("ProvinciaResidenza");
                s.IndirizzoResidenza = Val("IndirizzoResidenza");
                s.CapResidenza       = Val("CapResidenza");
                s.CodRiduzione       = Val("CodRiduzione");
                applicate++;
            }

            string msg = $"Dati accessori ({Path.GetFileName(path)}): {applicate} schedine";
            if (scartate > 0)
                msg += $", {scartate} righe ignorate perché non corrispondono alle schedine";
            return msg;
        }

        private static bool Uguale(string a, string b) =>
            string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);

        // Il separatore ';' e gli a capo non sono ammessi nei valori
        private static string Pulisci(string v) =>
            (v ?? "").Trim().Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ');
    }
}
