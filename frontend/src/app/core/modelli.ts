export type Ruolo = 'Amministratore' | 'Operatore';

export interface AziendaMe {
  id: number;
  ragioneSociale: string;
  dipendenteId: number;
  ruolo: Ruolo;
  registraOre: boolean;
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
  attivo: boolean;
  /** Collegato a un account (ha già fatto accesso con quell'email). */
  collegato: boolean;
}
export type DipendenteInput = Omit<Dipendente, 'id' | 'attivo' | 'collegato'>;

export interface TipoAttivita {
  id: number;
  nome: string;
  ordine: number;
  tariffaOraria: number | null;
  attivo: boolean;
}
export type TipoAttivitaInput = Pick<TipoAttivita, 'nome' | 'tariffaOraria' | 'attivo'>;

export interface Attrezzatura {
  id: number;
  nome: string;
  tipoCosto: TipoCosto;
  costo: number;
  unitaMisura: string;
  ordine: number;
  attivo: boolean;
}
export type AttrezzaturaInput = Pick<Attrezzatura, 'nome' | 'tipoCosto' | 'costo' | 'unitaMisura' | 'attivo'>;

export interface Mezzo {
  id: number;
  nome: string;
  targa: string | null;
  costoKm: number | null;
  attivo: boolean;
}
export type MezzoInput = Omit<Mezzo, 'id'>;

export interface Impostazioni {
  ragioneSociale: string;
  partitaIva: string | null;
  costoKmPredefinito: number;
  aliquotaIva: number;
  arrotondamentoMinuti: number;
  contaAndataRitorno: boolean;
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
}
