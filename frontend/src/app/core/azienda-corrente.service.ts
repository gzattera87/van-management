import { Injectable, computed, inject, signal } from '@angular/core';
import { Preferences } from '@capacitor/preferences';
import { environment } from '../../environments/environment';
import { AziendaMe, Me } from './modelli';
import { SessioneService } from './sessione.service';

const CHIAVE = 'aziendaCorrenteId';

/** Azienda su cui l'app sta lavorando. Le feature costruiscono gli URL da qui. */
@Injectable({ providedIn: 'root' })
export class AziendaCorrenteService {
  private readonly sessione = inject(SessioneService);
  private readonly _id = signal<number | null>(null);

  readonly aziendaId = this._id.asReadonly();
  readonly aziende = computed(() => this.sessione.me()?.aziende ?? []);
  readonly corrente = computed<AziendaMe | null>(() => this.aziende().find((a) => a.id === this._id()) ?? null);
  readonly piuAziende = computed(() => this.aziende().length > 1);
  readonly amministratore = computed(() => this.corrente()?.ruolo === 'Amministratore');
  /** Area Gestione: Amministratore e Ufficio. */
  readonly gestione = computed(() => this.amministratore() || this.corrente()?.ruolo === 'Ufficio');
  /** Area Officina: l'Operatore, e l'Amministratore che registra le ore. */
  readonly officina = computed(() => {
    const c = this.corrente();
    return !!c && (c.ruolo === 'Operatore' || (c.ruolo === 'Amministratore' && c.registraOre));
  });

  /** Pagina di partenza del ruolo nell'azienda corrente. */
  readonly paginaIniziale = computed(() => {
    switch (this.corrente()?.ruolo) {
      case 'Amministratore':
        return '/gestione/dipendenti';
      case 'Ufficio':
        return '/gestione/unita-misura';
      case 'Operatore':
        return '/officina';
      default:
        return '/gestione/piattaforma'; // gestore senza azienda
    }
  });

  /** Sceglie l'azienda dopo il caricamento di `/me`: l'ultima usata se ancora valida, altrimenti la prima. */
  async inizializza(me: Me): Promise<void> {
    const { value } = await Preferences.get({ key: CHIAVE });
    const salvata = value ? Number(value) : null;
    const scelta = me.aziende.find((a) => a.id === salvata) ?? me.aziende[0] ?? null;
    await this.imposta(scelta?.id ?? null);
  }

  async imposta(id: number | null): Promise<void> {
    this._id.set(id);
    if (id === null) await Preferences.remove({ key: CHIAVE });
    else await Preferences.set({ key: CHIAVE, value: String(id) });
  }

  /** URL di una risorsa dell'azienda corrente, es. `url('gestione/unita-misura')`. */
  url(percorso: string): string {
    const id = this._id();
    if (id === null) throw new Error('Nessuna azienda corrente');
    return `${environment.apiBase}/api/v1/aziende/${id}/${percorso}`;
  }
}
