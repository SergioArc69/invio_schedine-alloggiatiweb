using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using InvioSchedineAlloggiatiWeb.AlloggiatiWeb;
using InvioSchedineAlloggiatiWeb.Misc;
using InvioSchedineAlloggiatiWeb.Models;

namespace InvioSchedineAlloggiatiWeb
{
    /// <summary>
    /// Logica di interazione per MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        Properties.Settings settingsDef = Properties.Settings.Default;
        ServiceSoapClient soapClientAW = null;
        TokenInfo tiToken = null;

        ObservableCollection<RecordSchedina> schedine = null;
        DataTable dtLuoghi = null,
                  dtStati = null,
                  dtComuni = null,
                  dtTipiAlloggiato = null,
                  dtTipiAlloggiatoPrincipale = null,
                  dtTipiAlloggiatoAltro = null,
                  dtTipiDocumento = null;

        public MainWindow()
        {
            InitializeComponent();

            tbUsername.Text = settingsDef.Username;
            tbPassword.Text = settingsDef.Password;
            pbPassword.Password = settingsDef.Password;
            tbWsKey.Text = settingsDef.WSKey;

            dpDataRicevuta.SelectedDate = dpDataRicevuta.DisplayDateEnd = DateTime.Today.AddDays(-1);
            dpDataRicevuta.DisplayDateStart = dpDataRicevuta.SelectedDate.Value.AddMonths(-1);

            soapClientAW = new AlloggiatiWeb.ServiceSoapClient();

            schedine = new ObservableCollection<RecordSchedina>();

            if (Directory.Exists("./Dati"))
            {
                bool bEnableDownload = false;
                StringBuilder sEsito = new StringBuilder("Caricamento Tabelle:\n");
                try
                {
                    string csv = "";
                    if (File.Exists("./Dati/TipiAlloggiato.csv"))
                    {
                        csv = File.ReadAllText("./Dati/TipiAlloggiato.csv");
                        dtTipiAlloggiato = Utils.LoadCSVintoDataTable(csv);

                        sEsito.AppendFormat("  Tabella 'Tipi_Alloggiato': {0} ({1} Righe)\n", dtTipiAlloggiato.Rows.Count > 0 ? "Ok" : "KO", dtTipiAlloggiato.Rows.Count);

                        dtTipiAlloggiatoPrincipale = dtTipiAlloggiato.Select("Codice IN ('16','17','18')", "Descrizione").CopyToDataTable();
                        dtTipiAlloggiatoAltro = dtTipiAlloggiato.Select("Codice NOT IN ('16','17','18')", "Descrizione").CopyToDataTable();

                        bEnableDownload = dtTipiAlloggiato.Rows.Count <= 0;
                    }
                    else
                    {
                        sEsito.AppendLine("  Tabella 'Tipi_Alloggiato': KO - File Non presente");
                        bEnableDownload = true;
                    }

                    if (File.Exists("./Dati/TipiDocumento.csv"))
                    {
                        csv = File.ReadAllText("./Dati/TipiDocumento.csv");
                        dtTipiDocumento = Utils.LoadCSVintoDataTable(csv);

                        sEsito.AppendFormat("  Tabella 'Tipi_Documento':  {0} ({1} Righe)\n", dtTipiDocumento.Rows.Count > 0 ? "Ok" : "KO", dtTipiDocumento.Rows.Count);

                        bEnableDownload = bEnableDownload || dtTipiDocumento.Rows.Count <= 0;
                    }
                    else
                    {
                        sEsito.AppendLine("  Tabella 'Tipi_Documento':  KO - File Non presente");
                        bEnableDownload = true;
                    }


                    if (File.Exists("./Dati/Luoghi.csv"))
                    {
                        csv = File.ReadAllText("./Dati/Luoghi.csv");
                        dtLuoghi = Utils.LoadCSVintoDataTable(csv);
                        dtStati = dtLuoghi.Select("Provincia = 'ES'", "Descrizione").CopyToDataTable();
                        dtComuni = dtLuoghi.Select("Provincia <> 'ES'", "Descrizione").CopyToDataTable();

                        sEsito.AppendFormat("  Tabella 'Luoghi':          {0} ({1} Righe)\n", dtLuoghi.Rows.Count > 0 ? "Ok" : "KO", dtLuoghi.Rows.Count);

                        bEnableDownload = bEnableDownload || (dtTipiDocumento?.Rows.Count ?? 0) <= 0 || (File.GetLastWriteTime("./Dati/Luoghi.csv") < DateTime.Today.AddDays(-1));
                    }
                    else
                    {
                        sEsito.AppendLine("  Tabella 'Luoghi':          KO - File Non presente");
                        bEnableDownload = true;
                    }
                }
                catch (Exception ex)
                {
                    sEsito.AppendFormat("\n  Exception: {0}", ex.Message);
                    bEnableDownload = true;
                }

                tbEsitoVerifica.Text = sEsito.ToString();

                btnTabelle.Visibility = bEnableDownload ? Visibility.Visible : Visibility.Hidden;
            }
            else
            {
                Directory.CreateDirectory("./Dati");
                btnTabelle.Visibility = Visibility.Visible;
            }

            AggiornaStatoBtnAddSchedina();
        }

