import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonText } from '@ionic/angular';

import { FascicoloService, type Peso } from '../core/fascicolo.service';

import { Scheda } from './scheda';

const KG = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 1, useGrouping: true });

/** Riquadro del peso stimato, per la commessa e per il preventivo. */
@Component({
  selector: 'app-peso-allestimento',
  imports: [IonText, RouterLink],
  template: `
    <section class="peso" data-testid="peso">
      <h2>Peso dell'allestimento</h2>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert">{{ errore() }}</p></ion-text
        >
      }
      @if (peso(); as p) {
        <p>
          Peso stimato <strong data-testid="peso-stimato">{{ kg(p.pesoKg) }} kg</strong>
          @if (p.riservaKg !== null) {
            · riserva per persone e bagagli {{ kg(p.riservaKg) }} kg{{ p.riservaCorretta ? ' (corretta a mano)' : '' }}
          }
          @if (p.portataResiduaKg !== null) {
            · portata residua <strong data-testid="portata-residua">{{ kg(p.portataResiduaKg) }} kg</strong>
          }
        </p>
        @if (p.portataResiduaKg !== null && p.portataResiduaKg < 0) {
          <ion-text color="danger"
            ><p role="alert" data-testid="portata-superata">
              Portata superata di {{ kg(-p.portataResiduaKg) }} kg.
            </p></ion-text
          >
        }
        @if (p.parziale) {
          <ion-text color="warning"
            ><p data-testid="peso-parziale">Stima parziale, senza peso: {{ p.senzaPeso.join(', ') }}.</p></ion-text
          >
        }
        @if (p.datiMancanti.length) {
          <p data-testid="peso-dati-mancanti">
            Per la portata residua completa
            @if (p.veicoloId) {
              la <a [routerLink]="['/gestione/veicoli', p.veicoloId]">scheda del veicolo</a>:
              {{ p.datiMancanti.join(', ') }}.
            } @else {
              indicando il veicolo.
            }
          </p>
        }
        <p class="nota">Stima di controllo: vale la pesata.</p>
      }
    </section>
  `,
  styles: `
    .nota {
      font-size: 0.8rem;
    }
  `,
})
export class PesoAllestimentoComponent extends Scheda {
  private readonly api = inject(FascicoloService);

  readonly di = input.required<'commesse' | 'preventivi'>();
  readonly id = input.required<number>();
  /** Cambia quando il peso va riletto. */
  readonly versione = input<unknown>(0);

  readonly peso = signal<Peso | null>(null);

  constructor() {
    super();
    effect(() => {
      this.versione();
      void this.carica(this.di(), this.id());
    });
  }

  ricarica(): Promise<void> {
    return this.carica(this.di(), this.id());
  }

  private async carica(di: 'commesse' | 'preventivi', id: number): Promise<void> {
    await this.esegui(async () => this.peso.set(await this.api.peso(di, id)));
  }

  kg(v: number): string {
    return KG.format(v);
  }
}
