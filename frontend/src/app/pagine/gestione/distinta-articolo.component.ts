import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  type OnChanges,
  type OnInit,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonText } from '@ionic/angular';

import {
  DistinteService,
  type CalcoloDistinta,
  type Distinta,
  type FaseDistinta,
  type RigaDistinta,
  type VersioneDistinta,
} from '../../core/distinte.service';
import { dataOraIt, euro, numero } from '../../core/formati';
import type { Articolo, TipoLavorazione } from '../../core/modelli';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { Scheda } from '../../shared/scheda';

/**
 * Distinta base di un assieme: versioni, editor di materiali e fasi e riepilogo. Si usa con la sola tastiera: scelto
 * il materiale il cursore va alla quantità, Invio torna alla ricerca; Invio sui minuti aggiunge un'altra fase.
 */
@Component({
  selector: 'app-distinta-articolo',
  imports: [FormsModule, RouterLink, IonBadge, IonButton, IonText, CampoRicercaComponent],
  template: `
    <h2>Distinta base</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-distinta">{{ errore() }}</p></ion-text
      >
    }

    <p class="versioni">
      @for (v of versioni(); track v.id) {
        <ion-button
          size="small"
          [fill]="v.id === distinta()?.id ? 'solid' : 'outline'"
          [attr.aria-pressed]="v.id === distinta()?.id"
          (click)="apri(v.id)"
          data-testid="versione"
          >v{{ v.versione }} · {{ v.stato }}</ion-button
        >
      }
      @if (caricata() && !versioni().length) {
        <ion-button fill="outline" [disabled]="inCorso()" (click)="nuova()" data-testid="distinta-nuova"
          >Crea distinta</ion-button
        >
      }
    </p>

    @if (distinta(); as d) {
      <p>
        <ion-badge
          [color]="d.stato === 'Attiva' ? 'success' : d.stato === 'Bozza' ? 'warning' : 'medium'"
          data-testid="distinta-stato"
          >Versione {{ d.versione }}: {{ d.stato }}</ion-badge
        >
        @if (d.attivataIl) {
          <span> attivata il {{ dataOra(d.attivataIl) }}</span>
        }
        @if (d.stato !== 'Bozza') {
          <span> · sola lettura</span>
        }
      </p>

      <h3>Materiali</h3>
      @if (d.righe.length) {
        <table>
          <thead>
            <tr>
              <th>Articolo</th>
              <th>Quantità</th>
              <th>Unità</th>
              <th>Scarto %</th>
              <th>Note</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            @for (r of d.righe; track r; let i = $index) {
              <tr data-testid="riga-distinta">
                <td>
                  <a [routerLink]="['/gestione/articoli', r.articoloId]">{{ r.codice }}</a>
                  {{ r.descrizione }}
                </td>
                <td>
                  <input
                    class="numero"
                    type="number"
                    min="0.001"
                    step="0.001"
                    inputmode="decimal"
                    [attr.aria-label]="'Quantità di ' + r.codice"
                    [id]="'quantita-' + i"
                    [disabled]="!modificabile()"
                    [(ngModel)]="r.quantita"
                    (ngModelChange)="modificata.set(true)"
                    (keydown.enter)="allaRicerca()"
                  />
                </td>
                <td>{{ r.unita }}</td>
                <td>
                  <input
                    class="numero"
                    type="number"
                    min="0"
                    max="100"
                    step="0.01"
                    inputmode="decimal"
                    [attr.aria-label]="'Scarto di ' + r.codice"
                    [disabled]="!modificabile()"
                    [(ngModel)]="r.scartoPercento"
                    (ngModelChange)="modificata.set(true)"
                    (keydown.enter)="allaRicerca()"
                  />
                </td>
                <td>
                  <input
                    maxlength="200"
                    [attr.aria-label]="'Note di ' + r.codice"
                    [disabled]="!modificabile()"
                    [(ngModel)]="r.note"
                    (ngModelChange)="modificata.set(true)"
                    (keydown.enter)="allaRicerca()"
                  />
                </td>
                <td class="azioni">
                  @if (modificabile()) {
                    <button type="button" [disabled]="i === 0" (click)="sposta(d.righe, i, -1)" aria-label="Su">
                      ↑
                    </button>
                    <button
                      type="button"
                      [disabled]="i === d.righe.length - 1"
                      (click)="sposta(d.righe, i, 1)"
                      aria-label="Giù"
                    >
                      ↓
                    </button>
                    <button type="button" (click)="togli(d.righe, i)" [attr.aria-label]="'Togli ' + r.codice">✕</button>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      } @else {
        <p>Nessun materiale.</p>
      }
      @if (modificabile()) {
        @for (n of [ricerca()]; track n) {
          <app-campo-ricerca
            etichetta="Aggiungi materiale"
            [cerca]="cerca"
            (scelta)="aggiungi($event)"
            data-testid="campo-materiale"
          />
        }
      }

      <h3>Fasi di lavoro</h3>
      @if (d.fasi.length) {
        <table>
          <thead>
            <tr>
              <th>Lavorazione</th>
              <th>Minuti</th>
              <th>Descrizione</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            @for (f of d.fasi; track f; let i = $index) {
              <tr data-testid="fase-distinta">
                <td>
                  <select
                    aria-label="Lavorazione"
                    [id]="'lavorazione-' + i"
                    [disabled]="!modificabile()"
                    [(ngModel)]="f.tipoLavorazioneId"
                    (ngModelChange)="modificata.set(true)"
                  >
                    @for (t of lavorazioni(); track t.id) {
                      @if (t.attivo || t.id === f.tipoLavorazioneId) {
                        <option [ngValue]="t.id">{{ t.nome }}</option>
                      }
                    }
                  </select>
                </td>
                <td>
                  <input
                    class="numero"
                    type="number"
                    min="1"
                    step="1"
                    inputmode="numeric"
                    aria-label="Minuti"
                    [disabled]="!modificabile()"
                    [(ngModel)]="f.minuti"
                    (ngModelChange)="modificata.set(true)"
                    (keydown.enter)="aggiungiFase()"
                  />
                </td>
                <td>
                  <input
                    maxlength="200"
                    aria-label="Descrizione della fase"
                    [disabled]="!modificabile()"
                    [(ngModel)]="f.descrizione"
                    (ngModelChange)="modificata.set(true)"
                    (keydown.enter)="aggiungiFase()"
                  />
                </td>
                <td class="azioni">
                  @if (modificabile()) {
                    <button type="button" [disabled]="i === 0" (click)="sposta(d.fasi, i, -1)" aria-label="Su">
                      ↑
                    </button>
                    <button
                      type="button"
                      [disabled]="i === d.fasi.length - 1"
                      (click)="sposta(d.fasi, i, 1)"
                      aria-label="Giù"
                    >
                      ↓
                    </button>
                    <button type="button" (click)="togli(d.fasi, i)" aria-label="Togli la fase">✕</button>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      } @else {
        <p>Nessuna fase.</p>
      }
      @if (modificabile()) {
        <ion-button fill="outline" size="small" (click)="aggiungiFase()" data-testid="fase-nuova"
          >Aggiungi fase</ion-button
        >
        <p>
          <label for="note-distinta">Note della distinta</label>
          <textarea
            id="note-distinta"
            maxlength="2000"
            rows="2"
            [(ngModel)]="d.note"
            (ngModelChange)="modificata.set(true)"
          ></textarea>
        </p>
      } @else if (d.note) {
        <p>{{ d.note }}</p>
      }

      @if (modificabile()) {
        <ion-button [disabled]="inCorso()" (click)="salva()" data-testid="distinta-salva">Salva bozza</ion-button>
        <ion-button color="success" [disabled]="inCorso()" (click)="attiva()" data-testid="distinta-attiva"
          >Attiva</ion-button
        >
        <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()">Elimina bozza</ion-button>
      } @else if (!haBozza()) {
        <ion-button fill="outline" [disabled]="inCorso()" (click)="nuova(d.id)" data-testid="distinta-copia"
          >Nuova versione da questa</ion-button
        >
      }

      @if (calcolo(); as c) {
        <section data-testid="riepilogo">
          <h3>Riepilogo</h3>
          @if (modificata()) {
            <p><em>Salva la bozza per aggiornare il riepilogo.</em></p>
          }
          <dl>
            <dt>Costo{{ c.senzaCosto.length ? ' (parziale)' : '' }}</dt>
            <dd data-testid="costo">{{ euro(c.costo) }}</dd>
            <dt>Prezzo suggerito</dt>
            <dd data-testid="prezzo-suggerito">{{ euro(c.prezzoSuggerito) }}</dd>
            <dt>Ore</dt>
            <dd>{{ durata(c.minuti) }}</dd>
            <dt>Peso{{ c.senzaPeso.length ? ' (parziale)' : '' }}</dt>
            <dd>{{ c.pesoKg.toLocaleString('it-IT') }} kg</dd>
          </dl>
          @if (c.senzaCosto.length) {
            <p data-testid="senza-costo">
              Senza costo:
              @for (x of c.senzaCosto; track x.articoloId) {
                <a [routerLink]="['/gestione/articoli', x.articoloId]">{{ x.codice }} {{ x.descrizione }}</a
                >{{ $last ? '' : ', ' }}
              }
            </p>
          }
          @if (c.senzaPeso.length) {
            <p>
              Senza peso:
              @for (x of c.senzaPeso; track x.articoloId) {
                <a [routerLink]="['/gestione/articoli', x.articoloId]">{{ x.codice }} {{ x.descrizione }}</a
                >{{ $last ? '' : ', ' }}
              }
            </p>
          }
          @if (c.differenza !== 0) {
            <p data-testid="differenza-listino">
              Il prezzo base ({{ euro(c.prezzoListino) }}) è {{ euro(abs(c.differenza)) }}
              {{ c.differenza > 0 ? 'sotto' : 'sopra' }} il prezzo suggerito.
              <ion-button fill="outline" size="small" (click)="proponiListino(c)" data-testid="aggiorna-listino"
                >Aggiorna il prezzo base</ion-button
              >
            </p>
          }
        </section>
      }
    }
  `,
  styles: `
    :host {
      display: block;
      margin-top: 24px;
    }
    table {
      width: 100%;
      border-collapse: collapse;
      margin-bottom: 8px;
    }
    th,
    td {
      text-align: left;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    input,
    select,
    textarea {
      width: 100%;
      padding: 6px;
      font: inherit;
      border-radius: 6px;
      border: 1px solid var(--ion-border-color, #bbb);
      background: var(--ion-background-color, #fff);
      color: var(--ion-text-color, #000);
    }
    .numero {
      width: 7em;
      text-align: right;
    }
    .azioni {
      white-space: nowrap;
    }
    .azioni button {
      padding: 6px 10px;
      font: inherit;
    }
    dl {
      display: grid;
      grid-template-columns: max-content max-content;
      gap: 4px 24px;
    }
    dd {
      margin: 0;
      text-align: right;
      font-weight: 600;
    }
  `,
})
export class DistintaArticoloComponent extends Scheda implements OnInit, OnChanges {
  private readonly api = inject(DistinteService);
  private readonly elemento = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly articoloId = input.required<number>();
  /** Listino attuale dell'assieme: quando cambia si ricalcola la differenza. */
  readonly listino = input.required<number>();
  /** L'utente ha accettato di portare il listino al prezzo suggerito. */
  readonly nuovoListino = output<number>();

