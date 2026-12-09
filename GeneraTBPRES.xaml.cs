using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using InvioSchedineAlloggiatiWeb.Models;

namespace InvioSchedineAlloggiatiWeb
{
    /// <summary>
    /// Generazione dei file TBPRES (CityTax++) per il soggiorno corrente
    /// </summary>
    public partial class GeneraTBPRES : Window
    {
        private readonly Properties.Settings settingsDef = Properties.Settings.Default;
        private readonly List<OspiteTBPRES> ospiti;
        private readonly DateTime dataArrivo;
        private readonly int giorni;

        /// <summary>Messaggio di esito da mostrare nella finestra principale</summary>
        public string Esito { get; private set; }

        public GeneraTBPRES(IList<RecordSchedina> schedine)
        {
            InitializeComponent();

            TBPRES.TryParseData(schedine[0].DataArrivo, out dataArrivo);
            int.TryParse(schedine[0].GiorniPermanenza.Trim(), out giorni);

            string codOrdinario = string.IsNullOrWhiteSpace(settingsDef.TBPRES_CodOrdinario) ? "01" : settingsDef.TBPRES_CodOrdinario;
            ospiti = schedine.Select((rs, i) => new OspiteTBPRES(rs, i + 1, dataArrivo, giorni, codOrdinario)).ToList();
            foreach (var o in ospiti)
                o.PropertyChanged += (s, e) => AggiornaTotale();

            colRiduzione.ItemsSource = RiduzioneTBPRES.Tabella;
            dgOspiti.ItemsSource = ospiti;

            lblArrivo.Content = dataArrivo.ToString("dd/MM/yyyy");
            lblPartenza.Content = dataArrivo.AddDays(giorni).ToString("dd/MM/yyyy");
            lblNotti.Content = giorni.ToString();

            iudStanza.Value = settingsDef.TBPRES_Stanza > 0 ? settingsDef.TBPRES_Stanza : 1;
            tbOraArrivo.Text = settingsDef.TBPRES_OraArrivo;
            tbOraPartenza.Text = settingsDef.TBPRES_OraPartenza;

            trimestri = TBPRES.Genera(ospiti, dataArrivo, giorni, 1, TimeSpan.Zero, TimeSpan.Zero);
            tbInfo.Text = trimestri.Count > 1
                ? $"Il soggiorno è a cavallo di due trimestri: verranno creati due file. " +
                  $"Il file {trimestri[0].Periodo} (partenza troncata al {trimestri[0].DataPartenza:dd/MM/yyyy}) va caricato prima del pagamento del trimestre; " +
                  $"il file {trimestri[1].Periodo} (soggiorno intero) va caricato nel trimestre successivo."
                : $"Verrà creato un file per il trimestre {trimestri[0].Periodo}.";

            AggiornaTotale();
        }

        private readonly List<FileTBPRES> trimestri;

        /// <summary>
        /// Totale imposta del soggiorno; se il soggiorno è a cavallo di due trimestri,
        /// ripartizione per trimestre (le notti imponibili sono le prime del soggiorno)
        /// </summary>
        private void AggiornaTotale()
        {
            decimal totale = ospiti.Sum(o => o.Imposta);
            tbTotale.Text = $"Totale imposta: {totale:N2} €";

            int nottiImponibili = TBPRES.NottiImponibili(0, giorni);
            string dettaglio = $"{TBPRES.TariffaNotte:N2} € a notte per {nottiImponibili} nott{(nottiImponibili == 1 ? "e" : "i")} imponibil{(nottiImponibili == 1 ? "e" : "i")} (max {TBPRES.MaxNottiImponibili})";
            if (trimestri != null && trimestri.Count > 1)
            {
                int nottiPrimo = (trimestri[0].DataPartenza - dataArrivo).Days;
                decimal primo = ospiti.Sum(o => TBPRES.Imposta(nottiPrimo, o.CodRiduzione));
                dettaglio += $" - di cui {trimestri[0].Periodo}: {primo:N2} €, {trimestri[1].Periodo}: {totale - primo:N2} €";
            }
            tbDettaglioTotale.Text = dettaglio;
        }

