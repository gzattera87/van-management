import { Component, ElementRef, Injector, afterNextRender, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText, type ViewWillEnter, type ViewWillLeave } from '@ionic/angular';

import { AcquistiService, type Ordine, type OrdineInput, type RigaOrdine } from '../../core/acquisti.service';
import { CommesseService } from '../../core/commesse.service';
import { scaricaFile } from '../../core/file';
import { dataIt, euro, numero } from '../../core/formati';
import { PreventiviService } from '../../core/preventivi.service';
import { SalvataggioAutomatico } from '../../core/salvataggio-automatico';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { Scheda } from '../../shared/scheda';

import { OrdineArriviComponent } from './ordine-arrivi.component';

interface RigaEditor {
  chiave: number;
  articoloId: number | null;
  codice: string | null;
  commessa: Voce | null;
  codiceFornitore: string;
  descrizione: string;
  unitaMisura: string;
  quantita: string;
  prezzoUnitario: string;
  scontoPercento: string;
  /** Null finché il server non l'ha calcolato. */
  importo: number | null;
}

interface Testata {
  fornitoreId: number;
  data: string;
  consegnaPrevista: string;
  note: string;
}

/** I campi percorsi da Invio, nell'ordine. */
const SEQUENZA = ['quantita', 'prezzo', 'sconto'];

let chiavi = 0;

/**
 * Ordine a un fornitore. La bozza si compila come un preventivo: l'ultima riga è sempre la ricerca, Invio passa a
 * quantità, prezzo, sconto e alla riga nuova, e si salva da sola. Dopo l'invio si registrano gli arrivi.
 */
