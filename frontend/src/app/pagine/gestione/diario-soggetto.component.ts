import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonInput, IonItem, IonLabel, IonList, IonText, IonTextarea } from '@ionic/angular';

import { dataOraIt } from '../../core/formati';
import { SoggettiService, type Nota, type Soggetto } from '../../core/soggetti.service';
import { Scheda } from '../../shared/scheda';

/** Diario delle conversazioni e data del prossimo contatto. */
@Component({
  selector: 'app-diario-soggetto',
  imports: [FormsModule, IonList, IonItem, IonLabel, IonTextarea, IonInput, IonButton, IonText],
  template: `
    <h2>Diario</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    <form (ngSubmit)="registra()">
      <ion-list>
        <ion-item>
          <ion-textarea
            label="Nuova nota"
            labelPlacement="floating"
            name="testo"
            maxlength="2000"
            [autoGrow]="true"
            [(ngModel)]="testo"
            data-testid="nota-testo"
          />
        </ion-item>
        <ion-item>
          <ion-input
            label="Prossimo contatto"
            labelPlacement="stacked"
            type="date"
            name="prossimoContatto"
            [(ngModel)]="prossimo"
            data-testid="prossimo-contatto"
          />
        </ion-item>
      </ion-list>
      <ion-button type="submit" [disabled]="inCorso()" data-testid="nota-salva">Registra</ion-button>
    </form>
    <ion-list>
      @for (n of note(); track n.id) {
        <ion-item data-testid="nota">
          <ion-label class="ion-text-wrap">
            <p>{{ quando(n) }}{{ n.autore ? ' · ' + n.autore : '' }}</p>
            <h3>{{ n.testo }}</h3>
          </ion-label>
        </ion-item>
      }
    </ion-list>
  `,
})
export class DiarioSoggettoComponent extends Scheda implements OnInit {
  private readonly api = inject(SoggettiService);

  readonly soggetto = input.required<Soggetto>();
  /** Il soggetto dopo il cambio della data di prossimo contatto. */
  readonly aggiornato = output<Soggetto>();
  readonly note = signal<Nota[]>([]);
  testo = '';
  prossimo = '';

  async ngOnInit(): Promise<void> {
    this.prossimo = this.soggetto().prossimoContatto ?? '';
    await this.esegui(async () => this.note.set(await this.api.note(this.soggetto().id)));
  }

  quando(n: Nota): string {
    return dataOraIt(n.data);
  }

  /** Registra la nota (se scritta) e la data (se cambiata o svuotata). */
  async registra(): Promise<void> {
    const s = this.soggetto();
    const prossimo = this.prossimo || null;
    await this.esegui(async () => {
      if (this.testo.trim()) {
        const nota = await this.api.aggiungiNota(s.id, this.testo.trim());
        this.note.update((n) => [nota, ...n]);
        this.testo = '';
      }
      if (prossimo !== s.prossimoContatto) {
        // Si riparte dai dati del server, per non riscrivere modifiche fatte nel frattempo.
        const attuale = await this.api.soggetto(s.id);
        this.aggiornato.emit(await this.api.salva({ ...attuale, prossimoContatto: prossimo }, s.id));
      }
    });
  }
}