        /// <summary>
        /// Verifica che le schedine descrivano un unico soggiorno valido (stessa data di arrivo e permanenza)
        /// </summary>
        public static string VerificaSchedine(IList<RecordSchedina> schedine)
        {
            if (schedine == null || schedine.Count == 0)
                return "Nessuna schedina presente.";
            if (!TBPRES.TryParseData(schedine[0].DataArrivo, out _))
                return "Data di arrivo non valida nella prima schedina.";
            if (!int.TryParse(schedine[0].GiorniPermanenza.Trim(), out int g) || g < 1)
                return "Giorni di permanenza non validi nella prima schedina.";
            if (schedine.Any(s => s.DataArrivo != schedine[0].DataArrivo || s.GiorniPermanenza.Trim() != schedine[0].GiorniPermanenza.Trim()))
                return "Le schedine hanno date di arrivo o giorni di permanenza diversi: il file TBPRES si genera per un soggiorno alla volta.";
            return null;
        }

        private void btnGenera_Click(object sender, RoutedEventArgs e)
        {
            dgOspiti.CommitEdit();
            dgOspiti.CommitEdit();

            if (!TBPRES.TryParseOra(tbOraArrivo.Text, out TimeSpan oraArrivo) || oraArrivo.TotalHours >= 24)
            {
                MessageBox.Show(this, "Ora di arrivo non valida (formato hh:mm).", "TBPRES", MessageBoxButton.OK, MessageBoxImage.Warning);
                tbOraArrivo.Focus();
                return;
            }
            if (!TBPRES.TryParseOra(tbOraPartenza.Text, out TimeSpan oraPartenza) || oraPartenza.TotalHours >= 24)
            {
                MessageBox.Show(this, "Ora di partenza non valida (formato hh:mm).", "TBPRES", MessageBoxButton.OK, MessageBoxImage.Warning);
                tbOraPartenza.Focus();
                return;
            }
            if (ospiti.Any(o => string.IsNullOrEmpty(o.CodRiduzione)))
            {
                MessageBox.Show(this, "Indicare il codice riduzione per tutti gli ospiti.", "TBPRES", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int stanza = iudStanza.Value ?? 1;
            List<FileTBPRES> files = TBPRES.Genera(ospiti, dataArrivo, giorni, stanza, oraArrivo, oraPartenza);

            string capofila = new string(ospiti[0].Cognome.Where(char.IsLetterOrDigit).ToArray());
            string NomeFile(FileTBPRES f) =>
                $"TBPRES_{f.Periodo}_{dataArrivo:yyyyMMdd}_{capofila}{(f.Troncato ? "_parziale" : "")}.txt";

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Salva file TBPRES",
                DefaultExt = "txt",
                Filter = "File di testo (.txt)|*.txt|Tutti i file (*.*)|*.*",
                FileName = NomeFile(files[0]),
                InitialDirectory = Directory.Exists(settingsDef.CartellaTBPRES) && settingsDef.CartellaTBPRES != "."
                                   ? settingsDef.CartellaTBPRES : Environment.CurrentDirectory,
            };
            if (dialog.ShowDialog(this) != true) return;

            string cartella = Path.GetDirectoryName(dialog.FileName);
            var scritti = new List<string>();
            try
            {
                for (int i = 0; i < files.Count; i++)
                {
                    string path = i == 0 ? dialog.FileName : Path.Combine(cartella, NomeFile(files[i]));
                    File.WriteAllLines(path, files[i].Righe, Encoding.ASCII);
                    scritti.Add(path);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Errore salvataggio: {ex.Message}", "TBPRES", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // I codici riduzione scelti esplicitamente vengono ricordati nelle schedine (dati accessori)
            foreach (var o in ospiti.Where(o => o.SceltoDallUtente))
                o.Schedina.CodRiduzione = o.CodRiduzione;

            // Memorizza i valori come predefiniti per i soggiorni successivi
            settingsDef.CartellaTBPRES = cartella;
            settingsDef.TBPRES_Stanza = stanza;
            settingsDef.TBPRES_OraArrivo = oraArrivo.ToString(@"hh\:mm");
            settingsDef.TBPRES_OraPartenza = oraPartenza.ToString(@"hh\:mm");
            var adulto = ospiti.FirstOrDefault(o => o.CodRiduzione == "00" || o.CodRiduzione == "01");
            if (adulto != null) settingsDef.TBPRES_CodOrdinario = adulto.CodRiduzione;
            settingsDef.Save();

            var msg = new StringBuilder($"File TBPRES creati ({ospiti.Count} ospiti):\n");
            for (int i = 0; i < files.Count; i++)
                msg.AppendFormat("  {0}: {1}\n", files[i].Periodo, scritti[i]);
            Esito = msg.ToString();

            DialogResult = true;
        }
    }
}