  readonly versioni = signal<VersioneDistinta[]>([]);
  readonly distinta = signal<Distinta | null>(null);
  readonly calcolo = signal<CalcoloDistinta | null>(null);
  readonly lavorazioni = signal<TipoLavorazione[]>([]);
  readonly caricata = signal(false);
  readonly modificata = signal(false);
  /** Cambia a ogni materiale aggiunto, per ripartire con il campo di ricerca vuoto. */
  readonly ricerca = signal(0);

  readonly modificabile = computed(() => this.distinta()?.stato === 'Bozza');
  readonly haBozza = computed(() => this.versioni().some((v) => v.stato === 'Bozza'));

  readonly euro = euro;
  readonly dataOra = dataOraIt;
  readonly abs = Math.abs;

  private readonly trovati = new Map<number, Articolo>();

  readonly cerca = async (q: string): Promise<Voce[]> => {
    const articoli = (await this.api.cercaArticoli(q)).filter((a) => a.id !== this.articoloId());
    for (const a of articoli) this.trovati.set(a.id, a);
    return articoli.map((a) => ({ id: a.id, etichetta: `${a.codice} · ${a.descrizione}` }));
  };

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => {
      const [versioni, lavorazioni] = await Promise.all([this.api.versioni(this.articoloId()), this.api.lavorazioni()]);
      this.versioni.set(versioni);
      this.lavorazioni.set(lavorazioni);
      this.caricata.set(true);
      // Si apre la bozza se c'è, altrimenti la versione attiva.
      const prima =
        versioni.find((v) => v.stato === 'Bozza') ?? versioni.find((v) => v.stato === 'Attiva') ?? versioni[0];
      if (prima) await this.carica(prima.id);
    });
  }

  async ngOnChanges(): Promise<void> {
    const id = this.distinta()?.id;
    if (id) await this.esegui(async () => this.calcolo.set(await this.api.calcolo(id)));
  }

  durata(minuti: number): string {
    return `${Math.floor(minuti / 60)} h ${minuti % 60} min`;
  }

  async apri(id: number): Promise<void> {
    if (id === this.distinta()?.id) return;
    if (this.modificata() && !(await this.conferma('Abbandonare le modifiche non salvate?', 'Abbandona'))) return;
    await this.esegui(() => this.carica(id));
  }

  async nuova(copiaDa: number | null = null): Promise<void> {
    await this.esegui(async () => {
      const d = await this.api.crea(this.articoloId(), copiaDa);
      this.versioni.set(await this.api.versioni(this.articoloId()));
      await this.mostra(d);
    });
  }

  aggiungi(voce: Voce | null): void {
    const a = voce && this.trovati.get(voce.id);
    const d = this.distinta();
    if (!a || !d) return;
    d.righe.push({
      articoloId: a.id,
      codice: a.codice,
      descrizione: a.descrizione,
      unita: a.unita,
      quantita: 1,
      scartoPercento: 0,
      note: null,
    } satisfies RigaDistinta);
    this.modificata.set(true);
    this.ricerca.update((n) => n + 1);
    this.focalizza(`#quantita-${d.righe.length - 1}`);
  }

  aggiungiFase(): void {
    const d = this.distinta();
    const prima = this.lavorazioni().find((t) => t.attivo);
    if (!d || !prima || !this.modificabile()) return;
    d.fasi.push({
      tipoLavorazioneId: prima.id,
      lavorazione: prima.nome,
      descrizione: null,
      minuti: null,
    } satisfies FaseDistinta);
    this.modificata.set(true);
    this.focalizza(`#lavorazione-${d.fasi.length - 1}`);
  }

  allaRicerca(): void {
    this.focalizza('app-campo-ricerca input');
  }

  sposta<T>(elenco: T[], i: number, verso: -1 | 1): void {
    [elenco[i], elenco[i + verso]] = [elenco[i + verso], elenco[i]];
    this.modificata.set(true);
  }

  togli<T>(elenco: T[], i: number): void {
    elenco.splice(i, 1);
    this.modificata.set(true);
  }

  async salva(): Promise<boolean> {
    return this.esegui(async () => {
      await this.salvaBozza();
      await this.avvisa('Bozza salvata');
    });
  }

  async attiva(): Promise<void> {
    if (!(await this.conferma('Attivare questa versione? Quella attiva sarà archiviata.', 'Attiva'))) return;
    await this.esegui(async () => {
      if (this.modificata()) await this.salvaBozza();
      const d = await this.api.attiva(this.distinta()!.id);
      this.versioni.set(await this.api.versioni(this.articoloId()));
      await this.mostra(d);
      await this.avvisa('Distinta attivata');
    });
  }

  async elimina(): Promise<void> {
    const d = this.distinta()!;
    if (!(await this.conferma(`Eliminare la bozza della versione ${d.versione}?`))) return;
    await this.esegui(async () => {
      await this.api.elimina(d.id);
      this.distinta.set(null);
      this.calcolo.set(null);
      this.modificata.set(false);
      const versioni = await this.api.versioni(this.articoloId());
      this.versioni.set(versioni);
      if (versioni.length) await this.carica(versioni[0].id);
    });
  }

  async proponiListino(c: CalcoloDistinta): Promise<void> {
    if (await this.conferma(`Portare il prezzo base a ${euro(c.prezzoSuggerito)}?`, 'Aggiorna'))
      this.nuovoListino.emit(c.prezzoSuggerito);
  }

  private async salvaBozza(): Promise<void> {
    const d = this.distinta()!;
    await this.mostra(
      await this.api.salva({
        ...d,
        righe: d.righe.map((r) => ({
          ...r,
          quantita: numero(r.quantita),
          scartoPercento: numero(r.scartoPercento),
        })),
        fasi: d.fasi.map((f) => ({ ...f, minuti: numero(f.minuti) })),
      }),
    );
  }

  private async carica(id: number): Promise<void> {
    await this.mostra(await this.api.distinta(id));
  }

  private async mostra(d: Distinta): Promise<void> {
    this.distinta.set(d);
    this.modificata.set(false);
    this.calcolo.set(null);
    this.calcolo.set(await this.api.calcolo(d.id));
  }

  private focalizza(selettore: string): void {
    afterNextRender(() => this.elemento.nativeElement.querySelector<HTMLElement>(selettore)?.focus(), {
      injector: this.injector,
    });
  }
}
