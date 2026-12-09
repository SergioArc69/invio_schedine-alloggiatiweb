using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace InvioSchedineAlloggiatiWeb.Misc
{
    /// <summary>
    /// Verifica del codice fiscale delle persone fisiche (DM 23/12/1976):
    /// formato (con omocodia), carattere di controllo e coerenza con cognome, nome, data di nascita e sesso.
    /// Il codice catastale del luogo di nascita non è verificabile: le tabelle AlloggiatiWeb non lo riportano.
    /// </summary>
    public static class CodiceFiscale
    {
        // Lettere che sostituiscono le cifre in caso di omocodia (0..9)
        private const string Omocodia = "LMNPQRSTUV";
        private const string Mesi = "ABCDEHLMPRST";

        private static readonly Regex Formato = new Regex(
            "^[A-Z]{6}[0-9LMNPQRSTUV]{2}[ABCDEHLMPRST][0-9LMNPQRSTUV]{2}[A-Z][0-9LMNPQRSTUV]{3}[A-Z]$",
            RegexOptions.Compiled);

        // Valori dei caratteri in posizione dispari (1a, 3a, ...): cifre 0-9 e lettere A-Z
        private static readonly int[] Dispari =
            { 1, 0, 5, 7, 9, 13, 15, 17, 19, 21, 2, 4, 18, 20, 11, 3, 6, 8, 12, 14, 16, 10, 22, 25, 24, 23 };

        /// <summary>Esito della verifica</summary>
        public class Esito
        {
            /// <summary>Errore formale (formato o carattere di controllo): il codice non è valido</summary>
            public string ErroreFormale { get; set; }

            /// <summary>Dati anagrafici non coerenti con il codice</summary>
            public List<string> Incoerenze { get; } = new List<string>();

            public bool Valido => ErroreFormale == null;
            public bool Coerente => Valido && Incoerenze.Count == 0;
        }

        /// <summary>
        /// Verifica il codice fiscale; i dati anagrafici nulli o vuoti non vengono confrontati.
        /// </summary>
        /// <param name="sesso">"M"/"F" oppure "1"/"2" (codifica AlloggiatiWeb)</param>
        public static Esito Verifica(string codice, string cognome = null, string nome = null, DateTime? dataNascita = null, string sesso = null)
        {
            var esito = new Esito();
            string cf = (codice ?? "").Trim().ToUpperInvariant();

            if (cf.Length != 16)
            {
                esito.ErroreFormale = "deve essere di 16 caratteri";
                return esito;
            }
            if (!Formato.IsMatch(cf))
            {
                esito.ErroreFormale = "formato non valido";
                return esito;
            }
            if (CarattereControllo(cf.Substring(0, 15)) != cf[15])
            {
                esito.ErroreFormale = "carattere di controllo errato";
                return esito;
            }

            // Ripristina le cifre sostituite per omocodia (posizioni 7-8, 10-11, 13-15)
            char[] c = cf.ToCharArray();
            foreach (int i in new[] { 6, 7, 9, 10, 12, 13, 14 })
                if (!char.IsDigit(c[i])) c[i] = (char)('0' + Omocodia.IndexOf(c[i]));
            cf = new string(c);

            if (!string.IsNullOrWhiteSpace(cognome) && CodiceCognome(cognome) != cf.Substring(0, 3))
                esito.Incoerenze.Add($"cognome (atteso {CodiceCognome(cognome)}, nel codice {cf.Substring(0, 3)})");
            if (!string.IsNullOrWhiteSpace(nome) && CodiceNome(nome) != cf.Substring(3, 3))
                esito.Incoerenze.Add($"nome (atteso {CodiceNome(nome)}, nel codice {cf.Substring(3, 3)})");

            int anno = int.Parse(cf.Substring(6, 2));
            int mese = Mesi.IndexOf(cf[8]) + 1;
            int giorno = int.Parse(cf.Substring(9, 2));
            bool femmina = giorno > 40;
            if (femmina) giorno -= 40;
            if (giorno < 1 || giorno > 31)
            {
                esito.ErroreFormale = "giorno di nascita non valido";
                return esito;
            }

            if (dataNascita.HasValue)
            {
                DateTime d = dataNascita.Value;
                if (d.Year % 100 != anno || d.Month != mese || d.Day != giorno)
                    esito.Incoerenze.Add($"data di nascita (nel codice {giorno:00}/{mese:00}/..{anno:00})");
            }

            string s = (sesso ?? "").Trim().ToUpperInvariant();
            if (s == "1") s = "M";
            if (s == "2") s = "F";
            if ((s == "M" && femmina) || (s == "F" && !femmina))
                esito.Incoerenze.Add($"sesso (nel codice {(femmina ? "F" : "M")})");

            return esito;
        }

        public static char CarattereControllo(string primi15)
        {
            int somma = 0;
            for (int i = 0; i < 15; i++)
            {
                char ch = primi15[i];
                int v = char.IsDigit(ch) ? ch - '0' : ch - 'A';
                somma += i % 2 == 0 ? Dispari[v] : v;     // i = 0 è la 1a posizione (dispari)
            }
            return (char)('A' + somma % 26);
        }

        public static string CodiceCognome(string cognome)
        {
            string l = SoloLettere(cognome);
            string codice = Consonanti(l) + Vocali(l) + "XXX";
            return codice.Substring(0, 3);
        }

        public static string CodiceNome(string nome)
        {
            string l = SoloLettere(nome);
            string cons = Consonanti(l);
            if (cons.Length >= 4)
                return $"{cons[0]}{cons[2]}{cons[3]}";
            return (cons + Vocali(l) + "XXX").Substring(0, 3);
        }

        private static string Consonanti(string s) => new string(s.Where(ch => "AEIOU".IndexOf(ch) < 0).ToArray());
        private static string Vocali(string s) => new string(s.Where(ch => "AEIOU".IndexOf(ch) >= 0).ToArray());

        // Maiuscolo, senza accenti, solo lettere A-Z
        private static string SoloLettere(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in (s ?? "").ToUpperInvariant().Normalize(NormalizationForm.FormD))
                if (ch >= 'A' && ch <= 'Z') sb.Append(ch);
            return sb.ToString();
        }
    }
}
