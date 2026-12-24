import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonText } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro, numero } from '../../core/formati';
import { ScadenzarioService, type Previsione } from '../../core/scadenzario.service';

/**
 * Previsione di cassa per settimana: due grafici (incassi e pagamenti; saldo) con scale proprie e la stessa griglia, e
 * la tabella con gli stessi numeri. Il saldo di partenza si scrive a mano e resta sul dispositivo.
 */
@Component({
  selector: 'app-previsione-cassa',
  imports: [FormsModule, IonText],
  template: `
    <label class="saldo">
      Saldo di cassa di oggi (€)
      <input inputmode="decimal" [(ngModel)]="saldo" (change)="cambiaSaldo()" data-testid="saldo-cassa" />
    </label>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    @if (dati(); as p) {
      <p data-testid="previsione-scadute">
        Scadute e non saldate, fuori dal grafico: da incassare <strong>{{ euro(p.scadute.incassi) }}</strong> · da
        pagare
        <strong>{{ euro(p.scadute.pagamenti) }}</strong>
      </p>
      @if (p.stipendi !== undefined) {
        <p data-testid="previsione-stipendi">
          Stipendi ancora da pagare, fuori dal grafico e dal saldo: <strong>{{ euro(p.stipendi) }}</strong>
        </p>
      }

      <h2>Incassi e pagamenti previsti</h2>
      <ul class="legenda">
        <li><span class="chiave incassi"></span>Incassi</li>
        <li><span class="chiave pagamenti"></span>Pagamenti</li>
      </ul>
      <div class="grafico" data-testid="grafico-flussi">
        @for (s of p.settimane; track s.dal; let i = $index) {
          <button
            type="button"
            class="colonna"
            [class.scelta]="scelta() === i"
            (mouseenter)="scelta.set(i)"
            (focus)="scelta.set(i)"
            (click)="scelta.set(i)"
            [attr.aria-label]="descrizione(i)"
          >
            <span class="barre">
              <span class="barra incassi" [style.height.%]="altezza(s.incassi)"></span>
              <span class="barra pagamenti" [style.height.%]="altezza(s.pagamenti)"></span>
            </span>
            <span class="etichetta">{{ breve(s.dal) }}</span>
          </button>
        }
      </div>

      <h2>Saldo previsto a fine settimana</h2>
      <div class="grafico saldo-grafico" data-testid="grafico-saldo">
        @for (s of p.settimane; track s.dal; let i = $index) {
          <button
            type="button"
            class="colonna"
            [class.scelta]="scelta() === i"
            (mouseenter)="scelta.set(i)"
            (focus)="scelta.set(i)"
            (click)="scelta.set(i)"
            [attr.aria-label]="descrizione(i)"
          >
            <span class="campo-saldo">
              <span
                class="barra"
                [class.sotto]="s.saldo < 0"
                [style.height.%]="altezzaSaldo(s.saldo)"
                [style.bottom.%]="s.saldo < 0 ? zero() - altezzaSaldo(s.saldo) : zero()"
              ></span>
              <span class="zero" [style.bottom.%]="zero()"></span>
            </span>
            <span class="etichetta">{{ breve(s.dal) }}</span>
          </button>
        }
      </div>
      <p class="lettura" aria-live="polite">{{ descrizione(scelta()) }}</p>

      <table data-testid="previsione-tabella">
        <thead>
          <tr>
            <th>Settimana</th>
            <th class="num">Incassi</th>
            <th class="num">Pagamenti</th>
            <th class="num">Saldo</th>
          </tr>
        </thead>
        <tbody>
          @for (s of p.settimane; track s.dal) {
            <tr>
              <td>{{ giorno(s.dal) }} – {{ giorno(s.al) }}</td>
              <td class="num">{{ euro(s.incassi) }}</td>
              <td class="num">{{ euro(s.pagamenti) }}</td>
              <td class="num" [class.negativo]="s.saldo < 0">{{ euro(s.saldo) }}</td>
            </tr>
          }
        </tbody>
      </table>
    }
  `,
  styles: `
    :host {
      display: block;
      --incassi: #257de0;
      --pagamenti: #f47230;
    }
    @media (prefers-color-scheme: dark) {
      :host {
        --incassi: #338ced;
        --pagamenti: #e76624;
      }
    }
    .saldo {
      display: flex;
      flex-direction: column;
      gap: 4px;
      max-width: 240px;
    }
    .legenda {
      display: flex;
      gap: 16px;
      list-style: none;
      padding: 0;
    }
    .chiave {
      display: inline-block;
      width: 12px;
      height: 12px;
      border-radius: 3px;
      margin-inline-end: 6px;
    }
    .incassi {
      background: var(--incassi);
    }
    .pagamenti {
      background: var(--pagamenti);
    }
    .grafico {
      display: flex;
      overflow-x: auto;
    }
    .colonna {
      flex: 1 0 44px;
      display: flex;
      flex-direction: column;
      align-items: stretch;
      padding: 0;
      border: 0;
      background: none;
      color: inherit;
      font: inherit;
      cursor: pointer;
    }
    .colonna.scelta {
      background: rgba(var(--ion-text-color-rgb, 0, 0, 0), 0.06);
    }
    .barre {
      display: flex;
      justify-content: center;
      align-items: flex-end;
      gap: 2px;
      height: 160px;
      border-bottom: 1px solid var(--ion-border-color, #ccc);
    }
    .barre .barra {
      width: 14px;
      border-radius: 4px 4px 0 0;
    }
    .campo-saldo {
      position: relative;
      height: 120px;
    }
    .campo-saldo .barra {
      position: absolute;
      left: calc(50% - 10px);
      width: 20px;
      border-radius: 4px 4px 0 0;
      /* Il saldo non è un incasso: colore neutro. */
      background: var(--ion-color-medium);
    }
    .campo-saldo .barra.sotto {
      border-radius: 0 0 4px 4px;
    }
    .zero {
      position: absolute;
      left: 0;
      right: 0;
      border-top: 1px solid var(--ion-border-color, #ccc);
    }
    .etichetta {
      font-size: 0.75rem;
      padding-top: 4px;
      color: var(--ion-color-medium);
    }
    .lettura {
      min-height: 1.4em;
    }
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: start;
      padding: 6px 8px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      text-align: end;
      font-variant-numeric: tabular-nums;
    }
    .negativo {
      color: var(--ion-color-danger);
      font-weight: 600;
    }
  `,
})
export class PrevisioneCassaComponent implements OnInit {
  private readonly api = inject(ScadenzarioService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly dati = signal<Previsione | null>(null);
  readonly errore = signal('');
  readonly scelta = signal(0);
  readonly euro = euro;
  readonly giorno = dataIt;
  saldo = '';

  private readonly massimo = computed(() =>
    Math.max(1, ...(this.dati()?.settimane ?? []).flatMap((s) => [s.incassi, s.pagamenti])),
  );
  /** Estremi del grafico del saldo: lo zero è sempre compreso. */
  private readonly estremi = computed(() => {
    const saldi = (this.dati()?.settimane ?? []).map((s) => s.saldo);
    return { min: Math.min(0, ...saldi), max: Math.max(0, ...saldi) };
  });
  readonly zero = computed(() => {
    const { min, max } = this.estremi();
    return max === min ? 0 : (-min / (max - min)) * 100;
  });

  ngOnInit(): void {
    this.saldo = leggi(this.chiave()) ?? '';
    void this.carica();
  }

  altezza(v: number): number {
    return (Math.max(0, v) / this.massimo()) * 100;
  }
  altezzaSaldo(v: number): number {
    const { min, max } = this.estremi();
    return max === min ? 0 : (Math.abs(v) / (max - min)) * 100;
  }
  breve(data: string): string {
    return dataIt(data).slice(0, 5);
  }
  descrizione(i: number): string {
    const s = this.dati()?.settimane[i];
    return s
      ? `Dal ${dataIt(s.dal)} al ${dataIt(s.al)}: incassi ${euro(s.incassi)}, pagamenti ${euro(s.pagamenti)}, saldo ${euro(s.saldo)}`
      : '';
  }

  cambiaSaldo(): void {
    try {
      localStorage.setItem(this.chiave(), this.saldo);
    } catch {
      // Archivio non disponibile: il saldo vale finché la pagina resta aperta.
    }
    void this.carica();
  }

  async carica(): Promise<void> {
    this.errore.set('');
    try {
      this.dati.set(await this.api.previsione(numero(this.saldo) ?? 0));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  private chiave(): string {
    return `saldo-cassa-${this.azienda.aziendaId()}`;
  }
}

function leggi(chiave: string): string | null {
  try {
    return localStorage.getItem(chiave);
  } catch {
    return null;
  }
}
