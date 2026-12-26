/** Modello dell'editor del preventivo: righe in modifica, richiesta al server e ritorno dei valori. */
import { numero } from './formati';
import type {
  Preventivo,
  PreventivoRichiesta,
  RigaPreventivo,
  RigaProposta,
  SezionePreventivo,
  TipoRiga,
} from './preventivi.service';

/** I campi numerici arrivano dagli input come testo, vuoto compreso. */
export type Numero = number | string | null;

export interface RigaEditor {
  /** Identifica la riga nel client, anche prima che abbia un id. */
  chiave: number;
  id: number | null;
  tipo: TipoRiga;
  articoloId: number | null;
  tipoLavorazioneId: number | null;
  distintaBaseId: number | null;
  codice: string | null;
  descrizione: string;
  unitaMisura: string;
  quantita: Numero;
  prezzoUnitario: Numero;
  costoUnitario: Numero;
  scontoPercento: Numero;
  aliquotaIvaId: number | null;
  mostraComponenti: boolean;
  importo: number | null;
}

export interface SezioneEditor {
  chiave: number;
  id: number | null;
  titolo: string;
  facoltativa: boolean;
  selezionata: boolean;
  importo: number | null;
  righe: RigaEditor[];
}

export interface Testata {
  soggettoId: number;
  veicoloId: number | null;
  oggetto: string;
  data: string;
  validoFino: string;
  rapido: boolean;
  scontoPercento: Numero;
  condizioniPagamento: string;
  note: string;
  noteInterne: string;
  listinoId: number | null;
  condizionePagamentoId: number | null;
  modalitaPagamentoId: number | null;
}

let contatore = 0;
const chiave = () => ++contatore;

export function rigaVuota(tipo: TipoRiga, descrizione = ''): RigaEditor {
  return {
    chiave: chiave(),
    id: null,
    tipo,
    articoloId: null,
    tipoLavorazioneId: null,
    distintaBaseId: null,
    codice: null,
    descrizione,
    unitaMisura: '',
    quantita: tipo === 'Nota' ? null : 1,
    prezzoUnitario: null,
    costoUnitario: null,
    scontoPercento: null,
    aliquotaIvaId: null,
    mostraComponenti: false,
    importo: null,
  };
}

export function rigaDaProposta(p: RigaProposta): RigaEditor {
  return {
    ...rigaVuota(p.tipo, p.descrizione),
    articoloId: p.articoloId,
    tipoLavorazioneId: p.tipoLavorazioneId,
    distintaBaseId: p.distintaBaseId,
    codice: p.codice,
    unitaMisura: p.unitaMisura,
    prezzoUnitario: p.prezzoUnitario,
    costoUnitario: p.costoUnitario,
    aliquotaIvaId: p.aliquotaIvaId,
  };
}

export function sezioneVuota(titolo = ''): SezioneEditor {
  return { chiave: chiave(), id: null, titolo, facoltativa: false, selezionata: false, importo: null, righe: [] };
}

function daRiga(r: RigaPreventivo): RigaEditor {
  return {
    chiave: chiave(),
    id: r.id,
    tipo: r.tipo,
    articoloId: r.articoloId,
    tipoLavorazioneId: r.tipoLavorazioneId,
    distintaBaseId: r.distintaBaseId,
    codice: r.codice,
    descrizione: r.descrizione,
    unitaMisura: r.unitaMisura ?? '',
    quantita: r.tipo === 'Nota' ? null : r.quantita,
    prezzoUnitario: r.tipo === 'Nota' ? null : r.prezzoUnitario,
    costoUnitario: r.costoUnitario,
    scontoPercento: r.scontoPercento || null,
    aliquotaIvaId: r.aliquotaIvaId,
    mostraComponenti: r.mostraComponenti,
    importo: r.importo,
  };
}

function daSezione(s: SezionePreventivo): SezioneEditor {
  return { ...s, chiave: chiave(), titolo: s.titolo ?? '', righe: s.righe.map(daRiga) };
}

/** Sempre almeno una sezione in cui scrivere. */
export function sezioniDa(p: Preventivo): SezioneEditor[] {
  return p.sezioni.length ? p.sezioni.map(daSezione) : [sezioneVuota()];
}

export function testataDa(p: Preventivo): Testata {
  return {
    soggettoId: p.soggettoId,
    veicoloId: p.veicoloId,
    oggetto: p.oggetto,
    data: p.data,
    validoFino: p.validoFino,
    rapido: p.rapido,
    scontoPercento: p.scontoPercento || null,
    condizioniPagamento: p.condizioniPagamento ?? '',
    note: p.note ?? '',
    noteInterne: p.noteInterne ?? '',
    listinoId: p.listinoId,
    condizionePagamentoId: p.condizionePagamentoId,
    modalitaPagamentoId: p.modalitaPagamentoId,
  };
}

const testo = (s: string) => s.trim() || null;

