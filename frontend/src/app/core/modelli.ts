export type Ruolo = 'Amministratore' | 'Operatore';

export interface AziendaMe {
  id: number;
  ragioneSociale: string;
  dipendenteId: number;
  ruolo: Ruolo;
  registraOre: boolean;
  /** Cambia quando cambia il logo; null se l'azienda non ne ha uno. */
  logoVersione: string | null;
}

export interface Me {
  id: number;
  email: string;
  nomeVisualizzato: string | null;
  gestorePiattaforma: boolean;
  aziende: AziendaMe[];
}

export interface AziendaPiattaforma {
  id: number;
  ragioneSociale: string;
  attiva: boolean;
  dipendentiAttivi: number;
  creatoIl: string;
}

// --- Anagrafiche (area amministrativa, con prezzi) ---

export type TipoCosto = 'Orario' | 'Unitario';

export interface Dipendente {
  id: number;
  nome: string;
  cognome: string;
  email: string;
  ruolo: Ruolo;
  registraOre: boolean;
  costoOrario: number | null;
  costoInternoOrario: number | null;
  /** Ore di lavoro al giorno: capienza giornaliera nella pianificazione (default 8). */
  oreGiornata: number;
  attivo: boolean;
  /** Collegato a un account (ha già fatto accesso con quell'email). */
  collegato: boolean;
}
export type DipendenteInput = Omit<Dipendente, 'id' | 'attivo' | 'collegato'>;

/** Invito attivo di un dipendente: il link da condividere o da mostrare come QR code. */
export interface Invito {
  id: number;
  link: string;
  scadeIl: string;
  creatoIl: string;
  creatoDaNome: string;
}

/** Quello che vede chi apre il link di invito. */
export interface AnteprimaInvito {
  aziendaId: number;
  ragioneSociale: string;
  nomeDipendente: string;
  invitanteNome: string;
  scadeIl: string;
  /** Il dipendente è già collegato all'utente corrente: non c'è nulla da accettare. */
  giaCollegato: boolean;
}

export interface TipoAttivita {
  id: number;
  nome: string;
  ordine: number;
  tariffaOraria: number | null;
  attivo: boolean;
}
export type TipoAttivitaInput = Pick<TipoAttivita, 'nome' | 'tariffaOraria' | 'attivo'>;

export interface UnitaMisura {
  id: number;
  sigla: string;
  descrizione: string | null;
  ordine: number;
  /** L'unità delle ore: c'è in ogni azienda e non si modifica. */
  sistema: boolean;
  attivo: boolean;
}
export type UnitaMisuraInput = Pick<UnitaMisura, 'sigla' | 'descrizione' | 'attivo'>;

export interface Attrezzatura {
  id: number;
  nome: string;
  tipoCosto: TipoCosto;
  costo: number;
  unitaMisuraId: number;
  /** Sigla dell'unità `unitaMisuraId`. */
  unitaMisura: string;
  ordine: number;
  attivo: boolean;
}
export type AttrezzaturaInput = Pick<Attrezzatura, 'nome' | 'tipoCosto' | 'costo' | 'attivo'> & {
  /** Ignorata per il costo orario. */
  unitaMisuraId: number | null;
};

export interface Mezzo {
  id: number;
  nome: string;
  targa: string | null;
  costoKm: number | null;
  attivo: boolean;
}
export type MezzoInput = Omit<Mezzo, 'id'>;

export type ModalitaChiusuraLavori = 'Totale' | 'Parziale';

export interface Impostazioni {
  ragioneSociale: string;
  partitaIva: string | null;
  costoKmPredefinito: number;
  aliquotaIva: number;
  arrotondamentoMinuti: number;
  contaAndataRitorno: boolean;
  /** Ore di una giornata: quanto vale un'assenza a giornata intera nel prospetto ore. */
  oreGiornata: number;
  /** Ora locale del promemoria giornaliero, "HH:mm:ss". */
  orarioPromemoria?: string;
  /** Fuso orario IANA dell'azienda, es. "Europe/Rome". */
  fusoOrario?: string;
  /** Come gli interventi registrati chiudono le voci della lista lavori (assente = invariata). */
  modalitaChiusuraLavori?: ModalitaChiusuraLavori;
}

// --- Clienti e distanze (area amministrativa) ---

export type TipoCliente = 'Privato' | 'Azienda' | 'Condominio' | 'Ente';
export type StatoDistanza = 'DaCalcolare' | 'Calcolata' | 'Manuale' | 'NonTrovato';

