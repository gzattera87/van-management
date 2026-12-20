import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonItem, IonLabel, IonList, IonText } from '@ionic/angular';

import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import { CreazioneRapidaVeicoloComponent } from '../../shared/creazione-rapida-veicolo.component';
import { Scheda } from '../../shared/scheda';

/** Veicoli di cui il soggetto è il proprietario attuale. */
@Component({
  selector: 'app-veicoli-soggetto',
  imports: [RouterLink, IonList, IonItem, IonLabel, IonBadge, IonButton, IonText, CreazioneRapidaVeicoloComponent],
  template: `
    <h2>Veicoli</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert">{{ errore() }}</p></ion-text
      >
    }
    <ion-list>
      @for (v of veicoli(); track v.id) {
        <ion-item [routerLink]="['/gestione/veicoli', v.id]" data-testid="veicolo-soggetto">
          <ion-label class="ion-text-wrap">
            <h3>{{ v.marca }} {{ v.modello }} {{ v.versione }}</h3>
            <p>{{ v.targa ?? v.telaio }}</p>
          </ion-label>
          @if (!v.attivo) {
            <ion-badge color="medium">Disattivato</ion-badge>
          }
        </ion-item>
      }
    </ion-list>
    @if (nuovo()) {
      <app-creazione-rapida-veicolo
        [proprietarioId]="soggettoId()"
        [proprietario]="nome()"
        (creato)="creato($event)"
        (annullato)="nuovo.set(false)"
      />
    } @else {
      <ion-button fill="outline" (click)="nuovo.set(true)" data-testid="veicolo-nuovo">Aggiungi veicolo</ion-button>
    }
  `,
})
export class VeicoliSoggettoComponent extends Scheda implements OnInit {
  private readonly api = inject(VeicoliService);

  readonly soggettoId = input.required<number>();
  readonly nome = input.required<string>();

  readonly veicoli = signal<Veicolo[]>([]);
  readonly nuovo = signal(false);

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => this.veicoli.set(await this.api.delSoggetto(this.soggettoId())));
  }

  creato(v: Veicolo): void {
    this.veicoli.update((tutti) => [...tutti, v]);
    this.nuovo.set(false);
  }
}