export function richiesta(
  t: Testata,
  sezioni: SezioneEditor[],
  xmin?: number,
  ricalcolaPrezzi = false,
): PreventivoRichiesta {
  // Una sezione lasciata vuota e senza titolo è solo il posto dove scrivere: non si salva.
  const piene = sezioni.filter((s) => s.id !== null || s.righe.length || s.titolo.trim());
  return {
    soggettoId: t.soggettoId,
    oggetto: t.oggetto,
    veicoloId: t.veicoloId,
    data: t.data || null,
    validoFino: t.validoFino || null,
    rapido: t.rapido,
    scontoPercento: numero(t.scontoPercento) ?? 0,
    condizioniPagamento: testo(t.condizioniPagamento),
    note: testo(t.note),
    noteInterne: testo(t.noteInterne),
    listinoId: t.listinoId,
    condizionePagamentoId: t.condizionePagamentoId,
    modalitaPagamentoId: t.modalitaPagamentoId,
    ...(ricalcolaPrezzi ? { ricalcolaPrezzi } : {}),
    sezioni: piene.map((s) => ({
      id: s.id,
      titolo: testo(s.titolo),
      facoltativa: s.facoltativa,
      selezionata: s.selezionata,
      righe: s.righe.map((r) => ({
        tipo: r.tipo,
        id: r.id,
        articoloId: r.articoloId,
        tipoLavorazioneId: r.tipoLavorazioneId,
        distintaBaseId: r.distintaBaseId,
        descrizione: testo(r.descrizione),
        unitaMisura: testo(r.unitaMisura),
        quantita: numero(r.quantita),
        prezzoUnitario: numero(r.prezzoUnitario),
        costoUnitario: numero(r.costoUnitario),
        scontoPercento: numero(r.scontoPercento) ?? 0,
        aliquotaIvaId: r.aliquotaIvaId,
        mostraComponenti: r.mostraComponenti,
      })),
    })),
    ...(xmin === undefined ? {} : { xmin }),
  };
}

/** Le chiavi di ciò che si è mandato, nello stesso ordine della richiesta. */
export interface Inviato {
  sezioni: { chiave: number; righe: number[] }[];
  richiesta: PreventivoRichiesta;
}

export function fotografa(t: Testata, sezioni: SezioneEditor[], xmin: number, ricalcolaPrezzi = false): Inviato {
  const r = richiesta(t, sezioni, xmin, ricalcolaPrezzi);
  const piene = sezioni.filter((s) => s.id !== null || s.righe.length || s.titolo.trim());
  return { richiesta: r, sezioni: piene.map((s) => ({ chiave: s.chiave, righe: s.righe.map((x) => x.chiave) })) };
}

const vuoto = (v: unknown) => v === null || v === '';

/**
 * Riporta nelle righe in modifica ciò che ha deciso il server (id, importi, valori copiati) senza toccare quello che
 * si sta scrivendo: un campo si riempie solo se era vuoto quando è stato mandato ed è ancora vuoto.
 */
export function riportaSalvato(sezioni: SezioneEditor[], inviato: Inviato, salvato: Preventivo): void {
  const perChiave = new Map(sezioni.map((s) => [s.chiave, s]));
  const righe = new Map(sezioni.flatMap((s) => s.righe).map((r) => [r.chiave, r]));
  inviato.sezioni.forEach((mandata, i) => {
    const dalServer = salvato.sezioni[i];
    const sezione = perChiave.get(mandata.chiave);
    if (sezione) {
      sezione.id = dalServer.id;
      sezione.importo = dalServer.importo;
    }
    mandata.righe.forEach((k, j) => {
      const locale = righe.get(k);
      if (!locale) return;
      const s = dalServer.righe[j];
      const m = inviato.richiesta.sezioni[i].righe[j];
      locale.id = s.id;
      locale.importo = s.importo;
      locale.codice = s.codice;
      locale.distintaBaseId = s.distintaBaseId;
      if (vuoto(m.descrizione) && vuoto(locale.descrizione.trim())) locale.descrizione = s.descrizione;
      if (vuoto(m.unitaMisura) && vuoto(locale.unitaMisura.trim())) locale.unitaMisura = s.unitaMisura ?? '';
      if (s.tipo === 'Nota') return;
      if (vuoto(m.quantita) && vuoto(locale.quantita)) locale.quantita = s.quantita;
      // Prezzi ricalcolati dal server, salvo quelli riscritti mentre si salvava.
      if (
        inviato.richiesta.ricalcolaPrezzi &&
        m.tipo === 'Articolo' &&
        numero(locale.prezzoUnitario) === m.prezzoUnitario
      ) {
        locale.prezzoUnitario = s.prezzoUnitario;
      }
      if (vuoto(m.prezzoUnitario) && vuoto(locale.prezzoUnitario)) locale.prezzoUnitario = s.prezzoUnitario;
      if (m.id === null && vuoto(m.costoUnitario) && vuoto(locale.costoUnitario)) {
        locale.costoUnitario = s.costoUnitario;
      }
      if (m.aliquotaIvaId === null && locale.aliquotaIvaId === null) locale.aliquotaIvaId = s.aliquotaIvaId;
    });
  });
}

/** Righe che contano nel totale e non hanno il costo: rendono il margine non affidabile. */
export function righeSenzaCosto(sezioni: SezioneEditor[]): RigaEditor[] {
  return sezioni
    .filter((s) => !s.facoltativa || s.selezionata)
    .flatMap((s) => s.righe)
    .filter((r) => r.tipo !== 'Nota' && numero(r.costoUnitario) === null);
}

/** Sposta un elemento di un posto (Alt+frecce); false se è già all'estremo. */
export function sposta<T>(elenco: T[], indice: number, verso: -1 | 1): boolean {
  const nuovo = indice + verso;
  if (nuovo < 0 || nuovo >= elenco.length) return false;
  [elenco[indice], elenco[nuovo]] = [elenco[nuovo], elenco[indice]];
  return true;
}