export interface IndirizzoCliente {
  id: number;
  etichetta: string | null;
  via: string;
  cap: string;
  comune: string;
  provincia: string;
  indirizzoCompleto: string;
  latitudine: number | null;
  longitudine: number | null;
  /** Km dalla sede, sola andata. */
  distanzaKm: number | null;
  statoDistanza: StatoDistanza;
  distanzaCalcolataIl: string | null;
  noteAccesso: string | null;
  predefinito: boolean;
  attivo: boolean;
}

export interface IndirizzoInput {
  etichetta: string | null;
  via: string;
  cap: string;
  comune: string;
  provincia: string;
  noteAccesso: string | null;
  predefinito?: boolean;
  attivo?: boolean;
}

export interface Cliente {
  id: number;
  tipo: TipoCliente;
  nome: string;
  partitaIva: string | null;
  codiceFiscale: string | null;
  codiceSdi: string | null;
  pec: string | null;
  email: string | null;
  telefono: string | null;
  note: string | null;
  addebitaTrasferta: boolean;
  daVerificare: boolean;
  attivo: boolean;
  indirizzi: IndirizzoCliente[];
}

/** Anagrafica del cliente; `indirizzi` solo alla creazione. */
export type ClienteInput = Omit<Cliente, 'id' | 'daVerificare' | 'indirizzi'> & { indirizzi?: IndirizzoInput[] };

export interface Sede {
  via: string | null;
  cap: string | null;
  comune: string | null;
  provincia: string | null;
  /** null = "Posizione non trovata". */
  latitudine: number | null;
  longitudine: number | null;
  /** Indirizzi la cui distanza va rifatta (sede cambiata o mai calcolata). */
  daRicalcolare: number;
}
export type SedeInput = Pick<IndirizzoInput, 'via' | 'cap' | 'comune' | 'provincia'>;

export interface EsitoRicalcolo { elaborati: number; rimanenti: number }

// --- Clienti per gli operatori (niente dati fiscali né distanze) ---

export interface IndirizzoOperatore {
  id: number;
  etichetta: string | null;
  indirizzoCompleto: string;
  latitudine: number | null;
  longitudine: number | null;
  noteAccesso: string | null;
  predefinito: boolean;
}

export interface ClienteOperatore { id: number; nome: string; indirizzi: IndirizzoOperatore[] }

/** Link gratuito a Google Maps (nessuna API a consumo). */
export const urlMaps = (lat: number, lng: number) => `https://www.google.com/maps/search/?api=1&query=${lat},${lng}`;

// --- Cataloghi per l'inserimento (senza prezzi) ---

export interface Cataloghi {
  attivita: { id: number; nome: string }[];
  attrezzature: { id: number; nome: string; tipoCosto: TipoCosto; unitaMisura: string }[];
  mezzi: { id: number; nome: string; targa: string | null }[];
  passoMinuti: number;
  /** Colleghi indicabili come presenti (attivi, con ore), escluso chi chiede. */
  colleghi?: Collega[];
}

export interface Collega { id: number; nome: string; cognome: string }

// --- Interventi ---

export interface RigaAttivitaIntervento { tipoAttivitaId: number; nome: string; minuti: number; descrizione: string | null }
export interface UtilizzoIntervento { attrezzaturaId: number; nome: string; unitaMisura: string; quantita: number }

/** Intervento come lo vede chi lo registra: niente tariffe, costi né importi. */
export interface Intervento {
  id: number;
  /** yyyy-MM-dd */
  data: string;
  clienteId: number;
  clienteNome: string;
  indirizzoClienteId: number;
  indirizzo: string;
  indirizzoEtichetta: string | null;
  /** null = nessun mezzo (passeggero di un collega). */
  mezzoId: number | null;
  mezzoNome: string | null;
  kmManuali: number | null;
  note: string | null;
  minutiTotali: number;
  attivita: RigaAttivitaIntervento[];
  attrezzature: UtilizzoIntervento[];
  /** Es. `oltre-10-ore`. */
  avvisi: string[];
  /** Colleghi a cui è stata mandata una proposta (lavoro di squadra). */
  colleghiIds?: number[];
}

