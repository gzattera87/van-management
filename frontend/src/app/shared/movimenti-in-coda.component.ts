import { Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonText } from '@ionic/angular';

import { AziendaCorrenteService } from '../core/azienda-corrente.service';
import { CodaService, movimentoInCoda } from '../core/coda.service';
import { messaggioErroreApi } from '../core/errori';

/** Prelievi e resi non ancora accettati dal server: di una commessa, o di tutte (con il collegamento). */
@Component({
  selector: 'app-movimenti-in-coda',
  imports: [RouterLink, IonButton, IonText],
  template: `
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    @for (e of elementi(); track e.chiave) {
      <div class="riga" data-testid="movimento-in-coda" [attr.data-stato]="e.stato">
        <div>
          <strong>{{ e.tipo === 'resi' ? 'Reso' : 'Prelievo' }}</strong> · {{ e.carico.descrizione }}
          @if (e.stato === 'DaCorreggere') {
            <ion-text color="danger"
              ><div>Da correggere: {{ e.errore }}</div></ion-text
            >
          } @else {
            <div class="piccolo">Da inviare</div>
          }
          @if (commessaId() === null) {
            <a [routerLink]="['/officina/lavori', e.carico.commessaId]">Apri il lavoro</a>
          }
        </div>
        <div>
          @if (e.stato === 'DaCorreggere') {
            <ion-button size="small" fill="outline" (click)="rinvia(e.chiave)">Riprova</ion-button>
          }
          <ion-button size="small" fill="clear" color="danger" (click)="scarta(e.chiave)">Scarta</ion-button>
        </div>
      </div>
    }
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: 8px;
      padding: 8px 0;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .piccolo {
      font-size: 0.8rem;
    }
  `,
})
export class MovimentiInCodaComponent {
  private readonly coda = inject(CodaService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly commessaId = input<number | null>(null);
  readonly errore = signal('');
  readonly elementi = computed(() =>
    this.coda
      .elementi()
      .filter(movimentoInCoda)
      .filter(
        (e) =>
          e.aziendaId === this.azienda.aziendaId() &&
          (this.commessaId() === null || e.carico.commessaId === this.commessaId()),
      ),
  );

  async rinvia(chiave: string): Promise<void> {
    await this.coda.rinvia(chiave);
  }

  async scarta(chiave: string): Promise<void> {
    this.errore.set('');
    try {
      await this.coda.scarta(chiave);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
