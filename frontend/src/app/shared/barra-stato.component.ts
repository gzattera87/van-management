import { Component, computed, inject } from '@angular/core';
import { IonButton } from '@ionic/angular';

import { CodaService } from '../core/coda.service';
import { ConnessioneService } from '../core/connessione.service';
import { SincronizzazioneService } from '../core/sincronizzazione.service';

const ORA = new Intl.DateTimeFormat('it-IT', { hour: '2-digit', minute: '2-digit' });

/**
 * Barra dell'area Officina: senza rete dice "Offline · dati delle 07:42", con registrazioni da inviare ne dice il numero
 * e permette di inviarle subito. Sparisce quando c'è la rete e la coda è vuota.
 */
@Component({
  selector: 'app-barra-stato',
  imports: [IonButton],
  styles: `
    .barra {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 8px;
      padding: 6px 12px;
      background: var(--ion-color-warning);
      color: var(--ion-color-warning-contrast);
      font-size: 0.9rem;
    }
    .barra.offline {
      background: var(--ion-color-medium);
      color: var(--ion-color-medium-contrast);
    }
  `,
  template: `
    @if (visibile()) {
      <div class="barra" [class.offline]="!connessione.online()" role="status" data-testid="barra-stato">
        <span>
          @if (!connessione.online()) {
            <span data-testid="stato-offline">{{ testoOffline() }}</span>
          }
          @if (coda.totale() > 0) {
            <span data-testid="coda-conteggio">
              {{ !connessione.online() ? ' · ' : '' }}{{ coda.totale() === 1 ? '1 da inviare' : coda.totale() + ' da inviare' }}
            </span>
          }
        </span>
        @if (coda.totale() > 0) {
          <ion-button size="small" fill="outline" color="dark" (click)="invia()" data-testid="invia-ora">Invia ora</ion-button>
        }
      </div>
    }
  `,
})
export class BarraStatoComponent {
  readonly connessione = inject(ConnessioneService);
  readonly coda = inject(CodaService);
  private readonly sync = inject(SincronizzazioneService);

  readonly visibile = computed(() => !this.connessione.online() || this.coda.totale() > 0);
  readonly testoOffline = computed(() => {
    const d = this.sync.datiDel();
    return d ? `Offline · dati delle ${ORA.format(d)}` : 'Offline · dati non ancora scaricati';
  });

  invia(): void {
    void this.coda.inviaOra();
  }
}