export interface InterventoInput {
  /** Solo nell'area amministrativa: per gli operatori l'intervento è sempre di chi lo registra. */
  dipendenteId?: number | null;
  data: string;
  clienteId: number;
  indirizzoClienteId: number;
  mezzoId: number | null;
  kmManuali: number | null;
  note: string | null;
  attivita: { tipoAttivitaId: number; minuti: number; descrizione: string | null }[];
  attrezzature: { attrezzaturaId: number; quantita: number }[];
  /** Colleghi presenti, che ricevono una proposta; assente = proposte invariate (in modifica). */
  colleghiIds?: number[];
  /** Lavoro pianificato svolto da questo intervento; conta solo alla creazione. */
  lavoroPianificatoId?: number | null;
  /** UUID generato sul dispositivo: un nuovo intervento inviato due volte con la stessa chiave non si duplica. */
  chiaveClient?: string;
}

export const AVVISO_OLTRE_10_ORE = 'oltre-10-ore';
/** Intervento in un giorno coperto da un'assenza a giornata intera. */
export const AVVISO_ASSENZA = 'assenza-giornata-intera';

// --- Assenze e prospetto ore ---

export type TipoAssenza = 'Ferie' | 'Permesso' | 'Malattia' | 'Maltempo' | 'Infortunio' | 'Altro';
export const TIPI_ASSENZA: TipoAssenza[] = ['Ferie', 'Permesso', 'Malattia', 'Maltempo', 'Infortunio', 'Altro'];

export interface Assenza {
  id: number;
  dipendenteId: number;
  dipendenteNome: string;
  /** yyyy-MM-dd */
  data: string;
  tipo: TipoAssenza;
  giornataIntera: boolean;
  /** Solo per le assenze a ore. */
  minuti: number | null;
  note: string | null;
}

/** In creazione `al` apre un intervallo (un'assenza per ogni giorno lavorativo); in modifica vale un giorno solo. */
export interface AssenzaInput {
  dipendenteId?: number | null;
  dal: string;
  al?: string | null;
  tipo: TipoAssenza;
  giornataIntera: boolean;
  minuti: number | null;
  note: string | null;
}

export interface AssenzaOre { tipo: TipoAssenza; minuti: number }
export interface CellaOre { data: string; minutiLavorati: number; assenze: AssenzaOre[] }
/** `assenze` ha sempre tutti i tipi, nell'ordine di {@link TIPI_ASSENZA}. */
export interface TotaliOre { minutiLavorati: number; assenze: AssenzaOre[]; minutiTotali: number }

/** Prospetto ore del mese per le paghe: solo ore, nessun importo. */
export interface ProspettoOre {
  anno: number;
  mese: number;
  oreGiornata: number;
  giorni: { data: string; lavorativo: boolean }[];
  dipendenti: { id: number; nome: string; celle: CellaOre[]; totali: TotaliOre }[];
  totaliGiorni: TotaliOre[];
  totali: TotaliOre;
}

// --- Inserimento rapido e lavoro di squadra ---

export interface Suggerimenti {
  /** Ultimi indirizzi distinti del dipendente, dal più recente. */
  indirizziRecenti: { clienteId: number; indirizzoClienteId: number; data: string }[];
  /** Più usati negli ultimi 60 giorni. */
  attivitaFrequenti: number[];
  attrezzatureFrequenti: number[];
  ultimoMezzoId: number | null;
}

export type RigaAttivitaInput = InterventoInput['attivita'][number];

/** Proposta di intervento ricevuta da un collega (attività e durate dell'intervento d'origine). */
export interface Proposta {
  id: number;
  data: string;
  mittenteId: number;
  mittente: string;
  clienteId: number;
  clienteNome: string;
  indirizzoClienteId: number;
  indirizzo: string;
  indirizzoEtichetta: string | null;
  minutiTotali: number;
  attivita: RigaAttivitaIntervento[];
  /** Il mese è ancora modificabile per chi chiede. */
  confermabile: boolean;
}

export interface GiornoRiepilogo { data: string; minuti: number; clienti: string[] }
export interface RiepilogoMese { giorni: GiornoRiepilogo[]; minutiTotali: number }

/** Intervento nell'area amministrativa, con prezzi applicati e importi. */
export interface InterventoAdmin extends Omit<Intervento, 'attivita' | 'attrezzature'> {
  dipendenteId: number;
  dipendenteNome: string;
  kmTrasferta: number | null;
  costoKmApplicato: number | null;
  distanzaMancante: boolean;
  importoManodopera: number;
  importoAttrezzature: number;
  importoTrasferta: number;
  importoTotale: number;
  creatoDaId: number;
  modificatoDaId: number;
  modificatoIl: string;
  attivita: (RigaAttivitaIntervento & { tariffaApplicata: number; importo: number })[];
  attrezzature: (UtilizzoIntervento & { tipoCostoApplicato: TipoCosto; costoApplicato: number; importo: number })[];
}

