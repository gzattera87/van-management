import { Component, inject, signal, viewChild, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonContent, type ViewWillEnter } from '@ionic/angular';

import { CommesseService, ETICHETTA_STATO, etichettaCommessa, type CommessaElenco } from '../../core/commesse.service';
import { dataIt, euro } from '../../core/formati';
import type { QueryElenco } from '../../core/modelli';
import { PreventiviService } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

@Component({
  selector: 'app-commesse',
  imports: [IonContent, IonButton, RouterLink, FormsModule, ElencoComponent, CampoRicercaComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Commesse</h1>
      <p>Un allestimento nasce da un preventivo accettato: aprila dalla scheda del preventivo.</p>
      <ion-button routerLink="/gestione/commesse/nuova" data-testid="nuovo">Nuovo intervento</ion-button>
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
            <option value="">Tutte</option>
            <option value="aperte" [selected]="elenco.query().filtri?.['stato'] === 'aperte'">Aperte</option>
            @for (s of stati; track s[0]) {
              <option [value]="s[0]" [selected]="elenco.query().filtri?.['stato'] === s[0]">{{ s[1] }}</option>
            }
          </select>
        </label>
        <label class="filtro controlli">
          Tipo
          <select
            [value]="elenco.query().filtri?.['tipo'] ?? ''"
            (change)="elenco.filtra('tipo', $any($event.target).value)"
            data-testid="filtro-tipo"
          >
            <option value="">Tutti</option>
            <option value="Allestimento" [selected]="elenco.query().filtri?.['tipo'] === 'Allestimento'">
              Allestimento
            </option>
            <option value="Intervento" [selected]="elenco.query().filtri?.['tipo'] === 'Intervento'">Intervento</option>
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
export class CommessePage implements OnInit, ViewWillEnter {
  private readonly api = inject(CommesseService);
  private readonly apiPreventivi = inject(PreventiviService);
  private readonly soggetti = inject(SoggettiService);
  private readonly route = inject(ActivatedRoute);
  private readonly elenco = viewChild.required<ElencoComponent<CommessaElenco>>(ElencoComponent);

  readonly stati = Object.entries(ETICHETTA_STATO);
  readonly filtri = ['stato', 'tipo', 'soggettoId'] as const;
  readonly cliente = signal<Voce | null>(null);

  readonly colonne: Colonna<CommessaElenco>[] = [
    { chiave: 'numero', titolo: 'Numero', valore: etichettaCommessa, ordinabile: true },
    { chiave: 'titolo', titolo: 'Titolo', valore: (c) => c.titolo },
    { chiave: 'cliente', titolo: 'Cliente', valore: (c) => c.soggetto },
    { chiave: 'veicolo', titolo: 'Veicolo', valore: (c) => c.veicolo ?? '' },
    { chiave: 'tipo', titolo: 'Tipo', valore: (c) => c.tipo },
    { chiave: 'stato', titolo: 'Stato', valore: (c) => ETICHETTA_STATO[c.stato], ordinabile: true },
    {
      chiave: 'consegnaPrevista',
      titolo: 'Consegna prevista',
      valore: (c) => (c.consegnaPrevista ? dataIt(c.consegnaPrevista) : ''),
      ordinabile: true,
    },
    { chiave: 'ricavo', titolo: 'Ricavo previsto', valore: (c) => euro(c.ricavoPrevisto) },
  ];
  readonly carica = (q: QueryElenco): ReturnType<CommesseService['elenco']> => this.api.elenco(q);
  readonly collegamento = (c: CommessaElenco): (string | number)[] => ['/gestione/commesse', c.id];
  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.apiPreventivi.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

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
