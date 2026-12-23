import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  IonBadge,
  IonContent,
  IonItem,
  IonLabel,
  IonList,
  IonProgressBar,
  IonText,
  type ViewWillEnter,
} from '@ionic/angular';

import { ETICHETTA_STATO, etichettaCommessa, type Lavoro } from '../../core/commesse.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt } from '../../core/formati';
import { MaterialiService } from '../../core/materiali.service';

/** Scheda "Lavori": le commesse da fare, prima quelle in lavorazione, senza alcun importo. */
@Component({
  selector: 'app-lavori-officina',
  imports: [RouterLink, IonContent, IonList, IonItem, IonLabel, IonBadge, IonText, IonProgressBar],
  template: `
    <ion-content class="ion-padding">
      <h1>Lavori</h1>
      @if (inCorso()) {
        <ion-progress-bar type="indeterminate" />
      }
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <ion-list>
        @for (l of lavori(); track l.id) {
          <ion-item [routerLink]="['/officina/lavori', l.id]" data-testid="lavoro">
            <ion-label class="ion-text-wrap">
              <h2>{{ l.titolo }}</h2>
              <p>{{ l.veicolo ?? 'Veicolo da indicare' }} · {{ l.cliente }}</p>
              <p>
                {{ numero(l) }}
                @if (l.consegnaPrevista) {
                  · consegna {{ data(l.consegnaPrevista) }}
                }
                · fasi {{ l.fasiFatte }}/{{ l.fasiTotali }}
              </p>
              @if (l.noteOfficina) {
                <p>{{ l.noteOfficina }}</p>
              }
            </ion-label>
            <ion-badge slot="end" [color]="l.stato === 'InLavorazione' ? 'primary' : 'medium'">{{
              stati[l.stato]
            }}</ion-badge>
          </ion-item>
        }
      </ion-list>
      @if (caricato() && !lavori().length) {
        <p data-testid="nessun-lavoro">Nessun lavoro in corso.</p>
      }
    </ion-content>
  `,
})
export class LavoriOfficinaPage implements ViewWillEnter {
  private readonly api = inject(MaterialiService);

  readonly lavori = signal<Lavoro[]>([]);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly caricato = signal(false);
  readonly stati = ETICHETTA_STATO;
  readonly numero = etichettaCommessa;
  readonly data = dataIt;

  async ionViewWillEnter(): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      this.lavori.set(await this.api.lavori());
      this.caricato.set(true);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
