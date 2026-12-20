import { Component, inject, signal, viewChild, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonContent, type ViewWillEnter } from '@ionic/angular';

import { dataIt, euro } from '../../core/formati';
import type { QueryElenco } from '../../core/modelli';
import { etichettaNumero, PreventiviService, type PreventivoElenco } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-preventivi',
  imports: [IonContent, IonButton, RouterLink, FormsModule, ElencoComponent, CampoRicercaComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Preventivi</h1>
      <ion-button routerLink="/gestione/preventivi/nuovo" data-testid="nuovo">Nuovo preventivo</ion-button>
      <ion-button
        fill="outline"
        routerLink="/gestione/preventivi/nuovo"
        [queryParams]="{ rapido: 1 }"
        data-testid="nuovo-rapido"
      >
        Preventivo rapido
      </ion-button>
      <app-elenco
        #elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [parametriExtra]="filtri"
        [disattivabili]="false"
      >
        <label class="filtro controlli">
          Stato
          <select
            [value]="elenco.query().filtri?.['stato'] ?? ''"
            (change)="elenco.filtra('stato', $any($event.target).value)"
            data-testid="filtro-stato"
          >
            <option value="">Tutti (senza superati)</option>
            @for (s of stati; track s) {
              <option [value]="s" [selected]="elenco.query().filtri?.['stato'] === s">{{ s }}</option>
            }
          </select>
        </label>
        <app-campo-ricerca
          class="filtro-cliente"
          etichetta="Cliente"
          [cerca]="cercaCliente"
          [ngModel]="cliente()"
          (scelta)="scegliCliente($event)"
          data-testid="filtro-cliente"
        />
        <label class="filtro controlli">
          In scadenza entro
          <input
            type="date"
            [value]="elenco.query().filtri?.['scadeEntro'] ?? ''"
            (change)="elenco.filtra('scadeEntro', $any($event.target).value)"
            data-testid="filtro-scadenza"
          />
        </label>
      </app-elenco>
    </ion-content>
  `,
  styles: `
    .filtro {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .filtro-cliente {
      flex: 0 1 260px;
    }
  `,
})
export class PreventiviPage implements OnInit, ViewWillEnter {
  private readonly api = inject(PreventiviService);
  private readonly soggetti = inject(SoggettiService);
  private readonly route = inject(ActivatedRoute);
  private readonly elenco = viewChild.required<ElencoComponent<PreventivoElenco>>(ElencoComponent);

  readonly stati = ['Bozza', 'Inviato', 'Scaduto', 'Accettato', 'Rifiutato', 'Superato'];
  readonly filtri = ['stato', 'soggettoId', 'scadeEntro'] as const;
  readonly cliente = signal<Voce | null>(null);

  readonly colonne: Colonna<PreventivoElenco>[] = [
    { chiave: 'numero', titolo: 'Numero', valore: etichettaNumero, ordinabile: true },
    { chiave: 'data', titolo: 'Data', valore: (p) => dataIt(p.data), ordinabile: true },
    { chiave: 'cliente', titolo: 'Cliente', valore: (p) => p.soggetto },
    { chiave: 'oggetto', titolo: 'Oggetto', valore: (p) => p.oggetto },
    { chiave: 'veicolo', titolo: 'Veicolo', valore: (p) => p.veicolo ?? '' },
    { chiave: 'validoFino', titolo: 'Valido fino al', valore: (p) => dataIt(p.validoFino), ordinabile: true },
    { chiave: 'stato', titolo: 'Stato', valore: (p) => (p.scaduto ? 'Scaduto' : p.stato) },
    { chiave: 'totale', titolo: 'Totale', valore: (p) => euro(p.totale), ordinabile: true },
  ];
  readonly carica = (q: QueryElenco): ReturnType<PreventiviService['elenco']> => this.api.elenco(q);
  readonly collegamento = (p: PreventivoElenco): (string | number)[] => ['/gestione/preventivi', p.id];
  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.api.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  async ngOnInit(): Promise<void> {
    const id = Number(this.route.snapshot.queryParamMap.get('soggettoId'));
    if (!id) return;
    const s = await this.soggetti.soggetto(id);
    this.cliente.set({ id, etichetta: s.nomeCompleto });
  }

  ionViewWillEnter(): void {
    void this.elenco().ricarica();
  }

  scegliCliente(v: Voce | null): void {
    this.cliente.set(v);
    this.elenco().filtra('soggettoId', v?.id ?? null);
  }
}
