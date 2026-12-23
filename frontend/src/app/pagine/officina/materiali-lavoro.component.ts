import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CodaService, movimentoInCoda } from '../../core/coda.service';
import type { TipoMovimentoCoda } from '../../core/db-locale.service';
import { messaggioErroreApi } from '../../core/errori';
import { numero } from '../../core/formati';
import { MaterialiService, type ArticoloCercato, type Materiale } from '../../core/materiali.service';
import { MovimentiInCodaComponent } from '../../shared/movimenti-in-coda.component';

const quantita = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 3 });
const tondo = (v: number) => Math.round(v * 1000) / 1000;

/** Materiali di un lavoro: prelievo del previsto con un tocco, materiale extra e resi. Nessun costo. */
@Component({
  selector: 'app-materiali-lavoro',
  imports: [FormsModule, IonButton, IonText, MovimentiInCodaComponent],
  template: `
    <h2>Materiali</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-materiali">{{ errore() }}</p></ion-text
      >
    }
    @if (avviso()) {
      <ion-text color="warning"
        ><p role="status" data-testid="avviso-materiali">{{ avviso() }}</p></ion-text
      >
    }

    @for (m of righe(); track m.articoloId) {
      <div class="riga" data-testid="materiale">
        <div class="nome">
          <strong>{{ m.descrizione }}</strong>
          <div class="piccolo">
            {{ m.codice }}
            @if (m.extra) {
              · extra
            } @else {
              · previsti {{ q(m.previsto) }} {{ m.unita }}
            }
            ·
            <span data-testid="prelevato">prelevati {{ q(m.prelevato) }} {{ m.unita }}</span>
            @if (m.giacenza !== null) {
              · a scaffale {{ q(m.giacenza) }}
            }
          </div>
        </div>
        @if (m.gestito) {
          <div class="azioni">
            <input
              inputmode="decimal"
              [attr.aria-label]="'Quantità di ' + m.descrizione"
              [ngModel]="valore(m)"
              (ngModelChange)="scrivi(m.articoloId, $event)"
              data-testid="quantita"
            />
            <ion-button size="small" [disabled]="inCorso()" (click)="muovi('prelievi', m)" data-testid="preleva">
              Preleva
            </ion-button>
            @if (m.prelevato > 0) {
              <ion-button
                size="small"
                fill="outline"
                [disabled]="inCorso()"
                (click)="muovi('resi', m)"
                data-testid="restituisci"
              >
                Restituisci
              </ion-button>
            }
          </div>
        }
      </div>
    } @empty {
      @if (materiali()) {
        <p>Nessun materiale previsto.</p>
      }
    }

    <h3>Materiale non previsto</h3>
    <input
      class="cerca"
      type="search"
      placeholder="Codice o descrizione"
      aria-label="Cerca un materiale"
      [ngModel]="testo()"
      (ngModelChange)="cerca($event)"
      data-testid="cerca-materiale"
    />
    @for (a of trovati(); track a.id) {
      <div class="riga" data-testid="trovato">
        <div class="nome">
          <strong>{{ a.descrizione }}</strong>
          <div class="piccolo">{{ a.codice }} · a scaffale {{ q(a.giacenza) }} {{ a.unita }}</div>
        </div>
        <div class="azioni">
          <input
            inputmode="decimal"
            [attr.aria-label]="'Quantità di ' + a.descrizione"
            [ngModel]="scritte()[a.id] ?? '1'"
            (ngModelChange)="scrivi(a.id, $event)"
            data-testid="quantita-extra"
          />
          <ion-button size="small" [disabled]="inCorso()" (click)="prelevaExtra(a)" data-testid="preleva-extra">
            Preleva
          </ion-button>
        </div>
      </div>
    }

    <app-movimenti-in-coda [commessaId]="commessaId()" />
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 8px;
      padding: 8px 0;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .nome {
      flex: 1 1 200px;
    }
    .piccolo {
      font-size: 0.8rem;
    }
    .azioni {
      display: flex;
      align-items: center;
      gap: 4px;
    }
    .azioni input {
      width: 72px;
      padding: 6px;
    }
    .cerca {
      width: 100%;
      max-width: 420px;
      padding: 8px;
    }
  `,
})
export class MaterialiLavoroComponent {
  private readonly api = inject(MaterialiService);
  private readonly coda = inject(CodaService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly commessaId = input.required<number>();
  readonly materiali = signal<Materiale[] | null>(null);
  readonly trovati = signal<ArticoloCercato[]>([]);
  readonly testo = signal('');
  /** Quantità digitate, per articolo. */
  readonly scritte = signal<Record<number, string>>({});
  readonly errore = signal('');
  readonly avviso = signal('');
  readonly inCorso = signal(false);

  /** Il prelevato comprende quanto è ancora in coda, così senza rete non si preleva due volte. */
  readonly righe = computed(() => {
    const attesa = new Map<number, number>();
    for (const e of this.coda.elementi().filter(movimentoInCoda)) {
      if (e.aziendaId !== this.azienda.aziendaId() || e.carico.commessaId !== this.commessaId()) continue;
      if (e.stato === 'DaCorreggere') continue;
      for (const r of e.carico.righe)
        attesa.set(r.articoloId, (attesa.get(r.articoloId) ?? 0) + (e.tipo === 'resi' ? -r.quantita : r.quantita));
    }
    return (this.materiali() ?? []).map((m) => ({
      ...m,
      prelevato: tondo(m.prelevato + (attesa.get(m.articoloId) ?? 0)),
    }));
  });

  private ricerca = 0;

  constructor() {
    // All'apertura e a ogni invio della coda.
    effect(() => {
      const id = this.commessaId();
      this.coda.inviati();
      untracked(() => void this.ricarica(id));
    });
  }

  private async ricarica(id: number): Promise<void> {
    try {
      this.materiali.set(await this.api.materiali(id));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  q(v: number): string {
    return quantita.format(v);
  }

  /** Quella digitata, altrimenti quanto manca al previsto. */
  valore(m: Materiale): string {
    const mancante = tondo(m.previsto - m.prelevato);
    return this.scritte()[m.articoloId] ?? (mancante > 0 ? String(mancante).replace('.', ',') : '1');
  }

  scrivi(articoloId: number, v: string): void {
    this.scritte.update((s) => ({ ...s, [articoloId]: v }));
  }

  async cerca(testo: string): Promise<void> {
    this.testo.set(testo);
    const numero = ++this.ricerca;
    if (testo.trim().length < 2) {
      this.trovati.set([]);
      return;
    }
    try {
      const trovati = await this.api.cerca(testo);
      if (numero === this.ricerca) this.trovati.set(trovati);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  muovi(tipo: TipoMovimentoCoda, m: Materiale): Promise<void> {
    return this.registra(tipo, m.articoloId, this.valore(m), m.descrizione, m.unita);
  }

  async prelevaExtra(a: ArticoloCercato): Promise<void> {
    await this.registra('prelievi', a.id, this.scritte()[a.id] ?? '1', a.descrizione, a.unita);
    if (!this.errore()) {
      this.testo.set('');
      this.trovati.set([]);
    }
  }

  private async registra(
    tipo: TipoMovimentoCoda,
    articoloId: number,
    scritta: string,
    descrizione: string,
    unita: string,
  ): Promise<void> {
    if (this.inCorso()) return;
    this.errore.set('');
    this.avviso.set('');
    const n = numero(scritta);
    if (n === null || n <= 0) {
      this.errore.set('Indica una quantità maggiore di zero');
      return;
    }
    this.inCorso.set(true);
    try {
      const esito = await this.api.muovi(
        tipo,
        this.commessaId(),
        articoloId,
        n,
        `${descrizione}: ${this.q(n)} ${unita}`,
      );
      if (esito.materiali) this.materiali.set(esito.materiali);
      this.avviso.set(esito.accodato ? 'Senza rete: verrà inviato appena torna' : esito.avvisi.join(' · '));
      this.scritte.update((s) => Object.fromEntries(Object.entries(s).filter(([k]) => Number(k) !== articoloId)));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
