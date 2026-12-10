import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { AgendaService } from './agenda.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { CataloghiService } from './cataloghi.service';
import { ClientiService } from './clienti.service';
import { CodaService } from './coda.service';
import { ConnessioneService } from './connessione.service';
import { DbLocaleService } from './db-locale.service';
import { InterventiService } from './interventi.service';

const SINCRONIZZATO_IL = 'sincronizzatoIl';

/**
 * Tiene aggiornate le copie locali dell'azienda corrente (cataloghi, clienti, interventi delle ultime 4 settimane, agenda) e
 * invia la coda: all'avvio, al ritorno della rete e al cambio di azienda. `datiDel` è l'ora dell'ultima
 * sincronizzazione completa, mostrata nella barra offline.
 */
@Injectable({ providedIn: 'root' })
export class SincronizzazioneService {
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly connessione = inject(ConnessioneService);
  private readonly coda = inject(CodaService);
  private readonly cataloghi = inject(CataloghiService);
  private readonly clienti = inject(ClientiService);
  private readonly interventi = inject(InterventiService);
  private readonly dbLocale = inject(DbLocaleService);
  private readonly agenda = inject(AgendaService);
  private readonly _datiDel = signal<Date | null>(null);
  private readonly avviato = signal(false);

  readonly datiDel = this._datiDel.asReadonly();

  constructor() {
    effect(() => {
      const aziendaId = this.azienda.aziendaId();
      const online = this.connessione.online();
      if (!this.avviato() || aziendaId === null) return;
      untracked(() => void this.esegui(aziendaId, online));
    });
  }

  /** Dalla shell, una volta scelta l'azienda: da qui in poi la sincronizzazione segue rete e azienda. */
  avvia(): void {
    this.avviato.set(true);
  }

  /** Smette di seguire rete e azienda (all'uscita). */
  ferma(): void {
    this.avviato.set(false);
    this._datiDel.set(null);
  }

  private async esegui(aziendaId: number, online: boolean) {
    await this.coda.ricarica();
    await this.leggiData(aziendaId);
    if (!online) return;
    // Prima la coda, così gli interventi appena inviati sono già nella copia locale.
    await this.coda.invia();
    await this.aggiorna(aziendaId);
  }

  /** Rilegge dal server tutte le copie locali dell'azienda; se ci riesce, i dati sono "di adesso". */
  async aggiorna(aziendaId = this.azienda.aziendaId()): Promise<void> {
    if (aziendaId === null || aziendaId !== this.azienda.aziendaId()) return;
    try {
      await Promise.all([
        this.cataloghi.carica(), this.clienti.carica(), this.interventi.aggiornaCache(),
        // L'agenda ha la propria ora dei dati: se non si legge non invalida il resto.
        this.azienda.registraOre() ? this.agenda.aggiornaCache().catch(() => undefined) : undefined,
      ]);
    } catch {
      return; // offline o errore del server: restano i dati dell'ultima sincronizzazione
    }
    const adesso = new Date();
    try {
      await (await this.dbLocale.db(aziendaId)).put('meta', adesso.toISOString(), SINCRONIZZATO_IL);
    } catch { /* storage non disponibile */ }
    if (this.azienda.aziendaId() === aziendaId) this._datiDel.set(adesso);
  }

  private async leggiData(aziendaId: number) {
    let v: string | undefined;
    try {
      v = await (await this.dbLocale.db(aziendaId)).get('meta', SINCRONIZZATO_IL);
    } catch { /* storage non disponibile */ }
    if (this.azienda.aziendaId() === aziendaId) this._datiDel.set(v ? new Date(v) : null);
  }
}