export interface TotaliInterventi {
  interventi: number;
  minuti: number;
  manodopera: number;
  attrezzature: number;
  trasferta: number;
  totale: number;
  anomalie: number;
}

export interface PaginaInterventi { elementi: InterventoAdmin[]; pagina: number; perPagina: number; totali: TotaliInterventi }

export interface FiltroInterventi {
  anno: number;
  mese: number;
  dipendenteId?: number | null;
  clienteId?: number | null;
  anomalie?: boolean;
  pagina?: number;
  perPagina?: number;
}

// --- Chiusura mensile ---

export type StatoPeriodo = 'Aperto' | 'InVerifica' | 'Chiuso';
export type StatoFatturazione = 'DaFatturare' | 'Fatturato' | 'NonDaFatturare';
export type TipoAnomalia =
  | 'GiornoSenzaOre' | 'DistanzaMancante' | 'TrasfertaDoppia' | 'GiornataLunga' | 'ClienteDaVerificare' | 'PrezziNonAggiornati'
  | 'PropostaInAttesa';

/** Stato del mese per la UI di tutti: `modificabile` vale per il ruolo di chi chiede. */
export interface StatoMese { anno: number; mese: number; stato: StatoPeriodo; modificabile: boolean }

export interface MeseAnno {
  mese: number;
  stato: StatoPeriodo;
  interventi: number;
  minuti: number;
  imponibile: number;
  clientiDaFatturare: number;
  clientiTotaleCambiato: number;
}

export interface Anomalia {
  /** Stabile: serve per "Ignora". */
  chiave: string;
  tipo: TipoAnomalia;
  descrizione: string;
  /** Impedisce la chiusura e non si può ignorare. */
  bloccante: boolean;
  data: string | null;
  dipendenteId: number | null;
  clienteId: number | null;
  interventiIds: number[];
}

export interface RegistroPeriodo { daStato: StatoPeriodo; aStato: StatoPeriodo; motivo: string | null; dipendente: string; il: string }

export interface Periodo {
  anno: number;
  mese: number;
  stato: StatoPeriodo;
  chiusoIl: string | null;
  registro: RegistroPeriodo[];
  kpi: { interventi: number; minuti: number; clienti: number; dipendenti: number; imponibile: number };
  anomalie: Anomalia[];
  anomalieIgnorate: number;
  clientiFatturati: number;
  clientiDaFatturare: number;
}

export interface Ricalcolo {
  totaleAttuale: number;
  totaleNuovo: number;
  variazioni: { interventoId: number; data: string; dipendente: string; cliente: string; prima: number; dopo: number }[];
}

export interface Fatturazione {
  stato: StatoFatturazione;
  numeroFattura: string | null;
  dataFattura: string | null;
  totaleFatturato: number | null;
  note: string | null;
  /** Fatturato, ma il totale è cambiato dopo la fattura. */
  totaleCambiato: boolean;
}

export interface FatturazioneInput { stato: StatoFatturazione; numeroFattura: string | null; dataFattura: string | null; note: string | null }

export interface RiepilogoCliente {
  clienteId: number;
  nome: string;
  minuti: number;
  manodopera: number;
  attrezzature: number;
  trasferte: number;
  imponibile: number;
  iva: number;
  totale: number;
  fatturazione: Fatturazione;
  /** Solo per i clienti a canone: canone del mese, voci extra e valore a consuntivo di quanto compreso. */
  canone?: number | null;
  extra?: number | null;
  valoreConsuntivoCompreso?: number | null;
}

export interface RiepilogoClienti {
  anno: number;
  mese: number;
  stato: StatoPeriodo;
  clienti: RiepilogoCliente[];
  minuti: number;
  imponibile: number;
  iva: number;
  totale: number;
}

export interface VoceRiepilogo { voce: string; minuti: number; importo: number; compresa?: boolean }

