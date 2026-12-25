import { BreakpointObserver } from '@angular/cdk/layout';
import { CdkTableModule } from '@angular/cdk/table';
import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonProgressBar, IonSearchbar, IonText, IonToggle } from '@ionic/angular';
import { map } from 'rxjs';

import { DIMENSIONE_PAGINA } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Pagina, QueryElenco } from '../../core/modelli';

export interface Colonna<T> {
  /** Identifica la colonna; se `ordinabile`, è anche il campo di ordinamento chiesto al server. */
  chiave: string;
  titolo: string;
  valore: (x: T) => string;
  ordinabile?: boolean;
}

/** Sotto questa larghezza si mostrano schede verticali invece della tabella. */
export const SCHERMO_STRETTO = '(max-width: 767.98px)';

/**
 * Elenco dell'area Gestione: ricerca, ordinamento e paginazione sono fatti dal server e il loro stato sta nella query
 * string, così tornando indietro si ritrovano. La prima colonna è il collegamento alla scheda dell'elemento.
 */
@Component({
  selector: 'app-elenco',
  imports: [CdkTableModule, RouterLink, IonSearchbar, IonToggle, IonButton, IonBadge, IonText, IonProgressBar],
  template: `
    <div class="filtri">
      <ion-searchbar
        [value]="query().q"
        [debounce]="300"
        placeholder="Cerca"
        aria-label="Cerca"
        data-testid="cerca"
        (ionInput)="cercato($event.detail.value ?? '')"
      />
      @if (disattivabili()) {
        <ion-toggle
          [checked]="query().disattivati"
          (ionChange)="mostraDisattivati($event.detail.checked)"
          data-testid="mostra-disattivati"
          >Mostra disattivati</ion-toggle
        >
      }
      <ng-content />
    </div>

    @if (inCorso()) {
      <ion-progress-bar type="indeterminate" />
    }
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-elenco">{{ errore() }}</p></ion-text
      >
    }

    @if (stretto()) {
      <ul class="schede">
        @for (x of elementi(); track x.id) {
          <li data-testid="riga" [class]="classe()(x)" [class.disattivato]="x.attivo === false">
            <a class="titolo" [routerLink]="collegamento()(x)">{{ colonne()[0].valore(x) }}</a>
            <dl>
              @for (c of colonne().slice(1); track c.chiave) {
                <div>
                  <dt>{{ c.titolo }}</dt>
                  <dd>{{ c.valore(x) }}</dd>
                </div>
              }
            </dl>
            @if (x.attivo === false) {
              <ion-badge color="medium">Disattivato</ion-badge>
              @if (riattivabile()) {
                <ion-button size="small" fill="outline" (click)="riattiva.emit(x)" data-testid="riattiva"
                  >Riattiva</ion-button
                >
              }
            }
          </li>
        }
      </ul>
      @if (ordinabili().length) {
        <div class="ordina-schede">
          <span>Ordina per</span>
          @for (c of ordinabili(); track c.chiave) {
            <button type="button" (click)="ordina(c.chiave)" [attr.data-testid]="'ordina-' + c.chiave">
              {{ c.titolo }} {{ freccia(c.chiave) }}
            </button>
          }
        </div>
      }
    } @else {
      <table cdk-table [dataSource]="elementi()">
        @for (c of colonne(); track c.chiave; let primo = $first) {
          <ng-container [cdkColumnDef]="c.chiave">
            <th cdk-header-cell *cdkHeaderCellDef scope="col" [attr.aria-sort]="ariaSort(c.chiave)">
              @if (c.ordinabile) {
                <button type="button" (click)="ordina(c.chiave)" [attr.data-testid]="'ordina-' + c.chiave">
                  {{ c.titolo }} {{ freccia(c.chiave) }}
                </button>
              } @else {
                {{ c.titolo }}
              }
            </th>
            <td cdk-cell *cdkCellDef="let x">
              @if (primo) {
                <a [routerLink]="collegamento()(x)">{{ c.valore(x) }}</a>
              } @else {
                {{ c.valore(x) }}
              }
            </td>
          </ng-container>
        }
        <ng-container cdkColumnDef="stato">
          <th cdk-header-cell *cdkHeaderCellDef scope="col"><span class="solo-lettori">Stato</span></th>
          <td cdk-cell *cdkCellDef="let x">
            @if (x.attivo === false) {
              <ion-badge color="medium">Disattivato</ion-badge>
              @if (riattivabile()) {
                <ion-button size="small" fill="outline" (click)="riattiva.emit(x)" data-testid="riattiva"
                  >Riattiva</ion-button
                >
              }
            }
          </td>
        </ng-container>
        <tr cdk-header-row *cdkHeaderRowDef="chiavi()"></tr>
        <tr
          cdk-row
          *cdkRowDef="let x; columns: chiavi()"
          data-testid="riga"
          [class]="classe()(x)"
          [class.disattivato]="x.attivo === false"
        ></tr>
      </table>
    }

    @if (caricato() && !elementi().length) {
      <p data-testid="nessuno">Nessun risultato.</p>
    }

    <nav class="pagine" aria-label="Pagine">
      <ion-button
        fill="clear"
        [disabled]="query().pagina <= 1"
        (click)="vaiPagina(query().pagina - 1)"
        data-testid="pagina-precedente"
        >Precedente</ion-button
      >
      <span data-testid="intervallo">{{ intervallo() }}</span>
      <ion-button
        fill="clear"
        [disabled]="query().pagina >= pagine()"
        (click)="vaiPagina(query().pagina + 1)"
        data-testid="pagina-successiva"
        >Successiva</ion-button
      >
    </nav>
  `,
  styles: `
    .filtri {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px 16px;
    }
    .filtri ion-searchbar {
      flex: 1 1 240px;
      padding-inline: 0;
    }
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
    /* Un codice o un importo spezzato su due righe non si legge né si ricopia. */
    td.cdk-column-codice,
    td.cdk-column-prezzoListino,
    td.cdk-column-costo {
      white-space: nowrap;
    }
    th button,
    .ordina-schede button {
      background: none;
      border: 0;
      padding: 4px 0;
      font: inherit;
      font-weight: 600;
      color: inherit;
      cursor: pointer;
    }
    tr.negativo td,
    li.negativo {
      background: rgba(var(--ion-color-danger-rgb), 0.12);
    }
    tr.sotto-scorta td,
    li.sotto-scorta {
      background: rgba(var(--ion-color-warning-rgb), 0.18);
    }
    .disattivato td,
    li.disattivato {
      opacity: 0.7;
    }
    .schede {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .schede li {
      border: 1px solid var(--ion-border-color, #ddd);
      border-radius: 8px;
      padding: 12px;
      margin-bottom: 8px;
      overflow-wrap: anywhere;
    }
    .titolo {
      font-weight: 600;
      display: block;
    }
    dl {
      margin: 8px 0 0;
    }
    dl div {
      display: flex;
      gap: 8px;
    }
    dt {
      color: var(--ion-color-medium);
    }
    dd {
      margin: 0;
      min-width: 0;
    }
    .ordina-schede {
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
      align-items: center;
    }
    .pagine span {
      white-space: nowrap;
    }
    .pagine {
      display: flex;
      align-items: center;
      justify-content: flex-end;
      gap: 8px;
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
export class ElencoComponent<T extends { id: number; attivo?: boolean }> {
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly colonne = input.required<Colonna<T>[]>();
  readonly carica = input.required<(q: QueryElenco) => Promise<Pagina<T>>>();
  /** Comandi del router per aprire la scheda di un elemento. */
  readonly collegamento = input.required<(x: T) => unknown[]>();
  readonly riattiva = output<T>();
  /** Classe per evidenziare una riga: `negativo` o `sotto-scorta`. */
  readonly classe = input<(x: T) => string>(() => '');
  /** Altri parametri della query string da passare al server (i filtri proiettati nel componente). */
  readonly parametriExtra = input<readonly string[]>([]);
  /** False per i documenti, che non si disattivano. */
  readonly disattivabili = input(true);
  /** False se il ruolo non può riattivare gli elementi. */
  readonly riattivabile = input(true);

  // Il router di Ionic consegna i parametri solo dopo aver attivato la pagina: si parte dall'istantanea.
  private readonly parametri = toSignal(this.route.queryParamMap, { initialValue: this.route.snapshot.queryParamMap });
  readonly query = computed<QueryElenco>(() => {
    const p = this.parametri();
    return {
      q: p.get('q') ?? '',
      ordina: p.get('ordina') ?? '',
      pagina: Math.max(1, Math.trunc(Number(p.get('pagina'))) || 1),
      disattivati: p.get('disattivati') === '1',
      ...(this.parametriExtra().length
        ? { filtri: Object.fromEntries(this.parametriExtra().flatMap((n) => (p.get(n) ? [[n, p.get(n)!]] : []))) }
        : {}),
    };
  });

  readonly stretto = toSignal(
    inject(BreakpointObserver)
      .observe(SCHERMO_STRETTO)
      .pipe(map((s) => s.matches)),
    {
      initialValue: false,
    },
  );
  readonly elementi = signal<T[]>([]);
  readonly totale = signal(0);
  readonly caricato = signal(false);
  readonly inCorso = signal(false);
  readonly errore = signal('');

  readonly chiavi = computed(() => [...this.colonne().map((c) => c.chiave), 'stato']);
  readonly ordinabili = computed(() => this.colonne().filter((c) => c.ordinabile));
  readonly pagine = computed(() => Math.max(1, Math.ceil(this.totale() / DIMENSIONE_PAGINA)));
  readonly intervallo = computed(() => {
    if (!this.totale()) return '0 di 0';
    const da = (this.query().pagina - 1) * DIMENSIONE_PAGINA + 1;
    return `${da}–${da + this.elementi().length - 1} di ${this.totale()}`;
  });

  /** Richiesta in viaggio: evita di ripeterla e fa scartare le risposte superate. */
  private richiesta = '';
  private numero = 0;

  constructor() {
    effect(() => {
      this.query();
      this.azienda.aziendaId();
      untracked(() => void this.ricarica());
    });
  }

  async ricarica(forzata = false): Promise<void> {
    const aziendaId = this.azienda.aziendaId();
    if (aziendaId === null) return;
    const query = this.query();
    const chiave = JSON.stringify([aziendaId, query]);
    if (!forzata && chiave === this.richiesta) return;
    this.richiesta = chiave;
    const numero = ++this.numero;
    this.inCorso.set(true);
    this.errore.set('');
    try {
      const risposta = await this.carica()(query);
      if (numero !== this.numero) return;
      this.elementi.set(risposta.elementi);
      this.totale.set(risposta.totale);
      this.caricato.set(true);
      // La pagina chiesta non esiste più (elementi eliminati): si va all'ultima.
      if (!risposta.elementi.length && query.pagina > this.pagine()) this.vaiPagina(this.pagine());
    } catch (e) {
      if (numero === this.numero) this.errore.set(messaggioErroreApi(e));
    } finally {
      if (numero === this.numero) {
        this.richiesta = '';
        this.inCorso.set(false);
      }
    }
  }

  cercato(q: string): void {
    if (q !== this.query().q) this.naviga({ q, pagina: 1 });
  }
  mostraDisattivati(disattivati: boolean): void {
    if (disattivati !== this.query().disattivati) this.naviga({ disattivati, pagina: 1 });
  }
  /** Primo tocco crescente, secondo decrescente. */
  ordina(campo: string): void {
    this.naviga({ ordina: this.query().ordina === campo ? `-${campo}` : campo, pagina: 1 });
  }
  vaiPagina(pagina: number): void {
    this.naviga({ pagina });
  }

  ariaSort(campo: string): 'ascending' | 'descending' | null {
    const o = this.query().ordina;
    return o === campo ? 'ascending' : o === `-${campo}` ? 'descending' : null;
  }
  freccia(campo: string): string {
    const verso = this.ariaSort(campo);
    return verso === 'ascending' ? '▲' : verso === 'descending' ? '▼' : '';
  }

  /** Imposta uno dei filtri aggiuntivi; vuoto lo toglie. */
  filtra(nome: string, valore: string | number | null): void {
    const testo = valore === null ? '' : String(valore);
    const filtri = this.query().filtri ?? {};
    if ((filtri[nome] ?? '') === testo) return;
    this.naviga({ filtri: { ...filtri, [nome]: testo }, pagina: 1 });
  }

  private naviga(modifiche: Partial<QueryElenco>): void {
    const q = { ...this.query(), ...modifiche };
    void this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: true,
      queryParams: {
        q: q.q || null,
        ordina: q.ordina || null,
        pagina: q.pagina > 1 ? q.pagina : null,
        disattivati: q.disattivati ? 1 : null,
        ...Object.fromEntries(this.parametriExtra().map((n) => [n, q.filtri?.[n] || null])),
      },
    });
  }
}
