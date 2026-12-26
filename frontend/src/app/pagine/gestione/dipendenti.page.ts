import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonSelect, IonSelectOption, type ViewWillEnter } from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Dipendente, QueryElenco } from '../../core/modelli';
import { Colonna, ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-dipendenti',
  imports: [IonContent, IonButton, IonSelect, IonSelectOption, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Dipendenti e collaboratori</h1>
      <ion-button routerLink="/gestione/dipendenti/nuovo" data-testid="nuovo">Nuova persona</ion-button>
      <ion-button fill="outline" routerLink="/gestione/importa/dipendenti" data-testid="importa-excel">
        Importa da Excel
      </ion-button>
      <app-elenco
        #elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [parametriExtra]="filtri"
        (riattiva)="riattiva($event)"
      >
        <ion-select
          aria-label="Rapporto"
          interface="popover"
          data-testid="filtro-rapporto"
          [value]="elenco.query().filtri?.['rapporto'] ?? ''"
          (ionChange)="elenco.filtra('rapporto', $event.detail.value)"
        >
          <ion-select-option value="">Tutti i rapporti</ion-select-option>
          <ion-select-option value="Dipendente">Dipendenti</ion-select-option>
          <ion-select-option value="Collaboratore">Collaboratori</ion-select-option>
        </ion-select>
      </app-elenco>
    </ion-content>
  `,
})
export class DipendentiPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly elenco = viewChild.required<ElencoComponent<Dipendente>>(ElencoComponent);

  readonly filtri = ['rapporto'] as const;
  readonly colonne: Colonna<Dipendente>[] = [
    { chiave: 'cognome', titolo: 'Cognome', valore: (d) => d.cognome, ordinabile: true },
    { chiave: 'nome', titolo: 'Nome', valore: (d) => d.nome, ordinabile: true },
    { chiave: 'email', titolo: 'Email', valore: (d) => d.email, ordinabile: true },
    { chiave: 'ruolo', titolo: 'Ruolo', valore: (d) => d.ruolo, ordinabile: true },
    {
      chiave: 'rapporto',
      titolo: 'Rapporto',
      valore: (d) => (d.soggetto ? `${d.rapporto} · ${d.soggetto}` : d.rapporto),
    },
    { chiave: 'accesso', titolo: 'Accesso', valore: (d) => (d.collegato ? 'Collegato' : 'Non collegato') },
  ];
  readonly carica = (q: QueryElenco) => this.api.dipendenti(q);
  readonly collegamento = (d: Dipendente) => ['/gestione/dipendenti', d.id];

  // Al rientro dalla scheda l'elemento può essere cambiato.
  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(d: Dipendente): Promise<void> {
    try {
      await this.api.riattivaDipendente(d.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
