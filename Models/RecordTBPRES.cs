using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace InvioSchedineAlloggiatiWeb.Models
{
    /// <summary>
    /// Voce della tabella RIDUZIONI di CityTax (Comune di Narni - F844)
    /// </summary>
    public class RiduzioneTBPRES
    {
        public string Codice { get; set; }
        public string Descrizione { get; set; }
        public int PercEsenzione { get; set; }
        public string Etichetta => string.IsNullOrEmpty(Codice) ? Descrizione : $"{Codice} - {Descrizione}";

        /// <summary>Voci per la schedina: in testa l'opzione "automatico" (codice vuoto)</summary>
        public static List<RiduzioneTBPRES> TabellaConAutomatico =>
            new[] { new RiduzioneTBPRES { Codice = "", Descrizione = "Automatico (residenti: 13, minori di 14 anni: 02, altri: nessuna)" } }
            .Concat(Tabella).ToList();

        public static int Esenzione(string codice) =>
            Tabella.FirstOrDefault(r => r.Codice == codice)?.PercEsenzione ?? 0;

        public static readonly List<RiduzioneTBPRES> Tabella = new List<RiduzioneTBPRES>
        {
            new RiduzioneTBPRES { Codice = "01", Descrizione = "Nessuna", PercEsenzione = 0 },
            new RiduzioneTBPRES { Codice = "00", Descrizione = "Nessuna (codice 00, come negli esempi)", PercEsenzione = 0 },
            new RiduzioneTBPRES { Codice = "02", Descrizione = "Minori 14 anni", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "03", Descrizione = "Titolari di accompagnamento (L. 18/1980)", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "04", Descrizione = "Assistenti di degenti ricoverati", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "05", Descrizione = "Studenti Università Narni e comuni confinanti", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "06", Descrizione = "Studenti scuole Narni e limitrofi", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "07", Descrizione = "Autisti di pullman turistici e accompagnatori", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "08", Descrizione = "Ospiti per provvedimenti di Autorità Pubbliche", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "09", Descrizione = "Gruppi turistici di almeno 20 partecipanti (50%)", PercEsenzione = 50 },
            new RiduzioneTBPRES { Codice = "10", Descrizione = "Pernottamento per lavoro (50%)", PercEsenzione = 50 },
            new RiduzioneTBPRES { Codice = "11", Descrizione = "Gruppi sportivi con attestazione (50%)", PercEsenzione = 50 },
            new RiduzioneTBPRES { Codice = "13", Descrizione = "Residenti", PercEsenzione = 100 },
            new RiduzioneTBPRES { Codice = "99", Descrizione = "Non imponibili", PercEsenzione = 100 },
        };
    }

    /// <summary>
    /// Ospite da riportare nel flusso TBPRES: schedina AlloggiatiWeb + dati CityTax
    /// </summary>
    public class OspiteTBPRES : INotifyPropertyChanged
    {
        public RecordSchedina Schedina { get; }
        public int Progressivo { get; }
        public int Notti { get; }

        private string codRiduzione;
        public string CodRiduzione
        {
            get => codRiduzione;
            set
            {
                if (codRiduzione == value) return;
                codRiduzione = value;
                SceltoDallUtente = true;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CodRiduzione)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Imposta)));
            }
        }

        /// <summary>True se il codice riduzione è stato scelto esplicitamente nella finestra TBPRES</summary>
        public bool SceltoDallUtente { get; private set; }

        /// <summary>Imposta di soggiorno dell'intero soggiorno, al netto della riduzione</summary>
        public decimal Imposta => TBPRES.Imposta(Notti, CodRiduzione);

        public event PropertyChangedEventHandler PropertyChanged;

        public string Cognome => Schedina.Cognome.Trim();
        public string Nome => Schedina.Nome.Trim();
        public int? Eta { get; }

        public OspiteTBPRES(RecordSchedina schedina, int progressivo, DateTime dataArrivo, int notti, string codOrdinario)
        {
            Schedina = schedina;
            Progressivo = progressivo;
            Notti = notti;
            if (TBPRES.TryParseData(schedina.DataNascita, out DateTime nascita))
            {
                int eta = dataArrivo.Year - nascita.Year;
                if (nascita.AddYears(eta) > dataArrivo) eta--;
                Eta = eta;
            }
            codRiduzione = !string.IsNullOrWhiteSpace(schedina.CodRiduzione) ? schedina.CodRiduzione.Trim()
                         : TBPRES.ResidenteNelComune(schedina) ? "13"
                         : Eta.HasValue && Eta.Value < 14 ? "02"
                         : codOrdinario;
        }
    }

    /// <summary>
    /// File TBPRES di un periodo d'imposta (trimestre)
    /// </summary>
    public class FileTBPRES
    {
        public int Anno { get; set; }
        public int Trimestre { get; set; }
        public DateTime DataPartenza { get; set; }
        public bool Troncato { get; set; }
        public List<string> Righe { get; } = new List<string>();
        public string Periodo => $"{Anno}T{Trimestre}";
    }

    /// <summary>
    /// Generazione del flusso CITYTAX++ PERNOTTAMENTI - tracciato TBPRES01
    /// (specifiche in Doc-TBPRES/CITYTAX_TBPRES_F844.xlsx)
    /// </summary>
    public static class TBPRES
    {
        public const string Testata = "TBPRES01";
        public const int LunghezzaRecord = 776;
        public const string CodLimiteImposta = "01";   // Imposta massima per 4 pernottamenti

        // Imposta di soggiorno B&B - Comune di Narni: valori modificabili in InvioSchedineAlloggiatiWeb.exe.config
        // (sezione applicationSettings) senza ricompilare
        public static decimal TariffaNotte => Math.Max(0m, Properties.Settings.Default.TariffaNotte);
        public static int MaxNottiImponibili => Math.Max(0, Properties.Settings.Default.MaxNottiImponibili);

        /// <summary>Codice (tabella Comuni AlloggiatiWeb) del comune che applica l'imposta (Narni: 410055022)</summary>
        public static string CodiceComuneImposta => (Properties.Settings.Default.CodiceComuneImposta ?? "").Trim();

        public static bool ResidenteNelComune(RecordSchedina rs) =>
            CodiceComuneImposta.Length > 0 && (rs.ComuneResidenza ?? "").Trim() == CodiceComuneImposta;

        /// <summary>Notti imponibili (entro il limite) comprese tra due notti del soggiorno [da, a)</summary>
        public static int NottiImponibili(int daNotte, int aNotte) =>
            Math.Max(0, Math.Min(aNotte, MaxNottiImponibili) - daNotte);

        public static decimal Imposta(int notti, string codRiduzione, int daNotte = 0) =>
            NottiImponibili(daNotte, notti) * TariffaNotte * (100 - RiduzioneTBPRES.Esenzione(codRiduzione)) / 100m;

        public static bool TryParseData(string s, out DateTime d) =>
            DateTime.TryParseExact((s ?? "").Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);

        public static bool TryParseOra(string s, out TimeSpan t) =>
            TimeSpan.TryParseExact((s ?? "").Trim(), new[] { @"hh\:mm", @"h\:mm", @"hh\:mm\:ss" }, CultureInfo.InvariantCulture, out t);

        public static DateTime FineTrimestre(DateTime d)
        {
            int t = (d.Month - 1) / 3;
            return new DateTime(d.Year, t * 3 + 1, 1).AddMonths(3).AddDays(-1);
        }

        /// <summary>
        /// Genera i file TBPRES del soggiorno: uno per ogni trimestre in cui terminano dei pernottamenti.
        /// Un pernottamento appartiene al trimestre in cui termina (giorno successivo alla notte).
        /// Nel trimestre di arrivo la partenza è troncata all'ultimo giorno del trimestre;
        /// nel trimestre successivo si riporta il soggiorno intero con la data di arrivo effettiva.
        /// </summary>
        public static List<FileTBPRES> Genera(IList<OspiteTBPRES> ospiti, DateTime dataArrivo, int giorni,
                                             int stanza, TimeSpan oraArrivo, TimeSpan oraPartenza)
        {
            DateTime partenza = dataArrivo.AddDays(giorni);
            var files = new List<FileTBPRES>();

            // Trimestri che contengono la fine di almeno un pernottamento
            DateTime fine = FineTrimestre(dataArrivo.AddDays(1));
            while (true)
            {
                DateTime partenzaPeriodo = partenza < fine ? partenza : fine;
                if (partenzaPeriodo > dataArrivo)
                {
                    var f = new FileTBPRES
                    {
                        Anno = fine.Year,
                        Trimestre = (fine.Month - 1) / 3 + 1,
                        DataPartenza = partenzaPeriodo,
                        Troncato = partenzaPeriodo < partenza,
                    };
                    f.Righe.Add(Testata);
                    foreach (var o in ospiti)
                        f.Righe.Add(Record(o, dataArrivo, partenzaPeriodo, stanza, oraArrivo, oraPartenza));
                    files.Add(f);
                }
                if (partenza <= fine) break;
                fine = FineTrimestre(fine.AddDays(1));
            }
            return files;
        }

        /// <summary>
        /// Identificativo esterno ospite (10 cifre), deterministico: AAMMGG arrivo + stanza (2) + progressivo (2).
        /// Lo stesso ospite ha lo stesso ID in tutti i file del soggiorno.
        /// </summary>
        public static string IdOspite(DateTime dataArrivo, int stanza, int progressivo) =>
            dataArrivo.ToString("yyMMdd") + (stanza % 100).ToString("00") + (progressivo % 100).ToString("00");

        public static string Record(OspiteTBPRES o, DateTime arrivo, DateTime partenza, int stanza, TimeSpan oraArrivo, TimeSpan oraPartenza)
        {
            var rs = o.Schedina;
            string dataNascita = TryParseData(rs.DataNascita, out DateTime dn) ? dn.ToString("yyyyMMdd") : "";
            string dataRilascio = TryParseData(rs.DataRilascioDoc, out DateTime dr) ? dr.ToString("yyyyMMdd") : "";
            string sesso = rs.Sesso.Trim() == "1" ? "M" : rs.Sesso.Trim() == "2" ? "F" : "";

            var sb = new StringBuilder(LunghezzaRecord);
            sb.Append(N(stanza.ToString(), 7));                          //   1-7    PRG_STANZA
            sb.Append(arrivo.ToString("yyyyMMdd"));                      //   8-15   DATA_ARRIVO
            sb.Append(Ora(oraArrivo));                                   //  16-21   ORA_ARRIVO
            sb.Append(arrivo.ToString("yyyyMMdd"));                      //  22-29   DATA_PRIMA_NOTTE
            sb.Append(partenza.ToString("yyyyMMdd"));                    //  30-37   DATA_PARTENZA
            sb.Append(Ora(oraPartenza));                                 //  38-43   ORA_PARTENZA
            sb.Append("0");                                              //  44      FLG_PAGATO (0 = pagato)
            sb.Append(IdOspite(arrivo, stanza, o.Progressivo));          //  45-54   PRG_OSPITE_EXT
            sb.Append("00");                                             //  55-56   FILLER
            sb.Append(N(o.CodRiduzione, 2));                             //  57-58   COD_RIDUZIONE
            sb.Append(CodLimiteImposta);                                 //  59-60   COD_LIMITE_IMPOSTA
            sb.Append(A(rs.Cognome, 30));                                //  61-90   COGNOME
            sb.Append(A(rs.Nome, 30));                                   //  91-120  NOME
            sb.Append(A(rs.CodiceFiscale, 16));                          // 121-136  COD_FISCALE
            sb.Append(N(dataNascita, 8));                                // 137-144  DATA_NAS
            sb.Append(A("", 35));                                        // 145-179  FILLER
            sb.Append(A(rs.ProvinciaNascita, 2));                        // 180-181  PROV_NAS
            sb.Append(A("", 35));                                        // 182-216  FILLER
            sb.Append(A(rs.IndirizzoResidenza, 60));                     // 217-276  INDIRIZZO
            sb.Append(A(rs.CapResidenza, 5));                            // 277-281  CAP
            sb.Append(A("", 35));                                        // 282-316  FILLER
            sb.Append(A(rs.ProvinciaResidenza, 2));                      // 317-318  PROV_RES
            sb.Append(A("", 35));                                        // 319-353  FILLER
            sb.Append(A("", 20));                                        // 354-373  TELEFONO
            sb.Append(A("", 20));                                        // 374-393  FAX
            sb.Append(A("", 250));                                       // 394-643  EMAIL
            sb.Append(A("", 30));                                        // 644-673  FILLER
            sb.Append(A(rs.NumeroDoc, 20));                              // 674-693  NUM_DOC
            sb.Append(A("", 10));                                        // 694-703  FILLER
            sb.Append(N(dataRilascio, 8));                               // 704-711  DATA_RIL
            sb.Append("000");                                            // 712-714  PRIVACY1..3
            sb.Append(N(rs.TipoAlloggiato, 2));                          // 715-716  Cod_Tipo_Alloggiato
            sb.Append(N(rs.ComuneNascita, 9));                           // 717-725  Cod_Comune_Nascita
            sb.Append(N(rs.StatoNascita, 9));                            // 726-734  Cod_Stato_Nascita
            sb.Append(N(rs.Cittadinanza, 9));                            // 735-743  Cod_Cittadinanza
            sb.Append(N(rs.ComuneResidenza, 9));                         // 744-752  Cod_Comune_Residenza
            sb.Append(N(rs.StatoResidenza, 9));                          // 753-761  Cod_Stato_Residenza
            sb.Append(A(rs.TipoDoc, 5));                                 // 762-766  Cod_Tipo_Documento
            sb.Append(N(rs.LuogoRilascioDoc, 9));                        // 767-775  Luogo_Ril_Documento
            sb.Append(A(sesso, 1));                                      // 776      Sesso

            if (sb.Length != LunghezzaRecord)
                throw new InvalidOperationException($"Record TBPRES di lunghezza errata: {sb.Length} invece di {LunghezzaRecord}");
            return sb.ToString();
        }

        private static string Ora(TimeSpan t) => t.ToString(@"hhmmss");

        /// <summary>Campo numerico: zero-padded a sinistra; vuoto => zeri</summary>
        private static string N(string value, int length)
        {
            string v = new string((value ?? "").Where(char.IsDigit).ToArray());
            if (v.Length > length) v = v.Substring(v.Length - length);
            return v.PadLeft(length, '0');
        }

        /// <summary>Campo alfanumerico: maiuscolo, senza accenti, blank-padded a destra</summary>
        private static string A(string value, int length)
        {
            string v = SoloAscii((value ?? "").Trim().ToUpperInvariant());
            return v.Length > length ? v.Substring(0, length) : v.PadRight(length);
        }

        private static string SoloAscii(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c >= 32 && c < 127 ? c : ' ');
            }
            return sb.ToString();
        }
    }
}
