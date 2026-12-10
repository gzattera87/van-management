import type { OnInit } from '@angular/core';
import { Component, inject, signal } from '@angular/core';
import { IonButton, IonIcon } from '@ionic/angular';
import { addIcons } from 'ionicons';
import { lockClosedOutline } from 'ionicons/icons';

import { SbloccoService } from '../../core/sblocco.service';
import { UscitaService, avvisoNonInviati } from '../../core/uscita.service';

/**
 * Schermata "App bloccata": copre tutta l'app senza cambiare rotta, così la pagina sotto conserva il suo stato.
 * Sta fuori da `ion-app` (inerte mentre è bloccata): per questo la conferma di uscita è qui e non in un `ion-alert`.
 */
@Component({
  selector: 'app-blocco',
  imports: [IonButton, IonIcon],
  styles: `
    :host {
      position: fixed;
      inset: 0;
      z-index: 100000;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: 12px;
      padding: 24px;
      overflow: auto;
      text-align: center;
      background: var(--ion-background-color, #fff);
      color: var(--ion-text-color, #000);
    }
    ion-icon {
      font-size: 64px;
      color: var(--ion-color-primary);
    }
    ion-button {
      width: 100%;
      max-width: 320px;
    }
  `,
  host: { role: 'dialog', 'aria-modal': 'true', 'aria-label': 'App bloccata', 'data-testid': 'blocco' },
  template: `
    <ion-icon name="lock-closed-outline" aria-hidden="true" />
    <h1>App bloccata</h1>
    @if (daPerdere(); as n) {
      <p role="alert" data-testid="blocco-conferma">{{ avviso(n) }}</p>
      <ion-button fill="outline" [disabled]="uscendo()" (click)="daPerdere.set(0)" data-testid="blocco-annulla">
        Annulla
      </ion-button>
      <ion-button color="danger" [disabled]="uscendo()" (click)="confermaUscita()" data-testid="blocco-esci-comunque">
        Esci comunque
      </ion-button>
    } @else {
      @if (sblocco.errore()) {
        <p role="alert" data-testid="blocco-errore">Sblocco non riuscito: riprova</p>
      }
      <ion-button [disabled]="uscendo()" (click)="sblocco.sblocca(true)" data-testid="blocco-sblocca">
        Sblocca
      </ion-button>
      <ion-button fill="clear" [disabled]="uscendo()" (click)="esci()" data-testid="blocco-esci">
        Esci dall'account
      </ion-button>
    }
  `,
})
export class BloccoComponent implements OnInit {
  readonly sblocco = inject(SbloccoService);
  private readonly uscita = inject(UscitaService);

  /** Interventi non inviati da confermare prima di uscire; 0 = nessuna conferma in corso. */
  readonly daPerdere = signal(0);
  readonly uscendo = signal(false);
  readonly avviso = avvisoNonInviati;

  constructor() {
    addIcons({ lockClosedOutline });
  }

  ngOnInit(): void {
    void this.sblocco.sblocca(false);
  }

  async esci(): Promise<void> {
    const n = await this.uscita.contaNonInviati();
    if (n > 0) this.daPerdere.set(n);
    else await this.confermaUscita();
  }

  async confermaUscita(): Promise<void> {
    this.uscendo.set(true);
    try {
      await this.uscita.esegui();
    } finally {
      this.uscendo.set(false);
    }
  }
}