        private void cbAbilitaModificaCredenziali_Clicked(object sender, RoutedEventArgs e)
        {
            tbUsername.IsEnabled = (bool)cbAbilitaModificaCredenziali.IsChecked;
            pbPassword.IsEnabled = (bool)cbAbilitaModificaCredenziali.IsChecked;
            tbPassword.IsEnabled = (bool)cbAbilitaModificaCredenziali.IsChecked;
            tbWsKey.IsEnabled = (bool)cbAbilitaModificaCredenziali.IsChecked;
        }

        private void cbShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            pbPassword.Visibility = System.Windows.Visibility.Collapsed;
            tbPassword.Visibility = System.Windows.Visibility.Visible;
            tbPassword.IsEnabled = pbPassword.IsEnabled;
            if (tbPassword.IsEnabled)
            {
                tbPassword.Focus();
            }            
        }

        private void cbShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            tbPassword.Visibility = System.Windows.Visibility.Collapsed;
            pbPassword.Visibility = System.Windows.Visibility.Visible;
            if (pbPassword.IsEnabled)
            {
                pbPassword.Focus();
            }
        }

        private void tbUsername_Changed(object sender, TextChangedEventArgs e)
        {
            if (!settingsDef.Username.Equals(tbUsername.Text))
            {
                settingsDef.Username = tbUsername.Text;
                settingsDef.Save();
            }
        }

        private void pbPassword_Changed(object sender, RoutedEventArgs e)
        {
            if (!settingsDef.Password.Equals(pbPassword.Password))
            {
                settingsDef.Password = pbPassword.Password;
                settingsDef.Save();
            }
        }

        private void tbWsKey_Changed(object sender, TextChangedEventArgs e)
        {
            if (!settingsDef.WSKey.Equals(tbWsKey.Text))
            {
                settingsDef.WSKey = tbWsKey.Text;
                settingsDef.Save();
            }
        }

        private void btnLogin_Click(object sender, RoutedEventArgs e)
        {
            EsitoOperazioneServizio eos = new EsitoOperazioneServizio();
            tiToken = soapClientAW.GenerateToken(tbUsername.Text, pbPassword.Password, tbWsKey.Text, ref eos);
            if (eos.esito)
            {
                sbItem.Content = "WS Token generated!";
                lblToken.Content = tiToken.token;
                lblIssue.Content = tiToken.issued.ToString("G");
                lblExpiration.Content = tiToken.expires.ToString("G");

                btnCheckToken.IsEnabled = true;
                btnCheckSchedine.IsEnabled = true;
                //btnSendSchedine.IsEnabled = true;
                btnDownloadRicevuta.IsEnabled = true;
                dpDataRicevuta.IsEnabled = true;
            }
            else
            {
                sbItem.Content = string.Format("GenerateToken Error: {0}", eos.ErroreDes);

                lblToken.Content = "----";
                lblIssue.Content = lblExpiration.Content = "--/--/---- --:--:--";

                btnCheckToken.IsEnabled = false;
                btnCheckSchedine.IsEnabled = false;
                btnSendSchedine.IsEnabled = false;
                btnDownloadRicevuta.IsEnabled = false;
                dpDataRicevuta.IsEnabled = false;
            }
        }

        private void btnLoadSchedine_Click(object sender, RoutedEventArgs e)
        {
            // Configure open file dialog box
            var dialog = new Microsoft.Win32.OpenFileDialog();
            
            dialog.DefaultExt = "txt"; // Default file extension
            dialog.Filter = "File di testo (.txt)|*.txt|Tutti i file (*.*)|*.*"; // Filter files by extension
            if (settingsDef.CartellaSchedine.Equals(".") || !System.IO.Directory.Exists(settingsDef.CartellaSchedine))
            {
                dialog.InitialDirectory = Environment.CurrentDirectory;
            }
            else
              dialog.InitialDirectory = settingsDef.CartellaSchedine;

            dialog.CheckPathExists = true;
            dialog.CheckFileExists = true;
            dialog.DereferenceLinks = true;

            // Show open file dialog box
            bool? result = dialog.ShowDialog();

            // Process open file dialog box results
            if (result == true)
            {
                string sPath = System.IO.Path.GetDirectoryName(dialog.FileName);
                if (!sPath.Equals(settingsDef.CartellaSchedine))
                {
                    settingsDef.CartellaSchedine = sPath;
                    settingsDef.Save();
                }

                schedine.Clear();

                //tbSchedine.Text = System.IO.File.ReadAllText(dialog.FileName);
                string[] sLines = System.IO.File.ReadAllLines(dialog.FileName);
                foreach (string line in sLines)
                {
                    RecordSchedina rs = new RecordSchedina(line);
                    schedine.Add(rs);
                }

                try
                {
                    string esitoAccessori = DatiAccessori.Carica(dialog.FileName, schedine);
                    tbEsitoVerifica.Text = esitoAccessori ?? "Nessun file di dati accessori (CityTax) per queste schedine.";
                }
                catch (Exception ex)
                {
                    tbEsitoVerifica.Text = $"Errore lettura dati accessori: {ex.Message}";
                }

                dgSchedine.ItemsSource = schedine;
                lblNumSchedine.Content = string.Format("Tot. schedine: {0}", schedine.Count);
                btnSaveSchedine.IsEnabled = schedine.Count > 0;
                btnCancellaSchedine.IsEnabled = schedine.Count > 0;
                btnGeneraTBPRES.IsEnabled = schedine.Count > 0;
                AggiornaStatoBtnAddSchedina();
            }
        }

        private void btnSaveSchedine_Click(object sender, RoutedEventArgs e)
        {
            if (schedine == null || schedine.Count == 0)
            {
                sbItem.Content = "Nessuna schedina da salvare.";
                return;
            }

            var dialog = new Microsoft.Win32.SaveFileDialog();
            dialog.Title      = "Salva file Schedine";
            dialog.DefaultExt = "txt";
            dialog.Filter     = "File di testo (.txt)|*.txt|Tutti i file (*.*)|*.*";
            dialog.FileName   = string.Format("Schedine_{0}.txt", DateTime.Today.ToString("yyyyMMdd"));
            if (settingsDef.CartellaSchedine.Equals(".") || !System.IO.Directory.Exists(settingsDef.CartellaSchedine))
                dialog.InitialDirectory = Environment.CurrentDirectory;
            else
                dialog.InitialDirectory = settingsDef.CartellaSchedine;

            dialog.CheckPathExists  = true;
            dialog.CheckFileExists  = false;
            dialog.DereferenceLinks = true;

            if (dialog.ShowDialog() != true) return;

            string sPath = System.IO.Path.GetDirectoryName(dialog.FileName);
            if (!sPath.Equals(settingsDef.CartellaSchedine))
            {
                settingsDef.CartellaSchedine = sPath;
                settingsDef.Save();
            }

            try
            {
                string[] lines = schedine.Select(rs => rs.ToString()).ToArray();
                File.WriteAllLines(dialog.FileName, lines, Encoding.Default);
                DatiAccessori.Salva(dialog.FileName, schedine);
                sbItem.Content = schedine.Any(rs => rs.HaDatiAccessori)
                    ? string.Format("File schedine salvato: {0} (dati accessori in {1})", dialog.FileName, System.IO.Path.GetFileName(DatiAccessori.PercorsoFile(dialog.FileName)))
                    : string.Format("File schedine salvato: {0}", dialog.FileName);
            }
            catch (Exception ex)
            {
                sbItem.Content = string.Format("Errore salvataggio: {0}", ex.Message);
            }
        }

        private void btnCheckSchedine_Click(object sender, RoutedEventArgs e)
        {
            ElencoSchedineEsito ese = new ElencoSchedineEsito();
            ArrayOfString ES = new ArrayOfString();

            int lineCount = dgSchedine.Items.Count;

            for (int i = 0; i < lineCount; i++)
            {
                string s = ((RecordSchedina)dgSchedine.Items[i]).line.ToString(); // dgSchedine.GetLineText(i).TrimEnd(new char[] { '\r', '\n' });
                ES.Add(s);
            }
            EsitoOperazioneServizio res = soapClientAW.Test(tbUsername.Text, tiToken.token, ES, ref ese);
            if (res.esito)
            {
                sbItem.Content = "Test: Eseguito";

                StringBuilder testo = new StringBuilder(lineCount + 2);                

                testo.AppendLine(string.Format("Schedine valide: {0}\r\n", ese.SchedineValide));

                btnSendSchedine.IsEnabled = ese.SchedineValide == lineCount;

                int i = 0;
                foreach (var item in ese.Dettaglio)
                {
                    testo.AppendLine(string.Format("Schedina {0}: {1}", i++, item.esito ? "Ok" : item.ErroreDettaglio));
                }

                tbEsitoVerifica.Text = testo.ToString();
            }
            else
            {
                sbItem.Content = string.Format("Test: Error: {0} - {1}", res.ErroreCod, res.ErroreDes);
                btnSendSchedine.IsEnabled = false;
            }
        }

        private void btnSendSchedine_Click(object sender, RoutedEventArgs e)
        {
            ElencoSchedineEsito ese = new ElencoSchedineEsito();
            ArrayOfString ES = new ArrayOfString();

            int lineCount = dgSchedine.Items.Count;

            for (int i = 0; i < lineCount; i++)
            {
                string s = ((RecordSchedina)dgSchedine.Items[i]).line.ToString(); // dgSchedine.GetLineText(i).TrimEnd(new char[] { '\r', '\n' });
                ES.Add(s);
            }

            EsitoOperazioneServizio res = soapClientAW.Send(tbUsername.Text, tiToken.token, ES, ref ese);
            if (res.esito)
            {
                sbItem.Content = "Send: Eseguito";

                //StringBuilder testo = new StringBuilder(lineCount + 2);
                StringBuilder testo = new StringBuilder( 2);

                testo.AppendLine(string.Format("Schedine acquisite: {0}\r\n", ese.SchedineValide));

                int i = 0;
                foreach (var item in ese.Dettaglio)
                {
                    testo.AppendLine(string.Format("Schedina {0}: {1}", i++, item.esito ? "Ok" : item.ErroreDettaglio));
                }

                tbEsitoVerifica.Text = testo.ToString();
            }
            else
            {
                sbItem.Content = string.Format("Send: Error: {0} - {1}", res.ErroreCod, res.ErroreDes);
            }
            btnSendSchedine.IsEnabled = false;
        }

        private void btnDownloadRicevuta_Click(object sender, RoutedEventArgs e)
        {
            byte[] pdf = null;

            DateTime dtDate = dpDataRicevuta.SelectedDate.HasValue ? dpDataRicevuta.SelectedDate.Value : DateTime.Today;

            EsitoOperazioneServizio eos =  soapClientAW.Ricevuta(tbUsername.Text, tiToken.token, dtDate, ref pdf);
            if (eos.esito)
            {
                sbItem.Content = "Download Ricevuta: Ok";

                // Configure open file dialog box
                var dialog = new Microsoft.Win32.SaveFileDialog();

                dialog.Title = "Salva Ricevuta in PDF";

                dialog.FileName = string.Format("Ricevuta_{0}.pdf", dtDate.ToString("yyyyMMdd"));
                dialog.DefaultExt = "pdf"; // Default file extension
                dialog.Filter = "File PDF (.pdf)|*.pdf|Tutti i file (*.*)|*.*"; // Filter files by extension
                if (settingsDef.CartellaRicevute.Equals(".") || !System.IO.Directory.Exists(settingsDef.CartellaRicevute))
                {
                    dialog.InitialDirectory = Environment.CurrentDirectory;
                }
                else
                    dialog.InitialDirectory = settingsDef.CartellaRicevute;

                dialog.CheckPathExists = true;
                dialog.CheckFileExists = false;
                dialog.DereferenceLinks = true;

                // Show open file dialog box
                bool? result = dialog.ShowDialog();

                // Process open file dialog box results
                if (result == true)
                {
                    string sPath = System.IO.Path.GetDirectoryName(dialog.FileName);
                    if (!sPath.Equals(settingsDef.CartellaRicevute))
                    {
                        settingsDef.CartellaRicevute = sPath;
                        settingsDef.Save();
                    }

                    try
                    {
                        System.IO.File.WriteAllBytes(dialog.FileName, pdf);
                        sbItem.Content = "Download Ricevuta: Ok  -  PDF salvato in " + dialog.FileName;
                    }
                    catch { }
                    
                }
            }
            else
            {
                sbItem.Content = string.Format("DownloadRicevuta Error: {0}", eos.ErroreDes);
            }
        }

        private void tbSchedine_TextChanged(object sender, TextChangedEventArgs e)
        {
            lblNumSchedine.Content = string.Format("Tot. schedine: {0}", "xxx"); //dgSchedine.LineCount
        }

        private void dgSchedine_Row_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            // Il primo click della sequenza mette il DataGrid in edit mode:
            // chiudiamo la transazione prima di aprire il dialog.
            dgSchedine.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);

            if (!TabelleDisponibili())
                return;

            DataGridRow row = sender as DataGridRow;
            RecordSchedina rs = (RecordSchedina)row.Item;
            Schedina schedina = new Schedina();

            schedina.cbTipoAlloggiato.ItemsSource   = GetTipiAlloggiatoConsentiti(dgSchedine.SelectedIndex == 0).AsDataView();
            schedina.cbStatoNascita.ItemsSource     = dtStati.AsDataView();
            schedina.cbComuneNascita.ItemsSource    = dtComuni.AsDataView();
            schedina.cbStatoCittadinanza.ItemsSource = dtStati.AsDataView();
            schedina.cbTipoDocumento.ItemsSource    = dtTipiDocumento.AsDataView();
            schedina.cbLuogoDoc.ItemsSource         = dtLuoghi.AsDataView();
            schedina.cbStatoResidenza.ItemsSource    = dtStati.AsDataView();
            schedina.cbComuneResidenza.ItemsSource   = dtComuni.AsDataView();
            schedina.SetRecord(rs);

            bool? rc = schedina.ShowDialog();
            if (rc.HasValue && rc.Value)
            {
                dgSchedine.Items.Refresh();
                AggiornaStatoBtnAddSchedina();
            }
        }

        private bool TabelleDisponibili()
        {
            if (dtTipiAlloggiato != null && dtStati != null && dtComuni != null && dtTipiDocumento != null && dtLuoghi != null)
                return true;

            MessageBox.Show("Tabelle di riferimento non disponibili: effettuare il Login e poi 'Download tabelle'.",
                            "Tabelle non disponibili", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        private void AggiornaStatoBtnAddSchedina()
        {
            // Con una schedina OSPITE SINGOLO non si possono aggiungere altre schedine
            if (schedine.Count > 0 && schedine[0].TipoAlloggiato.Trim() == "16")
            {
                btnAddSchedina.IsEnabled = false;
                return;
            }

            btnAddSchedina.IsEnabled = true;
        }

        private DataTable GetTipiAlloggiatoConsentiti(bool isPrincipal)
        {
            if (isPrincipal)
                return dtTipiAlloggiatoPrincipale;

            string tipoAlloggiato1 = schedine[0].TipoAlloggiato.Trim();
            if (tipoAlloggiato1 == "17")       // CAPO FAMIGLIA → solo FAMILIARE
                return dtTipiAlloggiato.Select("Codice = '19'", "Descrizione").CopyToDataTable();
            else                               // CAPO GRUPPO → solo MEMBRO GRUPPO
                return dtTipiAlloggiato.Select("Codice = '20'", "Descrizione").CopyToDataTable();
        }

        private void btnAddSchedina_Click(object sender, RoutedEventArgs e)
        {
            if (!TabelleDisponibili())
                return;

            bool isPrincipal = schedine.Count == 0;
            RecordSchedina rs = new RecordSchedina();
            if (!isPrincipal)
            {
                rs.DataArrivo       = schedine[0].DataArrivo;
                rs.GiorniPermanenza = schedine[0].GiorniPermanenza;
            }
            Schedina schedina = new Schedina();

            schedina.cbTipoAlloggiato.ItemsSource    = GetTipiAlloggiatoConsentiti(isPrincipal).AsDataView();
            schedina.cbStatoNascita.ItemsSource      = dtStati.AsDataView();
            schedina.cbComuneNascita.ItemsSource     = dtComuni.AsDataView();
            schedina.cbStatoCittadinanza.ItemsSource = dtStati.AsDataView();
            schedina.cbTipoDocumento.ItemsSource     = dtTipiDocumento.AsDataView();
            schedina.cbLuogoDoc.ItemsSource          = dtLuoghi.AsDataView();
            schedina.cbStatoResidenza.ItemsSource    = dtStati.AsDataView();
            schedina.cbComuneResidenza.ItemsSource   = dtComuni.AsDataView();
            schedina.SetRecord(rs);

            bool? rc = schedina.ShowDialog();
            if (rc.HasValue && rc.Value)
            {
                schedine.Add(rs);
                dgSchedine.ItemsSource = schedine;
                lblNumSchedine.Content = string.Format("Tot. schedine: {0}", schedine.Count);
                btnSaveSchedine.IsEnabled = true;
                btnCancellaSchedine.IsEnabled = true;
                btnGeneraTBPRES.IsEnabled = true;
                AggiornaStatoBtnAddSchedina();
            }
        }

        private void dgSchedine_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete || dgSchedine.SelectedItem == null)
                return;

            RecordSchedina rs = (RecordSchedina)dgSchedine.SelectedItem;
            string desc = $"{rs.Cognome.Trim()} {rs.Nome.Trim()}".Trim();
            if (string.IsNullOrEmpty(desc)) desc = "(schedina selezionata)";

            var risposta = MessageBox.Show(
                $"Eliminare la schedina di {desc}?",
                "Conferma eliminazione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (risposta != MessageBoxResult.Yes)
                return;

            schedine.Remove(rs);
            lblNumSchedine.Content = string.Format("Tot. schedine: {0}", schedine.Count);
            if (schedine.Count == 0)
                btnSaveSchedine.IsEnabled = false;
            AggiornaStatoBtnAddSchedina();
            btnCancellaSchedine.IsEnabled = schedine.Count > 0;
            btnGeneraTBPRES.IsEnabled = schedine.Count > 0;
            e.Handled = true;
        }

        private void btnCancellaSchedine_Click(object sender, RoutedEventArgs e)
        {
            var risposta = MessageBox.Show(
                "Cancellare tutte le schedine?",
                "Conferma cancellazione",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (risposta != MessageBoxResult.Yes)
                return;

            schedine.Clear();
            dgSchedine.ItemsSource = schedine;
            lblNumSchedine.Content = "Tot. schedine: 0";
            btnSaveSchedine.IsEnabled = false;
            btnCancellaSchedine.IsEnabled = false;
            btnGeneraTBPRES.IsEnabled = false;
            AggiornaStatoBtnAddSchedina();
        }

        private void btnGeneraTBPRES_Click(object sender, RoutedEventArgs e)
        {
            dgSchedine.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);

            string errore = GeneraTBPRES.VerificaSchedine(schedine);
            if (errore != null)
            {
                MessageBox.Show(errore, "Genera file TBPRES", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var dlg = new GeneraTBPRES(schedine) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                tbEsitoVerifica.Text = dlg.Esito;
                sbItem.Content = "File TBPRES generato.";
            }
        }

        private void btnCheckToken_Click(object sender, RoutedEventArgs e)
        {
            EsitoOperazioneServizio eos = soapClientAW.Authentication_Test(tbUsername.Text, tiToken.token);
            if (eos.esito)
            {
                sbItem.Content = "Check Token: Ok";                
            }
            else
            {
                sbItem.Content = string.Format("Check Token: Error {0}", eos.ErroreDes);
            }
        }
        
        private const string UrlTabellePortale = "https://alloggiatiweb.poliziadistato.it/PortaleAlloggiati/ashx/Download.ashx";

        /// <summary>
        /// Scarica una tabella pubblica dal Portale Alloggiati (non richiede login) e la converte
        /// nel formato restituito dal web service: separatore ';' e righe terminate da '\n'.
        /// </summary>
        private static async Task<string> ScaricaTabellaPortale(int id, string nome)
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
            using (var wc = new System.Net.WebClient { Encoding = Encoding.GetEncoding("ISO-8859-1") })
            {
                string csv = await wc.DownloadStringTaskAsync($"{UrlTabellePortale}?ID={id}&N={nome}");
                csv = csv.Replace("\r\n", "\n").Replace("\r", "\n").Replace(',', ';');
                if (!csv.StartsWith("Codice;"))
                    throw new InvalidDataException($"contenuto inatteso per la tabella {nome}");
                return csv;
            }
        }

        private static string SenzaIntestazione(string csv)
        {
            int i = csv.IndexOf('\n');
            return i < 0 ? "" : csv.Substring(i + 1);
        }

        private async void btnTabelle_Click(object sender, RoutedEventArgs e)
        {
            bool Ok = true;
            btnTabelle.IsEnabled = false;
            sbItem.Content = "Download Tabelle dal Portale Alloggiati in corso...";

            StringBuilder sEsito = new StringBuilder("Download Tabelle (Portale Alloggiati):\n");
            try
            {
                string csv = await ScaricaTabellaPortale(3, "TIPO_ALLOGGIATO");
                File.WriteAllText("./Dati/TipiAlloggiato.csv", csv);

                dtTipiAlloggiato = Utils.LoadCSVintoDataTable(csv);
                sEsito.AppendFormat("  Tabella 'Tipi_Alloggiato': Ok ({0} Righe)\n", dtTipiAlloggiato.Rows.Count);

                dtTipiAlloggiatoPrincipale = dtTipiAlloggiato.Select("Codice IN ('16','17','18')", "Descrizione").CopyToDataTable();
                dtTipiAlloggiatoAltro = dtTipiAlloggiato.Select("Codice NOT IN ('16','17','18')", "Descrizione").CopyToDataTable();
            }
            catch (Exception ex)
            {
                sEsito.AppendFormat("  Tabella 'Tipi_Alloggiato': Error {0}\n", ex.Message);
                Ok = false;
            }

            try
            {
                string csv = await ScaricaTabellaPortale(2, "DOCUMENTI");
                File.WriteAllText("./Dati/TipiDocumento.csv", csv);

                dtTipiDocumento = Utils.LoadCSVintoDataTable(csv);
                sEsito.AppendFormat("  Tabella 'Tipi_Documento':  Ok ({0} Righe)\n", dtTipiDocumento.Rows.Count);
            }
            catch (Exception ex)
            {
                sEsito.AppendFormat("  Tabella 'Tipi_Documento':  Error {0}\n", ex.Message);
                Ok = false;
            }

            try
            {
                // Luoghi = Comuni + Stati (come la tabella Luoghi del web service)
                string comuni = await ScaricaTabellaPortale(0, "COMUNI");
                string stati  = await ScaricaTabellaPortale(1, "STATI");
                string csv = comuni.TrimEnd('\n') + "\n" + SenzaIntestazione(stati);
                File.WriteAllText("./Dati/Luoghi.csv", csv);

                dtLuoghi = Utils.LoadCSVintoDataTable(csv);
                dtStati = dtLuoghi.Select("Provincia = 'ES'", "Descrizione").CopyToDataTable();
                dtComuni = dtLuoghi.Select("Provincia <> 'ES'", "Descrizione").CopyToDataTable();

                sEsito.AppendFormat("  Tabella 'Luoghi':          Ok ({0} Righe)\n", dtLuoghi.Rows.Count);
            }
            catch (Exception ex)
            {
                sEsito.AppendFormat("  Tabella 'Luoghi':          Error {0}\n", ex.Message);
                Ok = false;
            }

            tbEsitoVerifica.Text = sEsito.ToString();
            btnTabelle.IsEnabled = true;
            if (Ok)
            {
                sbItem.Content = "Download Tabelle: Ok!";
                btnTabelle.Visibility = Visibility.Hidden;
                AggiornaStatoBtnAddSchedina();
            }
            else
                sbItem.Content = "Download Tabelle: Failed !";
        }


    }
}
