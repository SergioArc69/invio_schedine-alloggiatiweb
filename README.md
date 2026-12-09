# invio_schedine-alloggiatiweb
Invio schedine su [AlloggiatiWeb*](https://alloggiatiweb.poliziadistato.it/PortaleAlloggiati/) tramite Username/Password e **WebServiceKey**.

L'applicazione **InvioSchedineAlloggiatiWeb** prevede l'invio delle schedine tramite il caricamento di un file .txt prodotto da strumenti esterni e contenente i record, ovvero tramite editing diretto delle singole schedine, secondo le [specifiche](https://alloggiatiweb.poliziadistato.it/PortaleAlloggiati/Download/Manuali/MANUALEWS.pdf) del Portale Alloggiati della Polizia di Stato.

L'applicazione consente anche il download della ricevuta in formato pdf, prodotta dal Portale Alloggiati, degli invii effettuati.

### File TBPRES per CityTax (imposta di soggiorno)
Dalle schedine del soggiorno corrente il pulsante **Genera file TBPRES** crea il flusso *CITYTAX++ PERNOTTAMENTI* (tracciato `TBPRES01`, specifiche in `Doc-TBPRES/`) da caricare su CityTax: ogni file si aggiunge alla comunicazione del trimestre, purché non sia già protocollata o pagata.
- Si indicano la camera, gli orari di arrivo/partenza e il codice riduzione di ogni ospite (ai minori di 14 anni è proposto il codice `02`); i valori vengono ricordati per i soggiorni successivi.
- Nella schedina, la sezione *Dati per CityTax* raccoglie dati facoltativi non previsti da AlloggiatiWeb (data di rilascio del documento, codice fiscale, residenza, codice riduzione): "Salva file Schedine" li scrive in un file a parte, `<nome>.citytax.csv`, che viene riletto al caricamento del `.txt`.
- Un soggiorno a cavallo di due trimestri produce due file: quello del primo trimestre, con partenza troncata all'ultimo giorno (`_parziale`), e quello del trimestre successivo con il soggiorno intero.

### NB: è in fase di sviluppo la nuova [versione per dispositivi mobili](https://github.com/SergioArc69/invio_schedine_alloggiatiweb_flutter) sviluppata in *Flutter* !
