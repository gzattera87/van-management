export type Ruolo = 'Amministratore' | 'Ufficio' | 'Operatore';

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

// --- Elenchi ---

/** Stato di un elenco: quello che finisce nella query string. */
export interface QueryElenco {
  q: string;
  /** Campo di ordinamento, con "-" davanti per il verso discendente; vuoto = ordine predefinito. */
  ordina: string;
  pagina: number;
  disattivati: boolean;
}

export interface Pagina<T> {
  elementi: T[];
  totale: number;
}

// --- Dipendenti ---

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
}

export type DipendenteInput = Pick<Dipendente, 'nome' | 'cognome' | 'email' | 'ruolo' | 'registraOre' | 'oreGiornata'>;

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
  /** Fuso orario IANA dell'azienda, es. "Europe/Rome". */
  fusoOrario?: string | null;
}

export interface StatoBackup {
  ultimaCopia: string | null;
  /** Più di 48 ore fa (o nessuna copia). */
  vecchia: boolean;
}
