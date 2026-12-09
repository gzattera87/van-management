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

// --- Cataloghi per l'inserimento (senza prezzi) ---

export interface Cataloghi {
  attivita: { id: number; nome: string }[];
  attrezzature: { id: number; nome: string; tipoCosto: TipoCosto; unitaMisura: string }[];
  mezzi: { id: number; nome: string; targa: string | null }[];
  passoMinuti: number;
}
