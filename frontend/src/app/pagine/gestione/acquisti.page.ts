import { Component, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import {
  AcquistiService,
  type GruppoFabbisogno,
  type OrdineElenco,
  type RigaFabbisogno,
  type StatoOrdine,
} from '../../core/acquisti.service';
import { dataIt, euro, numero } from '../../core/formati';
import type { QueryElenco } from '../../core/modelli';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';
import { Scheda } from '../../shared/scheda';

const quantita = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 3 });

/** Cosa ordinare, ordini in ritardo ed elenco degli ordini. */
@Component({
  selector: 'app-acquisti',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText, ElencoComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Acquisti</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (inRitardo().length) {
        <h2>In ritardo</h2>
        <ul data-testid="in-ritardo">
          @for (o of inRitardo(); track o.id) {
            <li>
              <a [routerLink]="['/gestione/acquisti', o.id]">Ordine {{ o.numero }}/{{ o.anno }}</a>
              · {{ o.fornitore }} · consegna prevista {{ giorno(o.consegnaPrevista!) }}
            </li>
          }
        </ul>
      }

      <h2>Da ordinare</h2>
      @if (caricato() && !gruppi().length) {
        <p data-testid="niente-da-ordinare">Niente da ordinare: commesse e scorte minime sono coperte.</p>
      }
      @for (g of gruppi(); track g.fornitoreId) {
        <section data-testid="gruppo">
          <h3>{{ g.fornitore ?? 'Senza fornitore preferito' }}</h3>
          @if (g.fornitoreId === null) {
            <p>Scegli il fornitore preferito nella scheda dell'articolo: poi si ordina da qui.</p>
          }
          <table>
            <thead>
              <tr>
                @if (g.fornitoreId !== null) {
                  <th scope="col"><span class="solo-lettori">Scegli</span></th>
                }
                <th scope="col">Articolo</th>
                <th scope="col" class="num">Impegnato</th>
                <th scope="col" class="num">Scorta</th>
                <th scope="col" class="num">Giacenza</th>
                <th scope="col" class="num">In arrivo</th>
                <th scope="col">Serve entro</th>
                <th scope="col" class="num">Da ordinare</th>
              </tr>
            </thead>
            <tbody>
              @for (r of g.righe; track r.articoloId) {
                <tr data-testid="da-ordinare">
                  @if (g.fornitoreId !== null) {
                    <td>
                      <input
                        type="checkbox"
                        [checked]="!esclusi().has(r.articoloId)"
                        (change)="scegli(r)"
                        [attr.aria-label]="'Ordina ' + r.codice"
                      />
                    </td>
                  }
                  <td>
                    <a [routerLink]="['/gestione/articoli', r.articoloId]">{{ r.codice }}</a> · {{ r.descrizione }}
                    @if (r.codiceFornitore) {
                      <small>({{ r.codiceFornitore }})</small>
                    }
                  </td>
                  <td class="num">{{ q(r.impegnato) }}</td>
                  <td class="num">{{ r.scortaMinima === null ? '—' : q(r.scortaMinima) }}</td>
                  <td class="num">{{ q(r.giacenza) }}</td>
                  <td class="num">{{ q(r.inArrivo) }}</td>
                  <td>{{ r.dataBisogno ? giorno(r.dataBisogno) : '—' }}</td>
                  <td class="num">
                    @if (g.fornitoreId === null) {
                      {{ q(r.daOrdinare) }} {{ r.unita }}
                    } @else {
                      <input
                        class="quantita"
                        inputmode="decimal"
                        [name]="'q' + r.articoloId"
                        [ngModel]="quantitaDi(r)"
                        (ngModelChange)="quantitaScritte[r.articoloId] = $event"
                        [attr.aria-label]="'Quantità di ' + r.codice"
                        data-testid="quantita-da-ordinare"
                      />
                      {{ r.unita }}
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
          @if (g.fornitoreId !== null) {
            <ion-button [disabled]="inCorso() || !scelti(g).length" (click)="ordina(g)" data-testid="crea-ordine"
              >Crea l'ordine</ion-button
            >
          }
        </section>
      }

      <h2>Ordini</h2>
      <ion-button fill="outline" routerLink="/gestione/acquisti/nuovo" data-testid="nuovo-ordine"
        >Nuovo ordine</ion-button
      >
      <app-elenco
        #elenco
        [colonne]="colonne"
        [carica]="carica"
        [collegamento]="collegamento"
        [parametriExtra]="filtri"
        [disattivabili]="false"
        [riattivabile]="false"
      >
        <label class="stato">
          Stato
          <select
            [ngModel]="elenco.query().filtri?.['stato'] ?? ''"
            (ngModelChange)="elenco.filtra('stato', $event)"
            data-testid="filtro-stato"
          >
            <option value="">Tutti</option>
            @for (s of stati; track s) {
              <option [value]="s">{{ s }}</option>
            }
          </select>
        </label>
      </app-elenco>
    </ion-content>
  `,
  styles: `
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      text-align: left;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      text-align: right;
    }
    .quantita {
      width: 80px;
      text-align: right;
    }
    section {
      margin-bottom: 16px;
      overflow-x: auto;
    }
    .stato {
      display: flex;
      gap: 4px;
      align-items: center;
    }
    .solo-lettori {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }
  `,
})
export class AcquistiPage extends Scheda implements ViewWillEnter {
  private readonly api = inject(AcquistiService);
  private readonly router = inject(Router);
  private readonly elenco = viewChild.required<ElencoComponent<OrdineElenco>>(ElencoComponent);

  readonly gruppi = signal<GruppoFabbisogno[]>([]);
  readonly inRitardo = signal<OrdineElenco[]>([]);
  readonly caricato = signal(false);
  /** Articoli tolti dall'ordine: di norma si ordina tutto il gruppo. */
  readonly esclusi = signal(new Set<number>());
  quantitaScritte: Record<number, string> = {};

  readonly filtri = ['stato'] as const;
  readonly stati: StatoOrdine[] = ['Bozza', 'Inviato', 'Chiuso', 'Annullato'];
  readonly giorno = dataIt;

  readonly colonne: Colonna<OrdineElenco>[] = [
    { chiave: 'numero', titolo: 'Numero', valore: (o) => `${o.numero}/${o.anno}`, ordinabile: true },
    { chiave: 'fornitore', titolo: 'Fornitore', valore: (o) => o.fornitore },
    { chiave: 'data', titolo: 'Data', valore: (o) => dataIt(o.data), ordinabile: true },
    {
      chiave: 'consegnaPrevista',
      titolo: 'Consegna',
      valore: (o) => (o.consegnaPrevista ? dataIt(o.consegnaPrevista) : '—'),
      ordinabile: true,
    },
    { chiave: 'totale', titolo: 'Totale', valore: (o) => euro(o.totale), ordinabile: true },
    {
      chiave: 'situazione',
      titolo: 'Stato',
      valore: (o) => o.stato + (o.ricevutoInParte ? ' · ricevuto in parte' : '') + (o.inRitardo ? ' · in ritardo' : ''),
    },
  ];
  readonly carica = (q: QueryElenco) => this.api.ordini(q);
  readonly collegamento = (o: OrdineElenco) => ['/gestione/acquisti', o.id];

  ionViewWillEnter(): void {
    void this.elenco().ricarica(true);
    void this.ricarica();
  }

  private async ricarica(): Promise<void> {
    await this.esegui(async () => {
      const [gruppi, inRitardo] = await Promise.all([this.api.daOrdinare(), this.api.inRitardo()]);
      this.gruppi.set(gruppi);
      this.inRitardo.set(inRitardo);
      this.esclusi.set(new Set());
      this.quantitaScritte = {};
      this.caricato.set(true);
    });
  }

  q(v: number): string {
    return quantita.format(v);
  }

  quantitaDi(r: RigaFabbisogno): string {
    return this.quantitaScritte[r.articoloId] ?? String(r.daOrdinare);
  }

  scegli(r: RigaFabbisogno): void {
    this.esclusi.update((s) => {
      const nuovi = new Set(s);
      if (!nuovi.delete(r.articoloId)) nuovi.add(r.articoloId);
      return nuovi;
    });
  }

  scelti(g: GruppoFabbisogno): RigaFabbisogno[] {
    return g.righe.filter((r) => !this.esclusi().has(r.articoloId));
  }

  async ordina(g: GruppoFabbisogno): Promise<void> {
    const righe = this.scelti(g).map((r) => ({
      articoloId: r.articoloId,
      quantita: numero(this.quantitaDi(r)) ?? 0,
    }));
    if (righe.some((r) => r.quantita <= 0)) {
      this.errore.set('Indica una quantità maggiore di zero per ogni articolo scelto');
      return;
    }
    await this.esegui(async () => {
      const ordine = await this.api.daFabbisogno(g.fornitoreId!, righe);
      await this.router.navigate(['/gestione/acquisti', ordine.id]);
    });
  }
}
