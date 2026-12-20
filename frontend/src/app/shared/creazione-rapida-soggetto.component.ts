import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonInput, IonItem, IonList, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../core/errori';
import {
  SoggettiService,
  soggettoVuoto,
  type Soggetto,
  type SoggettoInput,
  type SoggettoSimile,
} from '../core/soggetti.service';

import { SoggettiSimiliComponent } from './soggetti-simili.component';

/**
 * Nuovo fornitore senza lasciare la pagina, per la voce "+ Nuovo…" di `app-campo-ricerca`: nome e recapiti; il resto si
 * completa poi dalla scheda.
 */
@Component({
  selector: 'app-creazione-rapida-soggetto',
  imports: [FormsModule, IonList, IonItem, IonInput, IonButton, IonText, SoggettiSimiliComponent],
  template: `
    <form (ngSubmit)="crea(false)" data-testid="creazione-rapida">
      <h3>Nuovo fornitore</h3>
      <ion-list>
        <ion-item>
          <ion-input
            label="Denominazione"
            labelPlacement="floating"
            name="denominazione"
            maxlength="120"
            [(ngModel)]="form.denominazione"
            data-testid="rapida-denominazione"
          />
        </ion-item>
        <ion-item>
          <ion-input label="Telefono" labelPlacement="floating" name="telefono" [(ngModel)]="form.telefono" />
        </ion-item>
        <ion-item>
          <ion-input label="Email" labelPlacement="floating" name="email" type="email" [(ngModel)]="form.email" />
        </ion-item>
      </ion-list>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert">{{ errore() }}</p></ion-text
        >
      }
      @if (simili().length) {
        <app-soggetti-simili [simili]="simili()" [usabile]="true" (usa)="usa($event)" (prosegui)="crea(true)" />
      } @else {
        <ion-button type="submit" [disabled]="inCorso()" data-testid="rapida-salva">Crea</ion-button>
      }
      <ion-button fill="clear" (click)="annullato.emit()">Annulla</ion-button>
    </form>
  `,
})
export class CreazioneRapidaSoggettoComponent implements OnInit {
  private readonly api = inject(SoggettiService);

  /** Testo già scritto nel campo di ricerca. */
  readonly testo = input('');
  readonly creato = output<Soggetto>();
  readonly annullato = output<void>();

  readonly form: SoggettoInput = soggettoVuoto(null, true);
  readonly simili = signal<SoggettoSimile[]>([]);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  ngOnInit(): void {
    this.form.denominazione = this.testo() || null;
  }

  /** @param comunque salva anche se esistono soggetti simili. */
  async crea(comunque: boolean): Promise<void> {
    await this.esegui(async () => {
      if (!comunque) {
        const simili = await this.api.simili(this.form);
        this.simili.set(simili);
        if (simili.length) return;
      }
      this.creato.emit(await this.api.salva(this.form));
    });
  }

  /** Sceglie un soggetto esistente, aggiungendogli il ruolo di fornitore se manca. */
  async usa(s: SoggettoSimile): Promise<void> {
    await this.esegui(async () => {
      const esistente = await this.api.soggetto(s.id);
      this.creato.emit(
        esistente.fornitore && esistente.attivo
          ? esistente
          : await this.api.salva({ ...esistente, fornitore: true, attivo: true }, esistente.id),
      );
    });
  }

  private async esegui(azione: () => Promise<void>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
