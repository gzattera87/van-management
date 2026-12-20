import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, type ViewWillEnter } from '@ionic/angular';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Dipendente, QueryElenco } from '../../core/modelli';
import { Colonna, ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-dipendenti',
  imports: [IonContent, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Dipendenti</h1>
      <ion-button routerLink="/gestione/dipendenti/nuovo" data-testid="nuovo">Nuovo dipendente</ion-button>
      <ion-button fill="outline" routerLink="/gestione/importa/dipendenti" data-testid="importa-excel">
        Importa da Excel
      </ion-button>
      <app-elenco [colonne]="colonne" [carica]="carica" [collegamento]="collegamento" (riattiva)="riattiva($event)" />
    </ion-content>
  `,
})
export class DipendentiPage implements ViewWillEnter {
  private readonly api = inject(AnagraficheService);
  private readonly elenco = viewChild.required<ElencoComponent<Dipendente>>(ElencoComponent);

  readonly colonne: Colonna<Dipendente>[] = [
    { chiave: 'cognome', titolo: 'Cognome', valore: (d) => d.cognome, ordinabile: true },
    { chiave: 'nome', titolo: 'Nome', valore: (d) => d.nome, ordinabile: true },
    { chiave: 'email', titolo: 'Email', valore: (d) => d.email, ordinabile: true },
    { chiave: 'ruolo', titolo: 'Ruolo', valore: (d) => d.ruolo, ordinabile: true },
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
