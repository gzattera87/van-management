import { Component, inject, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { ListiniService, type ListinoElenco } from '../../core/listini.service';
import type { Pagina, QueryElenco } from '../../core/modelli';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

/** Listini di vendita: elenco. */
@Component({
  selector: 'app-listini',
  imports: [IonContent, IonButton, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Listini</h1>
      <ion-button routerLink="/gestione/listini/nuovo" data-testid="nuovo">Nuovo listino</ion-button>
      <app-elenco [colonne]="colonne" [carica]="carica" [collegamento]="collegamento" (riattiva)="riattiva($event)" />
    </ion-content>
  `,
})
export class ListiniPage implements ViewWillEnter {
  private readonly api = inject(ListiniService);
  private readonly elenco = viewChild.required<ElencoComponent<ListinoElenco>>(ElencoComponent);

  readonly colonne: Colonna<ListinoElenco>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (l) => l.nome, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (l) => l.descrizione ?? '' },
    { chiave: 'prezzi', titolo: 'Prezzi impostati', valore: (l) => String(l.numeroPrezzi) },
  ];
  readonly carica = (q: QueryElenco): Promise<Pagina<ListinoElenco>> => this.api.elenco(q);
  readonly collegamento = (l: ListinoElenco): unknown[] => ['/gestione/listini', l.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  async riattiva(l: ListinoElenco): Promise<void> {
    try {
      const { xmin } = await this.api.listino(l.id);
      await this.api.salva({ nome: l.nome, descrizione: l.descrizione, attivo: true, xmin }, l.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