@Component({
  selector: 'app-ordine',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText, CampoRicercaComponent, OrdineArriviComponent],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/acquisti">← Acquisti</a>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (o(); as o) {
        <div class="titolo">
          <h1 data-testid="titolo">Ordine {{ o.numero }}/{{ o.anno }}</h1>
          <span class="stato" data-testid="stato">{{ o.stato }}</span>
          @if (o.inRitardo) {
            <ion-text color="danger">In ritardo</ion-text>
          }
          @if (o.stato === 'Bozza') {
            <span class="salvataggio" role="status" data-testid="salvataggio" [attr.data-stato]="salvataggio.stato()">
              @switch (salvataggio.stato()) {
                @case ('salvato') {
                  Salvato
                }
                @case ('modificato') {
                  Modifiche da salvare
                }
                @case ('salvataggio') {
                  Salvataggio in corso…
                }
                @case ('errore') {
                  <ion-text color="danger">Non salvato: {{ salvataggio.errore() }}</ion-text>
                  <button type="button" (click)="salvataggio.subito()">Riprova</button>
                }
                @case ('conflitto') {
                  <ion-text color="danger">{{ salvataggio.errore() }}</ion-text>
                  <button type="button" (click)="ricarica()">Ricarica (le modifiche non salvate si perdono)</button>
                }
              }
            </span>
          }
        </div>
        <p>
          Fornitore: <a [routerLink]="['/gestione/soggetti', o.fornitoreId]">{{ o.fornitore }}</a>
        </p>

        <div class="azioni">
          <ion-button fill="outline" [disabled]="inCorso()" (click)="pdf()" data-testid="pdf">
            {{ o.stato === 'Bozza' ? 'Anteprima PDF' : 'Scarica PDF' }}
          </ion-button>
          @if (o.stato === 'Bozza') {
            <ion-button [disabled]="inCorso()" (click)="invia()" data-testid="invia">Segna come inviato</ion-button>
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="elimina()" data-testid="elimina"
              >Elimina</ion-button
            >
          }
          @if (o.stato === 'Inviato') {
            <ion-button fill="outline" [disabled]="inCorso()" (click)="chiudi()" data-testid="chiudi"
              >Chiudi l'ordine</ion-button
            >
          }
          @if (o.stato === 'Inviato' || o.stato === 'Chiuso') {
            <ion-button fill="clear" color="danger" [disabled]="inCorso()" (click)="annulla()" data-testid="annulla"
              >Annulla l'ordine</ion-button
            >
          }
        </div>

        @if (o.stato === 'Bozza' && testata(); as t) {
          <div class="testata">
            <label>
              Data
              <input type="date" [(ngModel)]="t.data" (ngModelChange)="modificato()" />
            </label>
            <label>
              Consegna prevista
              <input
                type="date"
                [(ngModel)]="t.consegnaPrevista"
                (ngModelChange)="modificato()"
                data-testid="consegna"
              />
            </label>
            <label class="largo">
              Note (vanno nel PDF)
              <textarea rows="2" maxlength="2000" [(ngModel)]="t.note" (ngModelChange)="modificato()"></textarea>
            </label>
          </div>

          <div class="griglia intestazione" aria-hidden="true">
            <span>Descrizione</span><span>Cod. fornitore</span><span>U.M.</span><span>Q.tà</span><span>Prezzo</span
            ><span>Sc. %</span><span>Commessa</span><span class="num">Importo</span><span></span>
          </div>
          @for (r of righe(); track r.chiave; let i = $index) {
            <div class="griglia riga" data-testid="riga-ordine">
              <div class="descrizione">
                <input
                  maxlength="200"
                  aria-label="Descrizione"
                  placeholder="Descrizione"
                  [(ngModel)]="r.descrizione"
                  (ngModelChange)="modificato()"
                  [attr.data-riga]="r.chiave"
                  data-campo="descrizione"
                />
                @if (r.codice) {
                  <small>{{ r.codice }}</small>
                }
              </div>
              <input
                aria-label="Codice del fornitore"
                maxlength="40"
                [(ngModel)]="r.codiceFornitore"
                (ngModelChange)="modificato()"
              />
              <input
                aria-label="Unità di misura"
                maxlength="15"
                [(ngModel)]="r.unitaMisura"
                (ngModelChange)="modificato()"
              />
              <input
                class="num"
                inputmode="decimal"
                aria-label="Quantità"
                [(ngModel)]="r.quantita"
                (ngModelChange)="modificato()"
                (keydown.enter)="invio($event, r, 'quantita')"
                [attr.data-riga]="r.chiave"
                data-campo="quantita"
              />
              <input
                class="num"
                inputmode="decimal"
                aria-label="Prezzo unitario"
                [(ngModel)]="r.prezzoUnitario"
                (ngModelChange)="modificato()"
                (keydown.enter)="invio($event, r, 'prezzo')"
                [attr.data-riga]="r.chiave"
                data-campo="prezzo"
              />
              <input
                class="num"
                inputmode="decimal"
                aria-label="Sconto percentuale"
                [(ngModel)]="r.scontoPercento"
                (ngModelChange)="modificato()"
                (keydown.enter)="invio($event, r, 'sconto')"
                [attr.data-riga]="r.chiave"
                data-campo="sconto"
              />
              <app-campo-ricerca
                etichetta="Commessa"
                suggerimento="Nessuna"
                [nascondiEtichetta]="true"
                [cerca]="cercaCommessa"
                [ngModel]="r.commessa"
                (scelta)="scegliCommessa(r, $event)"
              />
              <span class="num importo" data-testid="importo">{{ r.importo === null ? '' : euro(r.importo) }}</span>
              <button type="button" (click)="togli(i)" aria-label="Elimina la riga">✕</button>
            </div>
          }
          <div class="nuova">
            <!-- Ricreato a ogni riga aggiunta: il campo torna vuoto. -->
            @for (k of [righe().length]; track k) {
              <app-campo-ricerca
                etichetta="Nuova riga"
                suggerimento="Nuova riga: articolo o testo libero"
                [nascondiEtichetta]="true"
                [primaAttiva]="true"
                [cerca]="cercaArticolo"
                nuovo="+ Riga libera con questo testo"
                (scelta)="scegliArticolo($event)"
                (nuovoRichiesto)="rigaLibera($event)"
                data-testid="nuova-riga"
              />
            }
          </div>
          <p class="totale" data-testid="totale">
            Totale (IVA esclusa): <strong>{{ euro(o.totale) }}</strong>
          </p>
        } @else {
          <p>
            Data {{ giorno(o.data) }}
            @if (o.consegnaPrevista) {
              · consegna prevista {{ giorno(o.consegnaPrevista) }}
            }
          </p>
          @if (o.note) {
            <p>{{ o.note }}</p>
          }
          <div class="scorri">
            <table>
              <thead>
                <tr>
                  <th scope="col">Descrizione</th>
                  <th scope="col" class="num">Ordinato</th>
                  <th scope="col" class="num">Ricevuto</th>
                  <th scope="col" class="num">Prezzo</th>
                  <th scope="col" class="num">Sc. %</th>
                  <th scope="col" class="num">Importo</th>
                  <th scope="col">Commessa</th>
                </tr>
              </thead>
              <tbody>
                @for (r of o.righe; track r.id) {
                  <tr data-testid="riga-ordinata">
                    <td>
                      {{ r.descrizione }}
                      @if (r.codice) {
                        <small>{{ r.codice }}</small>
                      }
                    </td>
                    <td class="num">{{ r.quantita }} {{ r.unitaMisura }}</td>
                    <td class="num" data-testid="ricevuto">{{ r.ricevuto }}</td>
                    <td class="num">{{ euro(r.prezzoUnitario) }}</td>
                    <td class="num">{{ r.scontoPercento || '' }}</td>
                    <td class="num">{{ euro(r.importo) }}</td>
                    <td>
                      @if (r.commessaId) {
                        <a [routerLink]="['/gestione/commesse', r.commessaId]">{{ r.commessa }}</a>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <p class="totale" data-testid="totale">
            Totale (IVA esclusa): <strong>{{ euro(o.totale) }}</strong>
          </p>
          <app-ordine-arrivi [ordine]="o" (aggiornato)="mostra($event)" />
        }
      }
    </ion-content>
  `,
  styles: `
    .titolo {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px 16px;
    }
    .stato {
      border: 1px solid var(--ion-border-color, #bbb);
      border-radius: 12px;
      padding: 2px 10px;
    }
    .salvataggio {
      margin-inline-start: auto;
      color: var(--ion-color-medium);
    }
    .testata {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(180px, 1fr));
      gap: 8px;
      margin-block: 12px;
    }
    .testata .largo {
      grid-column: 1 / -1;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .griglia {
      display: grid;
      grid-template-columns: minmax(180px, 1fr) 100px 56px 70px 90px 56px minmax(120px, 180px) 90px 34px;
      gap: 4px;
      align-items: start;
      padding-block: 3px;
    }
    .griglia input {
      width: 100%;
      min-width: 0;
    }
    .intestazione {
      font-size: 0.75rem;
      color: var(--ion-color-medium);
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .riga {
      border-bottom: 1px solid var(--ion-border-color, #eee);
    }
    .num {
      text-align: end;
    }
    .importo {
      padding-top: 6px;
      white-space: nowrap;
    }
    .nuova {
      margin-top: 6px;
    }
    .totale {
      text-align: end;
    }
    .scorri {
      overflow-x: auto;
    }
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      text-align: start;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    th.num,
    td.num {
      text-align: end;
    }
    @media (max-width: 899.98px) {
      .intestazione {
        display: none;
      }
      .riga {
        grid-template-columns: repeat(4, minmax(0, 1fr)) 34px;
      }
      .riga .descrizione,
      .riga app-campo-ricerca {
        grid-column: 1 / -1;
      }
    }
  `,
  host: { '(window:beforeunload)': 'uscita($event)' },
})
export class OrdinePage extends Scheda implements OnInit, ViewWillEnter, ViewWillLeave {
  private readonly api = inject(AcquistiService);
  private readonly articoli = inject(PreventiviService);
  private readonly commesse = inject(CommesseService);
  private readonly router = inject(Router);
  private readonly pagina = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);

  readonly id = input.required<string>();
  readonly o = signal<Ordine | null>(null);
  readonly testata = signal<Testata | null>(null);
  readonly righe = signal<RigaEditor[]>([]);
  readonly salvataggio = new SalvataggioAutomatico(() => this.salva());

  readonly euro = euro;
  readonly giorno = dataIt;

  readonly cercaArticolo = async (q: string): Promise<Voce[]> =>
    (await this.articoli.cercaArticoli(q)).map((a) => ({ id: a.id, etichetta: `${a.codice} · ${a.descrizione}` }));

  readonly cercaCommessa = async (q: string): Promise<Voce[]> => {
    const p = await this.commesse.elenco({ q, ordina: '', pagina: 1, disattivati: false });
    return p.elementi
      .filter((c) => c.stato !== 'Annullata')
      .map((c) => ({ id: c.id, etichetta: `${c.numero}/${c.anno} · ${c.titolo}` }));
  };

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => this.mostra(await this.api.ordine(Number(this.id()))));
  }

  ionViewWillEnter(): void {
    // La pagina resta in memoria: tornandoci si rilegge, se non ci sono modifiche in sospeso.
    if (this.o() && !this.salvataggio.daSalvare) void this.ricarica();
  }

  ionViewWillLeave(): void {
    void this.salvataggio.subito();
  }

  uscita(e: Event): void {
    if (this.salvataggio.daSalvare) e.preventDefault();
  }

  async ricarica(): Promise<void> {
    await this.esegui(async () => {
      const o = await this.api.ordine(Number(this.id()));
      this.salvataggio.azzera();
      this.mostra(o);
    });
  }

  mostra(o: Ordine): void {
    this.o.set(o);
    this.testata.set({
      fornitoreId: o.fornitoreId,
      data: o.data,
      consegnaPrevista: o.consegnaPrevista ?? '',
      note: o.note ?? '',
    });
    this.righe.set(o.righe.map((r) => this.daSalvata(r)));
  }

  private daSalvata(r: RigaOrdine): RigaEditor {
    return {
      chiave: ++chiavi,
      articoloId: r.articoloId,
      codice: r.codice,
      commessa: r.commessaId ? { id: r.commessaId, etichetta: r.commessa ?? '' } : null,
      codiceFornitore: r.codiceFornitore ?? '',
      descrizione: r.descrizione,
      unitaMisura: r.unitaMisura ?? '',
      quantita: String(r.quantita),
      prezzoUnitario: String(r.prezzoUnitario),
      scontoPercento: r.scontoPercento ? String(r.scontoPercento) : '',
      importo: r.importo,
    };
  }

  // --- Salvataggio ---

  private async salva(): Promise<void> {
    const t = this.testata()!;
    // Una riga libera senza testo non si può salvare: aspetta che venga scritta.
    const inviate = this.righe().filter((r) => r.articoloId !== null || r.descrizione.trim());
    const richiesta: OrdineInput = {
      fornitoreId: t.fornitoreId,
      data: t.data || null,
      consegnaPrevista: t.consegnaPrevista || null,
      note: t.note || null,
      xmin: this.o()!.xmin,
      righe: inviate.map((r) => ({
        articoloId: r.articoloId,
        commessaId: r.commessa?.id ?? null,
        codiceFornitore: r.codiceFornitore || null,
        descrizione: r.descrizione || null,
        unitaMisura: r.unitaMisura || null,
        quantita: numero(r.quantita) ?? 0,
        prezzoUnitario: numero(r.prezzoUnitario),
        scontoPercento: numero(r.scontoPercento) ?? 0,
      })),
    };
    const salvato = await this.api.salva(this.o()!.id, richiesta);
    // I campi restano come li sta scrivendo l'utente: dal server arrivano solo gli importi.
    inviate.forEach((r, i) => (r.importo = salvato.righe[i]?.importo ?? null));
    this.righe.update((x) => [...x]);
    this.o.set(salvato);
  }

  modificato(): void {
    this.righe.update((x) => [...x]);
    this.salvataggio.modificato();
  }

  // --- Righe ---

  async scegliArticolo(v: Voce | null): Promise<void> {
    if (!v) return;
    await this.esegui(async () => {
      const p = await this.api.proposta(v.id, this.testata()!.fornitoreId);
      this.aggiungi(
        {
          articoloId: p.articoloId,
          codice: p.codice,
          codiceFornitore: p.codiceFornitore ?? '',
          descrizione: p.descrizione,
          unitaMisura: p.unita,
          prezzoUnitario: String(p.prezzo),
        },
        'quantita',
      );
    });
  }

  rigaLibera(testo: string): void {
    this.aggiungi({ descrizione: testo }, testo ? 'quantita' : 'descrizione');
  }

  private aggiungi(dati: Partial<RigaEditor>, campo: string): void {
    const riga: RigaEditor = {
      chiave: ++chiavi,
      articoloId: null,
      codice: null,
      commessa: null,
      codiceFornitore: '',
      descrizione: '',
      unitaMisura: '',
      quantita: '1',
      prezzoUnitario: '0',
      scontoPercento: '',
      importo: null,
      ...dati,
    };
    this.righe.update((x) => [...x, riga]);
    if (riga.descrizione) this.salvataggio.modificato();
    this.fuoco(`[data-riga="${riga.chiave}"][data-campo="${campo}"]`);
  }

  scegliCommessa(r: RigaEditor, v: Voce | null): void {
    r.commessa = v;
    this.modificato();
  }

  togli(indice: number): void {
    this.righe.update((x) => x.filter((_, i) => i !== indice));
    this.salvataggio.modificato();
  }

  invio(e: Event, riga: RigaEditor, campo: string): void {
    e.preventDefault();
    const prossimo = SEQUENZA[SEQUENZA.indexOf(campo) + 1];
    this.metti(prossimo ? `[data-riga="${riga.chiave}"][data-campo="${prossimo}"]` : '.nuova input');
  }

  private fuoco(selettore: string): void {
    // Il microtask: ngModel scrive il valore nel campo dopo il disegno, e la selezione deve venire dopo.
    afterNextRender(() => queueMicrotask(() => this.metti(selettore)), { injector: this.injector });
  }

  private metti(selettore: string): void {
    const campo = this.pagina.nativeElement.querySelector<HTMLInputElement>(selettore);
    campo?.focus();
    campo?.select?.();
  }

  // --- Azioni ---

  /** Salva le modifiche in sospeso: se non ci riesce, l'azione non parte. */
  private async fai(azione: () => Promise<void>): Promise<void> {
    if (!(await this.salvataggio.subito())) {
      this.errore.set('Prima vanno salvate le modifiche: controlla lo stato del salvataggio');
      return;
    }
    await this.esegui(azione);
  }

  async pdf(): Promise<void> {
    // La finestra si apre subito, finché il browser la lega al tocco: l'indirizzo firmato arriva dopo.
    const finestra = this.o()!.stato === 'Bozza' ? null : window.open('', '_blank');
    await this.fai(async () => {
      const r = await this.api.pdf(this.o()!.id);
      if ('file' in r) {
        finestra?.close();
        scaricaFile(r.file);
      } else if (finestra) finestra.location.href = r.url;
      else window.location.assign(r.url);
    });
  }

  async invia(): Promise<void> {
    if (!(await this.conferma('Dopo l’invio l’ordine non si modifica più. Procedere?', 'Invia'))) return;
    await this.fai(async () => {
      this.mostra(await this.api.invia(this.o()!.id, this.o()!.xmin));
      await this.avvisa('Ordine inviato: scarica il PDF e spediscilo al fornitore');
    });
  }

  async chiudi(): Promise<void> {
    if (!(await this.conferma('Chiudere l’ordine rinunciando a ciò che non è arrivato?', 'Chiudi'))) return;
    await this.esegui(async () => this.mostra(await this.api.chiudi(this.o()!.id)));
  }

  async annulla(): Promise<void> {
    if (!(await this.conferma('Annullare l’ordine?', 'Annulla l’ordine'))) return;
    await this.esegui(async () => this.mostra(await this.api.annulla(this.o()!.id)));
  }

  async elimina(): Promise<void> {
    if (!(await this.conferma('Eliminare questa bozza?'))) return;
    this.salvataggio.azzera();
    await this.esegui(async () => {
      await this.api.elimina(this.o()!.id);
      await this.router.navigateByUrl('/gestione/acquisti', { replaceUrl: true });
    });
  }
}