export interface InterventoReport {
  id: number;
  data: string;
  dipendenteId: number;
  dipendente: string;
  attivita: { attivita: string; descrizione: string | null; minuti: number; tariffa: number; importo: number; compresa?: boolean }[];
  attrezzature: { attrezzatura: string; quantita: number; unita: string; costo: number; importo: number; compreso?: boolean }[];
  trasferta: { mezzo: string; km: number | null; costoKm: number | null; importo: number; compresa?: boolean } | null;
  minuti: number;
  totale: number;
}

export interface ReportCliente {
  azienda: { ragioneSociale: string; partitaIva: string | null; sede: string | null };
  cliente: { id: number; nome: string; tipo: TipoCliente; partitaIva: string | null; codiceFiscale: string | null; codiceSdi: string | null; pec: string | null; email: string | null };
  anno: number;
  mese: number;
  statoPeriodo: StatoPeriodo;
  provvisorio: boolean;
  indirizzi: { indirizzoId: number; etichetta: string | null; indirizzo: string; interventi: InterventoReport[]; minuti: number; subtotale: number }[];
  perAttivita: VoceRiepilogo[];
  perDipendente: VoceRiepilogo[];
  minuti: number;
  manodopera: number;
  attrezzature: number;
  trasferte: number;
  imponibile: number;
  aliquotaIva: number;
  iva: number;
  totale: number;
  fatturazione: Fatturazione;
  canone?: CanoneReport | null;
}

export type FormatoPdf = 'dettagliato' | 'sintetico';

// --- Canoni ---

export interface AttivitaCompresa { id: number; nome: string }

/** Contratto di canone mensile di un cliente; `dal` è il primo giorno e `al` l'ultimo giorno di un mese. */
export interface ContrattoCanone {
  id: number;
  clienteId: number;
  importoMensile: number;
  dal: string;
  al: string | null;
  comprendeTrasferte: boolean;
  comprendeAttrezzature: boolean;
  note: string | null;
  attivita: AttivitaCompresa[];
}

export interface ContrattoCanoneInput {
  importoMensile: number;
  dal: string;
  al: string | null;
  comprendeTrasferte: boolean;
  comprendeAttrezzature: boolean;
  note: string | null;
  attivitaIds: number[];
}

/** Canone di un cliente nel mese: `extra` sono le voci non comprese; `valoreConsuntivoCompreso` non va mai al cliente. */
export interface CanoneReport {
  contrattoId: number;
  dal: string;
  al: string | null;
  importo: number;
  modificato: boolean;
  extra: number;
  valoreConsuntivoCompreso: number;
  comprendeTrasferte: boolean;
  comprendeAttrezzature: boolean;
  attivitaComprese: string[];
}

// --- Pianificazione dei lavori (senza prezzi) ---

export type StatoAssegnazione = 'DaFare' | 'Svolto' | 'NonSvolto';
export type StatoLavoro = 'Pianificato' | 'Annullato';

export interface AttivitaPrevista { tipoAttivitaId: number; nome: string; minuti: number | null; descrizione: string | null }

export interface AssegnazioneLavoro {
  dipendenteId: number;
  nome: string;
  cognome: string;
  stato: StatoAssegnazione;
  /** Assenza a giornata intera nella data del lavoro. */
  assente: boolean;
  interventoId: number | null;
}

export interface LavoroPianificato {
  id: number;
  /** yyyy-MM-dd */
  data: string;
  /** HH:mm:ss; null = giornata intera. */
  oraInizio: string | null;
  clienteId: number;
  clienteNome: string;
  indirizzoClienteId: number;
  indirizzo: string;
  indirizzoEtichetta: string | null;
  note: string | null;
  stato: StatoLavoro;
  minutiPrevisti: number | null;
  attivita: AttivitaPrevista[];
  dipendenti: AssegnazioneLavoro[];
  /** Voce della lista lavori da cui nasce. */
  lavoroDaFareId?: number | null;
  lavoroDaFareDescrizione?: string | null;
}

export interface LavoroPianificatoInput {
  data: string;
  oraInizio: string | null;
  clienteId: number;
  indirizzoClienteId: number;
  dipendentiIds: number[];
  attivita: { tipoAttivitaId: number; minuti: number | null; descrizione: string | null }[];
  note: string | null;
  lavoroDaFareId?: number | null;
}

/** Spostamento di un lavoro: nuova data e/o sostituzione di un assegnato (i due id insieme o nessuno). */
export interface SpostaLavoroInput {
  data: string;
  daDipendenteId?: number | null;
  aDipendenteId?: number | null;
}

