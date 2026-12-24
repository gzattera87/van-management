import { Component, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, IonToggle, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro, oggiIso } from '../../core/formati';
import { MagazzinoService, type Giacenza, type ValoreMagazzino } from '../../core/magazzino.service';
import type { QueryElenco } from '../../core/modelli';
import type { Colonna } from '../../shared/elenco/elenco.component';
import { ElencoComponent } from '../../shared/elenco/elenco.component';

type Riga = Giacenza & { id: number };

const quantita = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 3 });

@Component({
  selector: 'app-magazzino',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonToggle, IonText, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Magazzino</h1>
      <ion-button fill="outline" routerLink="/gestione/importa/giacenze" data-testid="inventario-excel">
        Inventario da Excel
      </ion-button>
      <app-elenco
        #elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [classe]="evidenza"
        [parametriExtra]="filtri"
        [riattivabile]="false"
      >
        <ion-toggle
          [checked]="elenco.query().filtri?.['sottoScorta'] === 'true'"
          (ionChange)="elenco.filtra('sottoScorta', $event.detail.checked ? 'true' : '')"
          data-testid="filtro-sotto-scorta"
          >Sotto scorta</ion-toggle
        >
        <ion-toggle
          [checked]="elenco.query().filtri?.['negativi'] === 'true'"
          (ionChange)="elenco.filtra('negativi', $event.detail.checked ? 'true' : '')"
          data-testid="filtro-negativi"
          >Negativi</ion-toggle
        >
      </app-elenco>

      <h2>Valore del magazzino</h2>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      <div class="valore">
        <label>
          Alla data
          <input type="date" [(ngModel)]="data" data-testid="valore-data" />
        </label>
        <ion-button fill="outline" [disabled]="!data" (click)="calcola()" data-testid="valore-calcola"
          >Calcola</ion-button
        >
        <ion-button fill="outline" [disabled]="!data" (click)="scarica()" data-testid="valore-excel"
          >Scarica Excel</ion-button
        >
      </div>
      @if (valore(); as v) {
        <p data-testid="valore-totale">
          Al {{ giorno(v.data) }}: <strong>{{ euro(v.totale) }}</strong> · {{ v.righe.length }} articoli
          @if (v.senzaCosto) {
            · {{ v.senzaCosto }} senza costo, esclusi dal totale
          }
        </p>
      }
    </ion-content>
  `,
  styles: `
    .valore {
      display: flex;
      flex-wrap: wrap;
      align-items: end;
      gap: 8px;
    }
    label {
      display: flex;
      flex-direction: column;
      font-size: 0.85rem;
    }
  `,
})
export class MagazzinoPage implements ViewWillEnter {
  private readonly api = inject(MagazzinoService);
  private readonly elenco = viewChild.required<ElencoComponent<Riga>>(ElencoComponent);

  readonly filtri = ['sottoScorta', 'negativi'] as const;
  readonly valore = signal<ValoreMagazzino | null>(null);
  readonly errore = signal('');
  data = oggiIso();
  readonly euro = euro;
  readonly giorno = dataIt;

  readonly colonne: Colonna<Riga>[] = [
    { chiave: 'codice', titolo: 'Codice', valore: (g) => g.codice, ordinabile: true },
    { chiave: 'descrizione', titolo: 'Descrizione', valore: (g) => g.descrizione, ordinabile: true },
    { chiave: 'giacenza', titolo: 'Giacenza', valore: (g) => `${quantita.format(g.giacenza)} ${g.unita}` },
    { chiave: 'impegnato', titolo: 'Impegnato', valore: (g) => quantita.format(g.impegnato) },
    { chiave: 'disponibile', titolo: 'Disponibile', valore: (g) => quantita.format(g.disponibile) },
    {
      chiave: 'inArrivo',
      titolo: 'In arrivo',
      valore: (g) =>
        !g.inArrivo
          ? '—'
          : quantita.format(g.inArrivo) + (g.consegnaPrevista ? ` dal ${dataIt(g.consegnaPrevista)}` : ''),
    },
    { chiave: 'valore', titolo: 'Valore', valore: (g) => (g.valore === null ? '—' : euro(g.valore)) },
    {
      chiave: 'avviso',
      titolo: 'Avviso',
      valore: (g) => (g.giacenza < 0 ? 'Giacenza negativa' : g.sottoScorta ? 'Sotto scorta' : ''),
    },
  ];
  readonly carica = async (q: QueryElenco) => {
    const p = await this.api.giacenze(q);
    return { totale: p.totale, elementi: p.elementi.map((g) => ({ ...g, id: g.articoloId })) };
  };
  readonly collegamento = (g: Riga) => ['/gestione/magazzino', g.articoloId];
  readonly evidenza = (g: Riga) => (g.giacenza < 0 ? 'negativo' : g.sottoScorta ? 'sotto-scorta' : '');

  ionViewWillEnter(): void {
    void this.elenco().ricarica(true);
  }

  async calcola(): Promise<void> {
    this.errore.set('');
    try {
      this.valore.set(await this.api.valore(this.data));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  async scarica(): Promise<void> {
    this.errore.set('');
    try {
      await this.api.scaricaValore(this.data);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
