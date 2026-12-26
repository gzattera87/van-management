export type Ruolo = 'Amministratore' | 'Ufficio' | 'Operatore';

export interface AziendaMe {
  id: number;
  ragioneSociale: string;
  dipendenteId: number;
  ruolo: Ruolo;
  registraOre: boolean;
  /** Cambia quando cambia il logo; null se l'azienda non ne ha uno. */
  logoVersione: string | null;
  /** Lavora a partita IVA: niente ferie o malattia, solo indisponibilità. */
  collaboratore?: boolean;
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

// --- Elenchi ---

/** Stato di un elenco: quello che finisce nella query string. */
export interface QueryElenco {
  q: string;
  /** Campo di ordinamento, con "-" davanti per il verso discendente; vuoto = ordine predefinito. */
  ordina: string;
  pagina: number;
  disattivati: boolean;
  /** Filtri propri dell'elenco, es. tipo e categoria degli articoli. */
  filtri?: Record<string, string>;
}

export interface Pagina<T> {
  elementi: T[];
  totale: number;
}

// --- Dipendenti ---

/** Come è pagata la persona: assunta, oppure a partita IVA e collegata a un fornitore. */
export type RapportoPersona = 'Dipendente' | 'Collaboratore';

export interface Dipendente {
  id: number;
  nome: string;
  cognome: string;
  email: string;
  ruolo: Ruolo;
  registraOre: boolean;
  attivo: boolean;
  /** Collegato a un account (ha già fatto accesso con quell'email). */
  collegato: boolean;
  oreGiornata: number;
  rapporto: RapportoPersona;
  /** Fornitore che fattura il lavoro del collaboratore. */
  soggettoId: number | null;
  soggetto: string | null;
}

export type DipendenteInput = Pick<
  Dipendente,
  'nome' | 'cognome' | 'email' | 'ruolo' | 'registraOre' | 'oreGiornata' | 'rapporto' | 'soggettoId'
>;

/** Costo orario aziendale in vigore dalla data indicata. */
export interface Costo {
  id: number;
  dal: string;
  costoOrario: number;
}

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

// --- Unità di misura ---

export interface UnitaMisura {
  id: number;
  sigla: string;
  descrizione: string | null;
  ordine: number;
  /** Decimali ammessi nelle quantità (0–3). */
  decimali: number;
  /** L'unità delle ore: c'è in ogni azienda e non si modifica. */
  sistema: boolean;
  attivo: boolean;
}

export type UnitaMisuraInput = Pick<UnitaMisura, 'sigla' | 'descrizione' | 'attivo' | 'decimali'> & { ordine?: number };

// --- Impostazioni ---

export interface Impostazioni {
  ragioneSociale: string;
  partitaIva: string | null;
  codiceFiscale: string | null;
  sedeVia: string | null;
  sedeCap: string | null;
  sedeComune: string | null;
  sedeProvincia: string | null;
  telefono: string | null;
  email: string | null;
  pec: string | null;
  iban: string | null;
  notePiePagina: string | null;
  arrotondamentoMinuti: number;
  oreGiornata: number;
  /** Veicoli che l'officina ospita; null: nessun controllo. */
  postiOfficina?: number | null;
  /** "HH:mm:ss": quando parte il promemoria delle ore. */
  orarioPromemoria?: string | null;
  /** Fuso orario IANA dell'azienda, es. "Europe/Rome". */
  fusoOrario?: string | null;
  regimeFiscale?: string | null;
  reaUfficio?: string | null;
  reaNumero?: string | null;
  capitaleSociale?: number | null;
  socioUnico?: boolean | null;
  inLiquidazione?: boolean;
  prefissoFattura?: string | null;
  giorniPagamento?: number | null;
}

export interface StatoBackup {
  ultimaCopia: string | null;
  /** Più di 48 ore fa (o nessuna copia). */
  vecchia: boolean;
}

// --- Articoli ---

export type TipoArticolo = 'Materiale' | 'Servizio' | 'Assieme';
export const TIPI_ARTICOLO: TipoArticolo[] = ['Materiale', 'Servizio', 'Assieme'];

export interface Articolo {
  id: number;
  codice: string;
  descrizione: string;
  descrizioneEstesa: string | null;
  tipo: TipoArticolo;
  categoriaId: number | null;
  /** Nome della categoria, preceduto da quello della superiore. */
  categoria: string | null;
  unitaMisuraId: number;
  unita: string;
  prezzoListino: number;
  /** Solo dalla ricerca articoli: il prezzo nel listino richiesto. */
  prezzo?: number | null;
  costo: number | null;
  /** Calcolato dal server; null se non disponibile. */
  margine: number | null;
  aliquotaIvaId: number;
  pesoKg: number | null;
  codiceBarre: string | null;
  gestitoAMagazzino: boolean;
  scortaMinima: number | null;
  attivo: boolean;
}

/** Il codice non c'è: lo assegna il server. */
export type ArticoloInput = Omit<Articolo, 'id' | 'codice' | 'categoria' | 'unita' | 'margine' | 'prezzo'>;

export type ArticoloSimile = Pick<Articolo, 'id' | 'codice' | 'descrizione' | 'categoria' | 'prezzoListino' | 'attivo'>;

export interface CategoriaArticolo {
  id: number;
  nome: string;
  categoriaPadreId: number | null;
  ordine: number;
  attivo: boolean;
  /** Inizio dei codici degli articoli, da 1 a 6 lettere. */
  prefisso: string;
  /** Falso dopo il primo codice assegnato. */
  prefissoModificabile: boolean;
}

export type CategoriaInput = Pick<CategoriaArticolo, 'nome' | 'prefisso' | 'categoriaPadreId' | 'attivo'> & {
  ordine?: number;
};

export interface AliquotaIva {
  id: number;
  codice: string;
  descrizione: string;
  percentuale: number;
  natura: string | null;
  riferimentoNormativo: string | null;
  predefinita: boolean;
  attivo: boolean;
}

export type AliquotaInput = Omit<AliquotaIva, 'id'>;

export interface TipoLavorazione {
  id: number;
  nome: string;
  tariffaOraria: number;
  costoOrarioStandard: number;
  aliquotaIvaId: number;
  ordine: number;
  attivo: boolean;
}

export type LavorazioneInput = Omit<TipoLavorazione, 'id' | 'ordine'> & { ordine?: number };

export interface RichiestaListino {
  categoriaId: number | null;
  percentuale: number;
  passo: number;
  applica: boolean;
  impronta?: string;
}

export interface AggiornamentoListino {
  righe: { id: number; codice: string; descrizione: string; prezzoAttuale: number; prezzoNuovo: number }[];
  /** Articoli il cui prezzo cambia. */
  variati: number;
  impronta: string;
  applicato: boolean;
}