/** Occupazione di un dipendente in un giorno: minuti pianificati su capienza (ore di lavoro meno assenze). */
export interface OccupazioneDipendente {
  dipendenteId: number;
  minutiPianificati: number;
  minutiCapienza: number;
  /** Almeno un lavoro senza durate previste: il valore è stimato. */
  stima: boolean;
  assenteGiornata: boolean;
  minutiAssenza: number;
  oreGiornata: number;
}

/** Occupazione di un giorno: totali della squadra e dettaglio per dipendente. */
export interface GiornoOccupazione {
  /** yyyy-MM-dd */
  data: string;
  minutiPianificati: number;
  minutiCapienza: number;
  stima: boolean;
  dipendenti: OccupazioneDipendente[];
}

export interface Occupazione { giorni: GiornoOccupazione[] }

/** Un proprio lavoro nell'agenda. */
export interface AgendaVoce {
  lavoroId: number;
  data: string;
  oraInizio: string | null;
  clienteId: number;
  clienteNome: string;
  indirizzoClienteId: number;
  indirizzo: string;
  indirizzoEtichetta: string | null;
  indirizzoCompleto: string;
  attivita: AttivitaPrevista[];
  note: string | null;
  colleghi: string[];
  stato: StatoAssegnazione;
  interventoId: number | null;
}

/** Link del proprio feed iCalendar. */
export interface LinkCalendario { url: string; webcalUrl: string; googleUrl: string }

// --- Lista lavori e simulazione (senza prezzi) ---

export type StatoLavoroDaFare = 'DaPianificare' | 'InParte' | 'Pianificato' | 'Chiuso' | 'Parziale';

export interface LavoroDaFare {
  id: number;
  tipoAttivitaId: number;
  tipoAttivitaNome: string;
  descrizione: string;
  clienteId: number;
  clienteNome: string;
  indirizzoClienteId: number;
  indirizzo: string;
  indirizzoEtichetta: string | null;
  dipendentePreferitoId: number | null;
  dipendentePreferitoNome: string | null;
  /** Stima in minuti-persona. */
  stimaMinuti: number;
  /** yyyy-MM-dd */
  nonPrimaDel: string | null;
  entroIl: string | null;
  note: string | null;
  stato: StatoLavoroDaFare;
  minutiPianificati: number;
  minutiResidui: number;
  minutiOltre: number;
  /** Almeno un lavoro collegato non ha durate previste. */
  stima: boolean;
  scaduta: boolean;
  /** Ore già registrate dagli interventi dei lavori collegati. */
  minutiRegistrati: number;
  /** Chiusa per le ore registrate (non a mano). */
  chiusuraAutomatica: boolean;
  /** Riaperta a mano: resta aperta anche se le ore registrate la chiuderebbero. */
  riaperta: boolean;
}

export interface LavoroDaFareInput {
  tipoAttivitaId: number;
  descrizione: string;
  clienteId: number;
  indirizzoClienteId: number;
  dipendentePreferitoId: number | null;
  stimaMinuti: number;
  nonPrimaDel: string | null;
  entroIl: string | null;
  note: string | null;
}

export type SegnalazioneProposta = 'Scaduta' | 'NonAlPreferito' | 'PosizioneSconosciuta';
export type MotivoNonCollocata = 'InizioDopoLaSettimana' | 'CapienzaInsufficienteEntroScadenza' | 'CapienzaInsufficiente'
  | 'AnagraficaDisattivata' | 'ResiduoSottoIlPasso';

export interface PropostaSimulazione {
  lavoroDaFareId: number;
  descrizione: string;
  clienteId: number;
  clienteNome: string;
  indirizzo: string;
  data: string;
  /** HH:mm:ss */
  oraInizio: string;
  dipendenteId: number;
  minuti: number;
  /** Posizione nel giro della giornata del dipendente. */
  ordine: number;
  segnalazioni: SegnalazioneProposta[];
}

export interface NonCollocata { lavoroDaFareId: number; descrizione: string; minutiNonCollocati: number; motivo: MotivoNonCollocata }

export interface Simulazione {
  dal: string;
  al: string;
  proposte: PropostaSimulazione[];
  nonCollocate: NonCollocata[];
  /** Occupazione dei giorni simulati con le proposte già incluse. */
  occupazione: Occupazione;
}

export type PropostaInput = Pick<PropostaSimulazione, 'lavoroDaFareId' | 'data' | 'oraInizio' | 'dipendenteId' | 'minuti'>;
