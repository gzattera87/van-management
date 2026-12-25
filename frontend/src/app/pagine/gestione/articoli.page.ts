import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonSelect, IonSelectOption, type ViewWillEnter } from '@ionic/angular';

import { ArticoliService, alberoCategorie } from '../../core/articoli.service';
import { messaggioErroreApi } from '../../core/errori';
import { euro } from '../../core/formati';
import type { Articolo, CategoriaArticolo, QueryElenco } from '../../core/modelli';
import { TIPI_ARTICOLO } from '../../core/modelli';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-articoli',
  imports: [IonContent, IonButton, IonSelect, IonSelectOption, RouterLink, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Articoli</h1>
      <ion-button routerLink="/gestione/articoli/nuovo" data-testid="nuovo">Nuovo articolo</ion-button>
      <ion-button fill="outline" routerLink="/gestione/importa/articoli" data-testid="importa-excel">
        Importa da Excel
      </ion-button>
      <ion-button fill="outline" routerLink="/gestione/articoli/listino" data-testid="aggiorna-listino">
        Aggiorna listino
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
          aria-label="Tipo"
          interface="popover"
          data-testid="filtro-tipo"
          [value]="elenco.query().filtri?.['tipo'] ?? ''"
          (ionChange)="elenco.filtra('tipo', $event.detail.value)"
        >
          <ion-select-option value="">Tutti i tipi</ion-select-option>
          @for (t of tipi; track t) {
            <ion-select-option [value]="t">{{ t }}</ion-select-option>
          }
        </ion-select>
        <ion-select
          aria-label="Categoria"
          interface="popover"
          data-testid="filtro-categoria"
          [value]="elenco.query().filtri?.['categoriaId'] ?? ''"
          (ionChange)="elenco.filtra('categoriaId', $event.detail.value)"
        >
          <ion-select-option value="">Tutte le categorie</ion-select-option>
          @for (c of albero(); track c.id) {
            <ion-select-option [value]="'' + c.id">{{ c.etichetta }}</ion-select-option>
          }
        </ion-select>
      </app-elenco>
    </ion-content>
  `,
})
export class ArticoliPage implements ViewWillEnter {
  private readonly api = inject(ArticoliService);
  private readonly elenco = viewChild.required<ElencoComponent<Articolo>>(ElencoComponent);

  readonly tipi = TIPI_ARTICOLO;
  readonly filtri = ['tipo', 'categoriaId'] as const;
  private readonly categorie = signal<CategoriaArticolo[]>([]);
  readonly albero = computed(() => alberoCategorie(this.categorie()));

  readonly colonne: Colonna<Articolo>[] = [
    { chiave: 'codice', titolo: 'Codice', valore: (a) => a.codice, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (a) => a.descrizione, ordinabile: true },
    { chiave: 'tipo', titolo: 'Tipo', valore: (a) => a.tipo },
    { chiave: 'categoria', titolo: 'Categoria', valore: (a) => a.categoria ?? '' },
    { chiave: 'unita', titolo: 'Unità', valore: (a) => a.unita },
    { chiave: 'prezzoListino', titolo: 'Prezzo base', valore: (a) => euro(a.prezzoListino), ordinabile: true },
    { chiave: 'costo', titolo: 'Costo', valore: (a) => (a.costo === null ? '—' : euro(a.costo)), ordinabile: true },
  ];
  readonly carica = (q: QueryElenco) => this.api.articoli(q);
  readonly collegamento = (a: Articolo) => ['/gestione/articoli', a.id];

  async ionViewWillEnter(): Promise<void> {
    void this.elenco().ricarica();
    try {
      this.categorie.set(await this.api.categorie());
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }

  async riattiva(a: Articolo): Promise<void> {
    try {
      await this.api.salvaArticolo({ ...a, attivo: true }, a.id);
      await this.elenco().ricarica(true);
    } catch (e) {
      this.elenco().errore.set(messaggioErroreApi(e));
    }
  }
}
