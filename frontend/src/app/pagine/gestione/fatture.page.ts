import { Component, inject, signal, viewChild, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import {
  ETICHETTA_STATO_FATTURA,
  ETICHETTA_TIPO_FATTURA,
  FattureService,
  type FatturaElenco,
  type PaginaFatture,
  type TotaliElenco,
} from '../../core/fatture.service';
import { dataIt, euro } from '../../core/formati';
import type { QueryElenco } from '../../core/modelli';
import { SoggettiService } from '../../core/soggetti.service';
import { PreventiviService } from '../../core/preventivi.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { ElencoComponent, type Colonna } from '../../shared/elenco/elenco.component';

/** Elenco delle fatture e delle note di credito, con i totali del filtro e l'esportazione mensile. */
@Component({
  selector: 'app-fatture',
  imports: [IonContent, IonButton, IonText, RouterLink, FormsModule, ElencoComponent, CampoRicercaComponent],
  template: `
    <ion-content class="ion-padding">
      <h1>Fatture</h1>
      <p>
        Le fatture di acconto e a saldo si creano dalla scheda della commessa. Qui si trovano tutte, con le note di
        credito, e si segna quali sono state caricate sul portale.
      </p>
      <ion-button routerLink="/gestione/fatture/nuova" data-testid="nuova"> Nuova fattura libera </ion-button>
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
            <option value="">Tutti</option>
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
            @for (t of tipi; track t[0]) {
              <option [value]="t[0]" [selected]="elenco.query().filtri?.['tipo'] === t[0]">{{ t[1] }}</option>
            }
          </select>
        </label>
        <label class="filtro controlli">
          Anno
          <input
            type="number"
            min="2000"
            max="2200"
            [value]="elenco.query().filtri?.['anno'] ?? ''"
            (change)="elenco.filtra('anno', $any($event.target).value)"
            data-testid="filtro-anno"
          />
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

      @if (totali(); as t) {
        <p data-testid="totali">
          Totali del filtro, al netto delle note di credito: imponibile <strong>{{ euro(t.imponibile) }}</strong> · IVA
          <strong>{{ euro(t.iva) }}</strong> · totale <strong>{{ euro(t.totale) }}</strong>
        </p>
      }

      <h2>Esportazione per il commercialista</h2>
      <p>Un archivio con XML e PDF delle fatture del mese e il registro Excel con imponibile e IVA per aliquota.</p>
      <div class="esporta">
        <label class="filtro controlli">
          Mese
          <select [(ngModel)]="mese" name="mese" data-testid="esporta-mese">
            @for (m of mesi; track m[0]) {
              <option [ngValue]="m[0]">{{ m[1] }}</option>
            }
          </select>
        </label>
        <label class="filtro controlli">
          Anno
          <input type="number" min="2000" max="2200" [(ngModel)]="anno" name="anno" data-testid="esporta-anno" />
        </label>
        <ion-button fill="outline" (click)="esporta()" [disabled]="inCorso()" data-testid="esporta">Esporta</ion-button>
      </div>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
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
    .esporta {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 12px;
    }
  `,
})
export class FatturePage implements OnInit, ViewWillEnter {
  private readonly api = inject(FattureService);
  private readonly apiPreventivi = inject(PreventiviService);
  private readonly soggetti = inject(SoggettiService);
  private readonly route = inject(ActivatedRoute);
  private readonly elenco = viewChild.required<ElencoComponent<FatturaElenco>>(ElencoComponent);

  readonly euro = euro;
  readonly stati = Object.entries(ETICHETTA_STATO_FATTURA);
  readonly tipi = Object.entries(ETICHETTA_TIPO_FATTURA);
  readonly filtri = ['stato', 'tipo', 'anno', 'soggettoId'] as const;
  readonly cliente = signal<Voce | null>(null);
  readonly totali = signal<TotaliElenco | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly mesi: [number, string][] = [
    'Gennaio',
    'Febbraio',
    'Marzo',
    'Aprile',
    'Maggio',
    'Giugno',
    'Luglio',
    'Agosto',
    'Settembre',
    'Ottobre',
    'Novembre',
    'Dicembre',
  ].map((m, i) => [i + 1, m]);
  /** Il mese appena concluso: quello che si manda di solito al commercialista. */
  mese = (new Date().getMonth() || 12) as number;
  anno = new Date().getMonth() ? new Date().getFullYear() : new Date().getFullYear() - 1;

  readonly colonne: Colonna<FatturaElenco>[] = [
    { chiave: 'numero', titolo: 'Numero', valore: (f) => f.numeroStampato ?? 'Bozza', ordinabile: true },
    { chiave: 'data', titolo: 'Data', valore: (f) => dataIt(f.data), ordinabile: true },
    { chiave: 'tipo', titolo: 'Tipo', valore: (f) => ETICHETTA_TIPO_FATTURA[f.tipo] },
    { chiave: 'cliente', titolo: 'Cliente', valore: (f) => f.cliente },
    { chiave: 'stato', titolo: 'Stato', valore: (f) => ETICHETTA_STATO_FATTURA[f.stato] },
    { chiave: 'imponibile', titolo: 'Imponibile', valore: (f) => euro(f.imponibile) },
    { chiave: 'totale', titolo: 'Totale', valore: (f) => euro(f.totale), ordinabile: true },
  ];
  readonly carica = async (q: QueryElenco): Promise<PaginaFatture> => {
    const pagina = await this.api.elenco(q);
    this.totali.set(pagina.totali);
    return pagina;
  };
  readonly collegamento = (f: FatturaElenco): (string | number)[] => ['/gestione/fatture', f.id];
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

  async esporta(): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      scaricaFile(await this.api.esporta(this.anno, this.mese));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
