import { Component, computed, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AlertController, IonBadge, IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { ArticoliService } from '../../core/articoli.service';
import { messaggioErroreApi } from '../../core/errori';
import {
  ETICHETTA_STATO_FATTURA,
  ETICHETTA_TIPO_FATTURA,
  FattureService,
  problemiEmissione,
  type DatiFattura,
  type DocumentoFattura,
  type Fattura,
  type RigaRichiesta,
} from '../../core/fatture.service';
import { scaricaFile } from '../../core/file';
import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import { ListiniService } from '../../core/listini.service';
import type { AliquotaIva } from '../../core/modelli';
import { PreventiviService } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { CampoRicercaComponent, type Voce } from '../../shared/campo-ricerca/campo-ricerca.component';
import { chiediRicalcolo, SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { SceltaPagamentoComponent } from '../../shared/scelta-pagamento.component';
import { Scheda } from '../../shared/scheda';

interface RigaForm {
  articoloId: number | null;
  descrizione: string;
  unitaMisura: string;
  quantita: string;
  prezzo: string;
  sconto: string;
  aliquotaIvaId: number | null;
}

const RIGA_VUOTA = (aliquotaIvaId: number | null): RigaForm => ({
  articoloId: null,
  descrizione: '',
  unitaMisura: '',
  quantita: '1',
  prezzo: '',
  sconto: '0',
  aliquotaIvaId,
});

const base = (f: Fattura) => `${f.totale}|${f.data}|${f.condizionePagamentoId}`;

/** Scheda di una fattura: bozza modificabile (libera o da commessa) oppure documento emesso. */
@Component({
  selector: 'app-fattura',
  imports: [
    FormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonBadge,
    IonText,
    CampoRicercaComponent,
    SceltaListinoComponent,
    SceltaPagamentoComponent,
  ],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/fatture">← Fatture</a>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (problemi(); as p) {
        <ion-text color="danger">
          <div role="alert" data-testid="problemi">
            <p>Non si può emettere la fattura:</p>
            <ul>
              @for (m of p.messaggi; track m) {
                <li>{{ m }}</li>
              }
            </ul>
            @if (p.soggettoId) {
              <a [routerLink]="['/gestione/soggetti', p.soggettoId]" data-testid="vai-cliente"
                >Apri la scheda del cliente</a
              >
            }
          </div>
        </ion-text>
      }

      @if (f(); as f) {
        <div class="titolo">
          <h1 data-testid="titolo">{{ tipi[f.tipo] }} {{ f.numeroStampato ?? '(bozza)' }}</h1>
          <ion-badge data-testid="stato">{{ stati[f.stato] }}</ion-badge>
        </div>
        <p>
          <a [routerLink]="['/gestione/soggetti', f.soggettoId]">{{ f.nomeCliente }}</a>
          @if (f.commessaId) {
            ·
            <a [routerLink]="['/gestione/commesse', f.commessaId]" data-testid="vai-commessa"
              >Commessa {{ f.commessa }}</a
            >
          }
          @if (f.origine; as o) {
            · storna la <a [routerLink]="['/gestione/fatture', o.id]">fattura {{ o.numeroStampato }}</a>
          }
        </p>
        @if (f.stato === 'Scartata') {
          <ion-text color="danger"
            ><p data-testid="motivo-scarto">Scartata dal portale: {{ f.motivoScarto }}</p></ion-text
          >
        }
        @if (f.stato === 'Emessa' && f.emessaIl) {
          <p>Emessa il {{ dataIt(f.emessaIl.slice(0, 10)) }}: da caricare sul portale Fatture e Corrispettivi.</p>
        }
        @if (f.stato === 'Caricata' && f.caricataIl) {
          <p>Caricata sul portale il {{ dataIt(f.caricataIl) }}.</p>
        }
      } @else if (nuova()) {
        <h1>Nuova fattura libera</h1>
        <app-campo-ricerca
          etichetta="Cliente"
          [cerca]="cercaCliente"
          [ngModel]="cliente()"
          (scelta)="scegliCliente($event)"
          data-testid="cliente"
        />
      }

      @if (f() || nuova()) {
        <section>
          <div class="campi">
            <label class="campo">
              Data
              <input
                type="date"
                [(ngModel)]="dati.data"
                [disabled]="!modificabile() || bloccaData()"
                data-testid="data"
              />
            </label>
            <app-scelta-listino
              class="campo"
              [valore]="listinoId()"
              [disabilitato]="!listinoModificabile()"
              (cambiato)="cambiaListino($event)"
            />
            <app-scelta-pagamento
              class="campo"
              [vuoto]="nuova() ? 'Proposta automatica' : 'Nessuna'"
              [soloModalita]="f()?.tipo === 'NotaCredito'"
              [condizioneId]="dati.condizionePagamentoId"
              [modalitaId]="dati.modalitaPagamentoId"
              [disabilitato]="!modificabile()"
              (condizioneCambiata)="dati.condizionePagamentoId = $event"
              (modalitaCambiata)="dati.modalitaPagamentoId = $event"
            />
            <label class="campo largo">
              Causale
              <input maxlength="200" [(ngModel)]="causale" [disabled]="!modificabile()" data-testid="causale" />
            </label>
            <label class="campo largo">
              Note (solo nel PDF)
              <textarea
                rows="2"
                maxlength="2000"
                [(ngModel)]="note"
                [disabled]="!modificabile()"
                data-testid="note"
              ></textarea>
            </label>
            <label class="campo">
              <span>
                <input
                  type="checkbox"
                  [(ngModel)]="dati.bolloVirtuale"
                  [disabled]="!modificabile()"
                  data-testid="bollo"
                />
                Bollo virtuale (2 €)
              </span>
              @if (f()?.bolloSuggerito && !dati.bolloVirtuale) {
                <small data-testid="bollo-suggerito"
                  >Ci sono importi senza IVA oltre 77,47 €: di solito serve il bollo. Confermalo col
                  commercialista.</small
                >
              }
            </label>
          </div>
        </section>

        <h2>Righe</h2>
        @if (righeModificabili()) {
          <table>
            <thead>
              <tr>
                <th>Descrizione</th>
                <th>U.M.</th>
                <th class="num">Q.tà</th>
                <th class="num">Prezzo</th>
                <th class="num">Sc. %</th>
                <th>IVA</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (r of righe(); track $index; let i = $index) {
                <tr data-testid="riga">
                  <td>
                    <input
                      aria-label="Descrizione"
                      maxlength="1000"
                      [(ngModel)]="r.descrizione"
                      data-testid="riga-descrizione"
                    />
                  </td>
                  <td><input aria-label="Unità" maxlength="10" size="4" [(ngModel)]="r.unitaMisura" /></td>
                  <td>
                    <input
                      aria-label="Quantità"
                      inputmode="decimal"
                      size="6"
                      [(ngModel)]="r.quantita"
                      data-testid="riga-quantita"
                    />
                  </td>
                  <td>
                    <input
                      aria-label="Prezzo"
                      inputmode="decimal"
                      size="8"
                      [(ngModel)]="r.prezzo"
                      data-testid="riga-prezzo"
                    />
                  </td>
                  <td><input aria-label="Sconto" inputmode="decimal" size="4" [(ngModel)]="r.sconto" /></td>
                  <td>
                    <select aria-label="Aliquota" [(ngModel)]="r.aliquotaIvaId" data-testid="riga-aliquota">
                      @for (a of aliquote(); track a.id) {
                        <option [ngValue]="a.id">{{ a.descrizione }}</option>
                      }
                    </select>
                  </td>
                  <td>
                    <ion-button fill="clear" size="small" (click)="togliRiga(i)" data-testid="togli-riga"
                      >Togli</ion-button
                    >
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-campo-ricerca
            #campoArticolo
            etichetta="Aggiungi un articolo"
            [cerca]="cercaArticolo"
            (scelta)="campoArticolo.writeValue(null); scegliArticolo($event)"
            data-testid="campo-articolo"
          />
          <ion-button fill="outline" (click)="aggiungiRiga()" data-testid="aggiungi-riga">Aggiungi riga</ion-button>
        } @else if (f(); as f) {
          <table data-testid="righe">
            <thead>
              <tr>
                <th>Descrizione</th>
                <th class="num">Q.tà</th>
                <th class="num">Prezzo</th>
                <th class="num">Sc. %</th>
                <th class="num">IVA</th>
                <th class="num">Importo</th>
              </tr>
            </thead>
            <tbody>
              @for (r of f.righe; track r.id) {
                <tr data-testid="riga">
                  @if (r.tipo === 'Descrittiva') {
                    <td colspan="6">
                      <em>{{ r.descrizione }}</em>
                    </td>
                  } @else {
                    <td>{{ r.descrizione }}</td>
                    <td class="num">{{ r.quantita }} {{ r.unitaMisura }}</td>
                    <td class="num">{{ euro(r.prezzoUnitario) }}</td>
                    <td class="num">{{ r.scontoPercento || '' }}</td>
                    <td class="num">{{ r.percentualeIva }}%</td>
                    <td class="num">{{ euro(r.importo) }}</td>
                  }
                </tr>
              }
            </tbody>
          </table>
        }

        @if (f(); as f) {
          <h2>Totali</h2>
          <table class="totali" data-testid="totali">
            <tbody>
              @for (q of f.riepilogo; track $index) {
                <tr>
                  <td>
                    Imponibile {{ q.percentuale }}%{{ q.natura ? ' (' + q.natura + ')' : '' }}: {{ euro(q.imponibile) }}
                  </td>
                  <td class="num">IVA {{ euro(q.iva) }}</td>
                </tr>
              }
              <tr>
                <td>
                  <strong>Imponibile {{ euro(f.imponibile) }} · IVA {{ euro(f.iva) }}</strong>
                </td>
                <td class="num">
                  <strong data-testid="totale">Totale {{ euro(f.totale) }}</strong>
                </td>
              </tr>
            </tbody>
          </table>
          @if (avvisoScadenze()) {
            <ion-text color="warning"
              ><p role="alert" data-testid="scadenze-scartate">{{ avvisoScadenze() }}</p></ion-text
            >
          }
          @if (f.stato === 'Bozza' && f.scadenzeProposte.length) {
            <h2>Scadenze proposte</h2>
            @if (scadenzeAMano(); as rate) {
              @for (s of rate; track s; let i = $index) {
                <p class="rata" data-testid="rata-manuale">
                  <input type="date" aria-label="Data scadenza" [(ngModel)]="s.data" data-testid="rata-data" />
                  <input
                    inputmode="decimal"
                    aria-label="Importo"
                    size="10"
                    [(ngModel)]="s.importo"
                    data-testid="rata-importo"
                  />
                  @if (rate.length > 1) {
                    <button type="button" (click)="togliScadenza(i)">Togli</button>
                  }
                </p>
              }
              @if (scarto() !== 0) {
                <ion-text color="danger"
                  ><p data-testid="somma-errata">
                    Le scadenze non sommano al totale: differenza {{ euro(scarto()) }}.
                  </p></ion-text
                >
              }
              <ion-button fill="outline" size="small" (click)="aggiungiScadenza()">Aggiungi scadenza</ion-button>
              <ion-button fill="clear" size="small" (click)="scadenzeAMano.set(null)" data-testid="scadenze-calcolate"
                >Torna alle calcolate</ion-button
              >
            } @else {
              @for (s of f.scadenzeProposte; track $index) {
                <p data-testid="scadenza-proposta">{{ dataIt(s.data) }}: {{ euro(s.importo) }}</p>
              }
              <ion-button fill="outline" size="small" (click)="modificaScadenze()" data-testid="modifica-scadenze"
                >Modifica scadenze</ion-button
              >
            }
          }
          @if (f.scadenze.length) {
            <h2>Scadenze di incasso</h2>
            @for (s of f.scadenze; track s.id) {
              <p data-testid="scadenza">
                {{ dataIt(s.data) }}: {{ euro(s.importo) }} ·
                {{
                  s.pagato === s.importo
                    ? 'saldata'
                    : s.pagato
                      ? 'incassati ' + euro(s.pagato) + ', restano ' + euro(s.importo - s.pagato)
                      : 'da saldare'
                }}
              </p>
            }
          }
          @if (f.acconti.length) {
            <p>
              Acconti scomputati:
              @for (a of f.acconti; track a.id) {
                <a [routerLink]="['/gestione/fatture', a.id]">{{ a.numeroStampato }} del {{ dataIt(a.data) }}</a>
                {{ ' ' }}
              }
            </p>
          }
          @if (f.noteCredito.length) {
            <p data-testid="note-credito">
              Note di credito:
              @for (n of f.noteCredito; track n.id) {
                <a [routerLink]="['/gestione/fatture', n.id]"
                  >{{ n.numeroStampato ?? 'bozza' }} ({{ euro(n.totale) }})</a
                >
                {{ ' ' }}
              }
            </p>
          }
        }

        <div class="azioni">
          @if (modificabile()) {
            <ion-button (click)="salva()" [disabled]="inCorso()" data-testid="salva">Salva</ion-button>
          }
          @if (f(); as f) {
            @if (f.stato === 'Bozza') {
              <ion-button (click)="emetti()" [disabled]="inCorso()" data-testid="emetti">Emetti</ion-button>
              @if (!f.numero) {
                <ion-button fill="clear" color="danger" (click)="elimina()" [disabled]="inCorso()" data-testid="elimina"
                  >Elimina la bozza</ion-button
                >
              }
            }
            @if (f.stato !== 'Bozza') {
              <ion-button fill="outline" (click)="scarica('xml')" data-testid="scarica-xml">Scarica l'XML</ion-button>
              <ion-button fill="outline" (click)="scarica('pdf')" data-testid="scarica-pdf">Scarica il PDF</ion-button>
            }
            @if (f.stato === 'Emessa') {
              <ion-button (click)="caricata()" [disabled]="inCorso()" data-testid="caricata"
                >Segna come caricata</ion-button
              >
              <ion-button
                fill="outline"
                color="danger"
                (click)="scartata()"
                [disabled]="inCorso()"
                data-testid="scartata"
                >Segna come scartata</ion-button
              >
            }
            @if (f.stato === 'Scartata') {
              <ion-button (click)="correggi()" [disabled]="inCorso()" data-testid="correggi"
                >Correggi e riemetti</ion-button
              >
            }
            @if ((f.stato === 'Emessa' || f.stato === 'Caricata') && f.tipo !== 'NotaCredito') {
              <ion-button fill="outline" (click)="notaCredito(f.id)" [disabled]="inCorso()" data-testid="nota-credito"
                >Nota di credito totale</ion-button
              >
            }
          }
        </div>
      }
    </ion-content>
  `,
  styles: `
    .titolo {
      display: flex;
      align-items: center;
      gap: 12px;
    }
    .campi {
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
    }
    .campo {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .largo {
      flex: 1 1 320px;
    }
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
    .azioni {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      margin-top: 16px;
    }
  `,
})
export class FatturaPage extends Scheda implements OnInit, ViewWillEnter {
  private readonly api = inject(FattureService);
  private readonly apiArticoli = inject(ArticoliService);
  private readonly apiPreventivi = inject(PreventiviService);
  private readonly router = inject(Router);
  private readonly soggetti = inject(SoggettiService);
  private readonly listini = inject(ListiniService);

  /** Assente nella rotta "nuova". */
  readonly id = input<string>();
  readonly f = signal<Fattura | null>(null);
  readonly righe = signal<RigaForm[]>([]);
  readonly aliquote = signal<AliquotaIva[]>([]);
  readonly cliente = signal<Voce | null>(null);
  readonly problemi = signal<{ messaggi: string[]; soggettoId: number | null } | null>(null);
  readonly nuova = computed(() => !this.id());
  readonly modificabile = computed(() => this.nuova() || this.f()?.stato === 'Bozza');
  readonly righeModificabili = computed(() => this.nuova() || this.f()?.righeModificabili === true);
  /** Una scartata corretta mantiene numero e data. */
  readonly bloccaData = computed(() => this.f()?.numero != null);
  readonly listinoId = signal<number | null>(null);
  readonly listinoModificabile = computed(() => this.nuova() || this.f()?.listinoModificabile === true);
  /** Da mandare al prossimo salvataggio: l'utente ha chiesto i prezzi del nuovo listino. */
  private ricalcola = false;

  /** Le scadenze riscritte a mano, da mandare all'emissione; null = le calcola il server. */
  readonly scadenzeAMano = signal<{ data: string; importo: string }[] | null>(null);
  readonly avvisoScadenze = signal('');
  /** Totale, data e condizione su cui le scadenze sono state riscritte. */
  private baseScadenze = '';

  dati: DatiFattura = {
    soggettoId: null,
    data: oggiIso(),
    causale: null,
    note: null,
    condizionePagamentoId: null,
    modalitaPagamentoId: null,
    bolloVirtuale: false,
    righe: null,
    listinoId: null,
    xmin: 0,
  };
  causale = '';
  note = '';

  readonly tipi = ETICHETTA_TIPO_FATTURA;
  readonly stati = ETICHETTA_STATO_FATTURA;

  readonly dataIt = dataIt;
  readonly euro = euro;
  readonly cercaCliente = async (q: string): Promise<Voce[]> =>
    (await this.apiPreventivi.cercaClienti(q)).map((s) => ({ id: s.id, etichetta: s.nomeCompleto }));

  readonly cercaArticolo = async (q: string): Promise<Voce[]> =>
    (await this.apiPreventivi.cercaArticoli(q, this.listinoId())).map((a) => ({
      id: a.id,
      etichetta: `${a.codice} · ${a.descrizione} · ${euro(a.prezzo ?? a.prezzoListino)}`,
    }));

  async scegliArticolo(v: Voce | null): Promise<void> {
    if (!v) return;
    await this.esegui(async () => {
      const p = await this.apiPreventivi.proposta({ articoloId: v.id }, this.listinoId());
      const riga: RigaForm = {
        ...RIGA_VUOTA(p.aliquotaIvaId ?? this.predefinita()),
        articoloId: v.id,
        descrizione: p.descrizione,
        unitaMisura: p.unitaMisura,
        prezzo: String(p.prezzoUnitario),
      };
      // La riga vuota di partenza lascia il posto all'articolo.
      this.righe.update((r) => [...r.filter((x) => x.descrizione.trim() || x.prezzo.trim()), riga]);
    });
  }

  async scegliCliente(v: Voce | null): Promise<void> {
    this.cliente.set(v);
    if (!v) return;
    await this.esegui(async () => {
      await this.cambiaListino(await this.listini.proposto((await this.soggetti.soggetto(v.id)).listinoId));
    });
  }

  /** Se ci sono righe da articolo chiede se ricalcolarne i prezzi; altrimenti vale per le righe che si aggiungono. */
  async cambiaListino(listinoId: number | null): Promise<void> {
    if (listinoId === this.listinoId()) return;
    const conArticoli = this.righe().some((r) => r.articoloId !== null);
    const ricalcola = conArticoli && (await chiediRicalcolo(this.alert));
    this.listinoId.set(listinoId);
    // Vale l'ultima risposta: una richiesta rimasta da un salvataggio fallito si annulla.
    this.ricalcola = ricalcola && !this.nuova();
    if (!ricalcola) return;
    if (this.nuova()) {
      await this.esegui(async () => {
        const righe = await Promise.all(
          this.righe().map(async (r) => {
            if (r.articoloId === null) return r;
            const p = await this.apiPreventivi.proposta({ articoloId: r.articoloId }, listinoId);
            return { ...r, prezzo: String(p.prezzoUnitario) };
          }),
        );
        this.righe.set(righe);
      });
    } else {
      // Sulla bozza salvata i prezzi li riscrive il server, e la pagina li rilegge.
      await this.salva();
    }
  }

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => {
      this.aliquote.set((await this.apiArticoli.tutteLeAliquote()).filter((a) => a.attivo));
      if (this.nuova()) this.righe.set([RIGA_VUOTA(this.predefinita())]);
      else await this.carica();
    });
  }

  ionViewWillEnter(): void {
    if (this.f()) void this.esegui(() => this.carica());
  }

  private predefinita(): number | null {
    return (this.aliquote().find((a) => a.predefinita) ?? this.aliquote()[0])?.id ?? null;
  }

  private async carica(): Promise<void> {
    this.mostra(await this.api.fattura(Number(this.id())));
  }

  private mostra(f: Fattura): void {
    this.f.set(f);
    this.dati = {
      soggettoId: f.soggettoId,
      data: f.data,
      causale: f.causale,
      note: f.note,
      condizionePagamentoId: f.condizionePagamentoId,
      modalitaPagamentoId: f.modalitaPagamentoId,
      bolloVirtuale: f.bolloVirtuale,
      righe: null,
      listinoId: f.listinoId,
      xmin: f.xmin,
    };
    this.listinoId.set(f.listinoId);
    this.ricalcola = false;
    this.causale = f.causale ?? '';
    this.note = f.note ?? '';
    this.righe.set(
      f.righeModificabili
        ? f.righe.map((r) => ({
            articoloId: r.articoloId,
            descrizione: r.descrizione,
            unitaMisura: r.unitaMisura ?? '',
            quantita: String(r.quantita),
            prezzo: String(r.prezzoUnitario),
            sconto: String(r.scontoPercento),
            aliquotaIvaId: r.aliquotaIvaId,
          }))
        : [],
    );
    this.controllaScadenze(f);
  }

  private controllaScadenze(f: Fattura): void {
    if (f.stato !== 'Bozza') this.avvisoScadenze.set('');
    if (this.scadenzeAMano() === null) return;
    if (f.stato !== 'Bozza') this.scadenzeAMano.set(null);
    else if (base(f) !== this.baseScadenze) {
      this.scadenzeAMano.set(null);
      this.avvisoScadenze.set(
        'Totale, data o condizione sono cambiati: le scadenze modificate a mano sono state scartate.',
      );
    }
  }

  modificaScadenze(): void {
    const f = this.f()!;
    this.baseScadenze = base(f);
    this.avvisoScadenze.set('');
    this.scadenzeAMano.set(f.scadenzeProposte.map((s) => ({ data: s.data, importo: String(s.importo) })));
  }

  aggiungiScadenza(): void {
    const resto = Math.max(0, this.scarto());
    this.scadenzeAMano.update((r) => [...r!, { data: r!.at(-1)?.data ?? '', importo: String(resto) }]);
  }

  togliScadenza(i: number): void {
    this.scadenzeAMano.update((r) => r!.filter((_, k) => k !== i));
  }

  /** Quanto manca al totale (negativo se avanza), in centesimi interi per non sbagliare di virgola. */
  scarto(): number {
    const centesimi = (v: unknown) => Math.round((numero(v) ?? 0) * 100);
    const somma = (this.scadenzeAMano() ?? []).reduce((s, r) => s + centesimi(r.importo), 0);
    return (centesimi(this.f()!.totale) - somma) / 100;
  }

  aggiungiRiga(): void {
    this.righe.update((r) => [...r, RIGA_VUOTA(this.predefinita())]);
  }
  togliRiga(i: number): void {
    this.righe.update((r) => r.filter((_, k) => k !== i));
  }

  private richiesta(): DatiFattura {
    const righe: RigaRichiesta[] | null = this.righeModificabili()
      ? this.righe()
          .filter((r) => r.descrizione.trim() || r.prezzo.trim())
          .map((r) => ({
            tipo: 'Normale',
            articoloId: r.articoloId,
            descrizione: r.descrizione.trim(),
            unitaMisura: r.unitaMisura.trim() || null,
            quantita: numero(r.quantita),
            prezzoUnitario: numero(r.prezzo),
            scontoPercento: numero(r.sconto) ?? 0,
            aliquotaIvaId: r.aliquotaIvaId,
          }))
      : null;
    return {
      ...this.dati,
      soggettoId: this.nuova() ? (this.cliente()?.id ?? null) : this.dati.soggettoId,
      data: this.dati.data || null,
      causale: this.causale.trim() || null,
      note: this.note.trim() || null,
      righe,
      listinoId: this.listinoId(),
      ...(this.ricalcola ? { ricalcolaPrezzi: true } : {}),
    };
  }

  async salva(): Promise<void> {
    this.problemi.set(null);
    if (this.nuova()) {
      const dati = this.richiesta();
      if (!dati.soggettoId) {
        this.errore.set('Scegli il cliente');
        return;
      }
      let creata: Fattura | null = null;
      await this.esegui(async () => {
        creata = await this.api.crea(dati);
      });
      if (creata) await this.router.navigate(['/gestione/fatture', (creata as Fattura).id], { replaceUrl: true });
      return;
    }
    const ok = await this.esegui(async () => this.mostra(await this.api.salva(this.f()!.id, this.richiesta())));
    if (ok) await this.avvisa('Bozza salvata');
  }

  async emetti(): Promise<void> {
    this.problemi.set(null);
    const aMano = this.scadenzeAMano() !== null;
    // Si salva prima, così l'emissione parte dai dati a video.
    if (this.righeModificabili() || this.dati.xmin !== this.f()!.xmin || this.modificata()) {
      if (!(await this.esegui(async () => this.mostra(await this.api.salva(this.f()!.id, this.richiesta()))))) return;
    }
    // Scadenze scartate dal salvataggio: prima di emettere si guardano quelle nuove.
    const scadenze = this.scadenzeAMano();
    if (aMano && scadenze === null) return;
    if (scadenze && (this.scarto() !== 0 || scadenze.some((s) => !s.data))) {
      this.errore.set('Le scadenze devono avere una data e sommare al totale');
      return;
    }
    try {
      this.errore.set('');
      this.inCorso.set(true);
      this.mostra(
        await this.api.emetti(
          this.f()!.id,
          this.f()!.xmin,
          scadenze?.map((s) => ({ data: s.data, importo: numero(s.importo) ?? 0 })),
        ),
      );
      await this.avvisa('Fattura emessa: carica il file sul portale');
    } catch (e) {
      const p = problemiEmissione(e);
      if (p) this.problemi.set(p);
      else this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  private modificata(): boolean {
    const f = this.f()!;
    return (
      this.listinoId() !== f.listinoId ||
      (this.causale.trim() || null) !== f.causale ||
      (this.note.trim() || null) !== f.note ||
      this.dati.data !== f.data ||
      this.dati.condizionePagamentoId !== f.condizionePagamentoId ||
      this.dati.modalitaPagamentoId !== f.modalitaPagamentoId ||
      this.dati.bolloVirtuale !== f.bolloVirtuale
    );
  }

  async elimina(): Promise<void> {
    if (!(await this.conferma('Eliminare la bozza?'))) return;
    if (await this.esegui(() => this.api.elimina(this.f()!.id))) await this.router.navigate(['/gestione/fatture']);
  }

  async scarica(cosa: 'xml' | 'pdf'): Promise<void> {
    const finestra = cosa === 'pdf' ? window.open('', '_blank') : null;
    await this.esegui(async () => {
      const r: DocumentoFattura = await (cosa === 'xml' ? this.api.xml(this.f()!.id) : this.api.pdf(this.f()!.id));
      if ('file' in r) {
        finestra?.close();
        scaricaFile(r.file);
      } else if (finestra) finestra.location.href = r.url;
      else window.location.assign(r.url);
    });
  }

  async caricata(): Promise<void> {
    const ok = await this.esegui(async () => this.mostra(await this.api.caricata(this.f()!.id, oggiIso())));
    if (ok) await this.avvisa('Segnata come caricata');
  }

  async scartata(): Promise<void> {
    const a = await this.alert.create({
      header: 'Segna come scartata',
      message: 'Indica il motivo comunicato dal portale.',
      inputs: [{ name: 'motivo', type: 'text', placeholder: 'Motivo dello scarto', attributes: { maxlength: 500 } }],
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Segna', role: 'confirm', htmlAttributes: { 'data-testid': 'conferma-scarto' } },
      ],
    });
    await a.present();
    const r = await a.onDidDismiss<{ values?: { motivo?: string } }>();
    if (r.role !== 'confirm') return;
    const motivo = r.data?.values?.motivo?.trim();
    if (!motivo) {
      this.errore.set('Indica il motivo dello scarto');
      return;
    }
    await this.esegui(async () => this.mostra(await this.api.scartata(this.f()!.id, motivo)));
  }

  async correggi(): Promise<void> {
    await this.esegui(async () => this.mostra(await this.api.correggi(this.f()!.id)));
  }

  async notaCredito(id: number): Promise<void> {
    if (!(await this.conferma('Emettere una nota di credito per l’intera fattura?', 'Crea la nota'))) return;
    let nota: Fattura | null = null;
    await this.esegui(async () => {
      nota = await this.api.notaCredito(id, null);
    });
    if (nota) await this.router.navigate(['/gestione/fatture', (nota as Fattura).id]);
  }
}
