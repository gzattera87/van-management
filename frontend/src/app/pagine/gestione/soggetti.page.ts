import { Component, computed, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonLabel, IonSegment, IonSegmentButton, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt } from '../../core/formati';
import type { QueryElenco } from '../../core/modelli';
import { SoggettiService, type Ruolo, type Soggetto } from '../../core/soggetti.service';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

const SCHEDE: { ruolo: Ruolo; titolo: string; nuovo: string }[] = [
  { ruolo: 'cliente', titolo: 'Clienti', nuovo: 'Nuovo cliente' },
  { ruolo: 'potenziale', titolo: 'Potenziali', nuovo: 'Nuovo potenziale' },
  { ruolo: 'fornitore', titolo: 'Fornitori', nuovo: 'Nuovo fornitore' },
];

@Component({
  selector: 'app-soggetti',
  imports: [IonContent, IonButton, IonSegment, IonSegmentButton, IonLabel, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Clienti e fornitori</h1>
      <ion-segment [value]="scheda().ruolo" (ionChange)="cambia($event.detail.value)">
        @for (s of schede; track s.ruolo) {
          <ion-segment-button [value]="s.ruolo" [attr.data-testid]="'scheda-' + s.ruolo">
            <ion-label>{{ s.titolo }}</ion-label>
          </ion-segment-button>
        }
      </ion-segment>
      <ion-button routerLink="/gestione/soggetti/nuovo" [queryParams]="{ ruolo: scheda().ruolo }" data-testid="nuovo">
        {{ scheda().nuovo }}
      </ion-button>
      @if (scheda().ruolo !== 'potenziale') {
        <ion-button
          fill="outline"
          [routerLink]="['/gestione/importa', scheda().ruolo === 'cliente' ? 'clienti' : 'fornitori']"
          data-testid="importa-excel"
        >
          Importa da Excel
        </ion-button>
      }
      <app-elenco
        #elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [parametriExtra]="filtri"
        (riattiva)="riattiva($event)"
      />
    </ion-content>
  `,
})
export class SoggettiPage implements ViewWillEnter {
  private readonly api = inject(SoggettiService);
  private readonly elenco = viewChild.required<ElencoComponent<Soggetto>>(ElencoComponent);

  readonly schede = SCHEDE;
  readonly filtri = ['ruolo'] as const;
  readonly scheda = computed(
    () => SCHEDE.find((s) => s.ruolo === this.elenco().query().filtri?.['ruolo']) ?? SCHEDE[0],
  );

  readonly colonne: Colonna<Soggetto>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (s) => s.nomeCompleto, ordinabile: true },
    { chiave: 'comune', titolo: 'Comune', valore: (s) => s.comune ?? '', ordinabile: true },
    { chiave: 'telefono', titolo: 'Telefono', valore: (s) => s.telefono ?? '' },
    { chiave: 'email', titolo: 'Email', valore: (s) => s.email ?? '' },
    {
      chiave: 'prossimoContatto',
      titolo: 'Prossimo contatto',
      valore: (s) => (s.prossimoContatto ? dataIt(s.prossimoContatto) : ''),
      ordinabile: true,
    },
  ];
  readonly carica = (q: QueryElenco) =>
    this.api.soggetti({ ...q, filtri: { ...q.filtri, ruolo: q.filtri?.['ruolo'] || 'cliente' } });
  readonly collegamento = (s: Soggetto) => ['/gestione/soggetti', s.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  cambia(ruolo: unknown): void {
    this.elenco().filtra('ruolo', String(ruolo));
  }

  async riattiva(s: Soggetto): Promise<void> {
    try {
      await this.api.salva({ ...s, attivo: true }, s.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
