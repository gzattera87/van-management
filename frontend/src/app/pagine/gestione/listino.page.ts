import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonList,
  IonSelect,
  IonSelectOption,
  IonText,
  IonTitle,
  IonToolbar,
  type ViewWillEnter,
} from '@ionic/angular';

import { ArticoliService, alberoCategorie } from '../../core/articoli.service';
import { euro, numero } from '../../core/formati';
import type { AggiornamentoListino, CategoriaArticolo, RichiestaListino } from '../../core/modelli';
import { Scheda } from '../../shared/scheda';

/** Aggiornamento del listino in percentuale: prima il confronto, poi la conferma. */
@Component({
  selector: 'app-listino',
  imports: [
    FormsModule,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonButton,
    IonText,
  ],
  styles: `
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: start;
      padding: 8px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      overflow-wrap: anywhere;
    }
    .importo {
      text-align: end;
      white-space: nowrap;
    }
  `,
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start"><ion-back-button defaultHref="/gestione/articoli" text="Articoli" /></ion-buttons>
        <ion-title>Aggiorna listino</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      <p data-testid="nota-listini">
        L'aggiornamento cambia il prezzo base degli articoli: i prezzi impostati nei listini di vendita restano come
        sono.
      </p>
      <form (ngSubmit)="calcola()">
        <ion-list lines="full">
          <ion-item>
            <ion-select
              label="Articoli"
              name="categoriaId"
              interface="popover"
              [ngModel]="categoriaId()"
              (ngModelChange)="categoriaId.set($event); azzera()"
              data-testid="campo-categoria"
            >
              <ion-select-option [value]="null">Tutti quelli attivi</ion-select-option>
              @for (c of albero(); track c.id) {
                <ion-select-option [value]="c.id">{{ c.etichetta }}</ion-select-option>
              }
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Variazione % (negativa per ridurre)"
              labelPlacement="floating"
              name="percentuale"
              type="number"
              step="0.01"
              inputmode="decimal"
              [ngModel]="percentuale()"
              (ngModelChange)="percentuale.set($event); azzera()"
              required
              data-testid="campo-percentuale"
            />
          </ion-item>
          <ion-item>
            <ion-select
              label="Arrotondamento"
              name="passo"
              interface="popover"
              [ngModel]="passo()"
              (ngModelChange)="passo.set($event); azzera()"
              data-testid="campo-passo"
            >
              @for (p of passi; track p) {
                <ion-select-option [value]="p">{{ formato(p) }}</ion-select-option>
              }
            </ion-select>
          </ion-item>
        </ion-list>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="calcola">Calcola anteprima</ion-button>
      </form>

      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (anteprima(); as a) {
        <p data-testid="riepilogo">
          {{ a.applicato ? 'Aggiornati' : 'Cambiano' }} {{ a.variati }} prezzi su {{ a.righe.length }} articoli.
        </p>
        @if (!a.applicato) {
          <ion-button [disabled]="inCorso() || !a.variati" (click)="applica()" data-testid="applica">
            Applica
          </ion-button>
        }
        <table>
          <thead>
            <tr>
              <th scope="col">Codice</th>
              <th scope="col">Descrizione</th>
              <th scope="col" class="importo">Prima</th>
              <th scope="col" class="importo">Dopo</th>
            </tr>
          </thead>
          <tbody>
            @for (r of a.righe; track r.id) {
              <tr data-testid="riga">
                <td>{{ r.codice }}</td>
                <td>{{ r.descrizione }}</td>
                <td class="importo">{{ formato(r.prezzoAttuale) }}</td>
                <td class="importo">{{ formato(r.prezzoNuovo) }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
    </ion-content>
  `,
})
export class ListinoPage extends Scheda implements ViewWillEnter {
  private readonly api = inject(ArticoliService);

  readonly passi = [0.01, 0.1, 0.5, 1];
  readonly formato = euro;
  readonly categoriaId = signal<number | null>(null);
  readonly percentuale = signal<string | number | null>(null);
  readonly passo = signal(0.01);
  readonly anteprima = signal<AggiornamentoListino | null>(null);
  private readonly categorie = signal<CategoriaArticolo[]>([]);
  readonly albero = computed(() => alberoCategorie(this.categorie()));

  async ionViewWillEnter(): Promise<void> {
    this.azzera();
    await this.esegui(async () => this.categorie.set(await this.api.categorie()));
  }

  /** Cambiando i parametri l'anteprima non vale più. */
  azzera(): void {
    this.anteprima.set(null);
  }

  async calcola(): Promise<void> {
    const richiesta = this.richiesta(false);
    if (!richiesta) return;
    this.azzera();
    await this.esegui(async () => this.anteprima.set(await this.api.aggiornaListino(richiesta)));
  }

  async applica(): Promise<void> {
    const a = this.anteprima();
    const richiesta = this.richiesta(true);
    if (!a || !richiesta || !(await this.conferma(`Aggiornare ${a.variati} prezzi?`, 'Aggiorna'))) return;
    const riuscito = await this.esegui(async () => {
      this.anteprima.set(await this.api.aggiornaListino({ ...richiesta, impronta: a.impronta }));
      await this.avvisa('Listino aggiornato');
    });
    // Prezzi cambiati nel frattempo: l'anteprima va ricalcolata.
    if (!riuscito) this.azzera();
  }

  private richiesta(applica: boolean): RichiestaListino | null {
    const percentuale = numero(this.percentuale());
    if (percentuale === null) {
      this.errore.set('Indica la variazione percentuale');
      return null;
    }
    return { categoriaId: this.categoriaId(), percentuale, passo: this.passo(), applica };
  }
}
