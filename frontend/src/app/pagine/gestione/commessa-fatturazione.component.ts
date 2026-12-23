import { Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonButton, IonText } from '@ionic/angular';

import {
  ETICHETTA_STATO_FATTURA,
  ETICHETTA_TIPO_FATTURA,
  FattureService,
  type FatturazioneCommessa,
} from '../../core/fatture.service';
import { dataIt, euro, numero } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

/** Fatturato e residuo di una commessa, con i pulsanti per l'acconto e il saldo (IVA esclusa nei residui). */
@Component({
  selector: 'app-commessa-fatturazione',
  imports: [FormsModule, RouterLink, IonButton, IonText],
  template: `
    <h2>Fatturazione</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-fatturazione">{{ errore() }}</p></ion-text
      >
    }
    @if (d(); as d) {
      <p data-testid="riepilogo-fatturazione">
        Imponibile della commessa <strong>{{ euro(d.imponibile) }}</strong> · fatturato
        <strong data-testid="fatturato">{{ euro(d.fatturato) }}</strong> · residuo da fatturare
        <strong data-testid="residuo">{{ euro(d.residuo) }}</strong> (IVA esclusa)
      </p>
      @if (d.residuoPerAliquota.length > 1) {
        <p>
          Per aliquota:
          @for (q of d.residuoPerAliquota; track $index) {
            <span>{{ q.natura ?? q.percentuale + '%' }} {{ euro(q.imponibile) }}{{ $last ? '' : ' · ' }}</span>
          }
        </p>
      }
      @if (d.fatture.length) {
        <ul>
          @for (x of d.fatture; track x.id) {
            <li data-testid="fattura-commessa">
              <a [routerLink]="['/gestione/fatture', x.id]">{{ tipi[x.tipo] }} {{ x.numeroStampato ?? '(bozza)' }}</a>
              · {{ dataIt(x.data) }} · {{ euro(x.totale) }} · {{ stati[x.stato] }}
            </li>
          }
        </ul>
      }
      @if (!conPreventivo()) {
        @if (stato() !== 'Annullata' && d.fatturato <= 0) {
          <div class="riga">
            <label>
              Ricarico sui costi esterni (%)
              <input
                inputmode="decimal"
                [(ngModel)]="ricarico"
                name="ricarico"
                aria-label="Ricarico sui costi esterni"
                data-testid="ricarico"
              />
            </label>
            <ion-button (click)="aConsuntivo()" [disabled]="inCorso()" data-testid="fattura-consuntivo">
              Fattura a consuntivo
            </ion-button>
          </div>
        }
      } @else if (d.puoiFatturare) {
        @for (r of d.rate; track r.id) {
          <div class="riga">
            <span
              >{{ r.descrizione }} · {{ euro(r.importo) }}
              @if (r.dataPrevista) {
                · {{ dataIt(r.dataPrevista) }}
              }
            </span>
            <ion-button size="small" (click)="acconto(r.id, null)" [disabled]="inCorso()" data-testid="acconto-rata">
              Fattura l'acconto
            </ion-button>
          </div>
        }
        <div class="riga">
          <label>
            Acconto libero (IVA esclusa)
            <input
              inputmode="decimal"
              [(ngModel)]="importo"
              name="importoAcconto"
              aria-label="Importo dell'acconto"
              data-testid="acconto-importo"
            />
          </label>
          <ion-button
            fill="outline"
            (click)="acconto(null, importoNumerico())"
            [disabled]="inCorso() || importoNumerico() === null"
            data-testid="acconto"
          >
            Acconto
          </ion-button>
          <ion-button (click)="saldo()" [disabled]="inCorso() || d.residuo <= 0" data-testid="saldo">Saldo</ion-button>
        </div>
      } @else if (d.motivo) {
        <p data-testid="motivo-fatturazione">{{ d.motivo }}</p>
      }
    }
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 12px;
      margin: 4px 0;
    }
  `,
})
export class CommessaFatturazioneComponent extends Scheda {
  private readonly api = inject(FattureService);
  private readonly router = inject(Router);

  readonly commessaId = input.required<number>();
  /** Cambia quando la commessa si aggiorna: il residuo si rilegge. */
  readonly stato = input<string>();
  /** Senza preventivo si fattura ciò che si è fatto, non acconti e saldo. */
  readonly conPreventivo = input(true);

  readonly d = signal<FatturazioneCommessa | null>(null);
  readonly tipi = ETICHETTA_TIPO_FATTURA;
  readonly stati = ETICHETTA_STATO_FATTURA;
  readonly euro = euro;
  readonly dataIt = dataIt;
  importo = '';
  ricarico = '0';

  constructor() {
    super();
    effect(() => {
      this.stato();
      void this.carica(this.commessaId());
    });
  }

  importoNumerico(): number | null {
    const v = numero(this.importo);
    return v !== null && v > 0 ? v : null;
  }

  private async carica(id: number): Promise<void> {
    await this.esegui(async () => this.d.set(await this.api.fatturazione(id)));
  }

  async acconto(rataId: number | null, importo: number | null): Promise<void> {
    await this.crea(() => this.api.acconto(this.commessaId(), { rataId, importo }));
  }

  async saldo(): Promise<void> {
    await this.crea(() => this.api.saldo(this.commessaId()));
  }

  async aConsuntivo(): Promise<void> {
    const ricarico = numero(this.ricarico) ?? 0;
    await this.crea(() => this.api.aConsuntivo(this.commessaId(), ricarico));
  }

  /** La bozza si apre nell'editor: si emette da lì, dopo il controllo. */
  private async crea(azione: () => Promise<{ id: number }>): Promise<void> {
    let id: number | null = null;
    const ok = await this.esegui(async () => {
      id = (await azione()).id;
    });
    if (ok && id) await this.router.navigate(['/gestione/fatture', id]);
  }
}
