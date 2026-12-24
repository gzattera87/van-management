import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AlertController, IonBadge, IonButton, IonContent, IonText, ToastController } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { euro, numero, oggiIso } from '../../core/formati';
import {
  StipendiService,
  type Compenso,
  type CompensoInviato,
  type StipendiMese,
  type TipoCompenso,
} from '../../core/stipendi.service';

const MESI = [
  'gennaio',
  'febbraio',
  'marzo',
  'aprile',
  'maggio',
  'giugno',
  'luglio',
  'agosto',
  'settembre',
  'ottobre',
  'novembre',
  'dicembre',
];
const TIPI: TipoCompenso[] = ['Ordinario', 'Tredicesima', 'Quattordicesima', 'Altro'];
const CAMPI = ['netto', 'lordo', 'costoAzienda', 'pagatoIl', 'note'] as const;
type Campo = (typeof CAMPI)[number];

interface Riga {
  dipendenteId: number;
  nome: string;
  attivo: boolean;
  salvato: Compenso | null;
  altri: TipoCompenso[];
  valori: Record<Campo, string>;
}

/**
 * Stipendi del mese (solo Amministratore): una riga per persona per il tipo di compenso scelto. Con la tastiera: Tab tra
 * i campi, Invio e frecce su e giù tra le persone, Ctrl+S salva.
 */
@Component({
  selector: 'app-stipendi',
  imports: [FormsModule, IonContent, IonButton, IonBadge, IonText],
  styles: `
    .barra {
      display: flex;
      gap: 8px;
      align-items: center;
      flex-wrap: wrap;
      margin-bottom: 8px;
    }
    select,
    input:not([type='checkbox']) {
      min-height: 36px;
      font: inherit;
    }
    .scorre {
      overflow-x: auto;
    }
    table {
      border-collapse: collapse;
      width: 100%;
    }
    th,
    td {
      padding: 4px 6px;
      border-bottom: 1px solid var(--ion-color-light-shade);
      text-align: start;
    }
    td input.importo {
      width: 7.5em;
      text-align: end;
      font-variant-numeric: tabular-nums;
    }
    td input.note {
      width: 14em;
    }
    small {
      display: block;
      color: var(--ion-color-medium);
    }
  `,
  template: `
    <ion-content class="ion-padding">
      <h1>Stipendi</h1>
      <div class="barra">
        <select
          aria-label="Mese"
          [ngModel]="mese()"
          (ngModelChange)="scegli(anno(), $event)"
          data-testid="selettore-mese"
        >
          @for (m of nomiMesi; track $index; let i = $index) {
            <option [ngValue]="i + 1">{{ m }}</option>
          }
        </select>
        <select
          aria-label="Anno"
          [ngModel]="anno()"
          (ngModelChange)="scegli($event, mese())"
          data-testid="selettore-anno"
        >
          @for (a of anni; track a) {
            <option [ngValue]="a">{{ a }}</option>
          }
        </select>
        <select
          aria-label="Tipo di compenso"
          [ngModel]="tipo()"
          (ngModelChange)="cambiaTipo($event)"
          data-testid="selettore-tipo"
        >
          @for (t of tipi; track t) {
            <option [ngValue]="t">{{ t }}</option>
          }
        </select>
      </div>

      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (righe().length) {
        <form (ngSubmit)="salva()" (keydown)="tasto($event)">
          <div class="scorre">
            <table data-testid="tabella-stipendi">
              <thead>
                <tr>
                  <th>
                    <input
                      type="checkbox"
                      aria-label="Scegli tutti i compensi da pagare"
                      [checked]="tuttiScelti()"
                      [disabled]="!daPagare().length"
                      (change)="scegliTutti($event)"
                    />
                  </th>
                  <th>Dipendente</th>
                  <th>Netto €</th>
                  <th>Lordo €</th>
                  <th>Costo azienda €</th>
                  <th>Pagato il</th>
                  <th>Note</th>
                  <th>Stato</th>
                </tr>
              </thead>
              <tbody>
                @for (r of righe(); track r.dipendenteId; let i = $index) {
                  <tr data-testid="riga-stipendio">
                    <td>
                      <input
                        type="checkbox"
                        [attr.aria-label]="'Scegli ' + r.nome"
                        [checked]="scelti().has(r.salvato?.id ?? 0)"
                        [disabled]="!pagabile(r)"
                        (change)="scegliRiga(r)"
                      />
                    </td>
                    <td>
                      {{ r.nome }}
                      @if (!r.attivo) {
                        <small>Disattivato</small>
                      }
                      @if (r.altri.length) {
                        <small>Anche: {{ r.altri.join(', ') }}</small>
                      }
                    </td>
                    @for (c of importi; track c.campo) {
                      <td>
                        <input
                          class="importo"
                          inputmode="decimal"
                          autocomplete="off"
                          [name]="c.campo + i"
                          [attr.aria-label]="c.etichetta + ' di ' + r.nome"
                          [attr.data-campo]="c.campo"
                          [attr.data-riga]="i"
                          [ngModel]="r.valori[c.campo]"
                          (ngModelChange)="scrivi(r, c.campo, $event)"
                        />
                      </td>
                    }
                    <td>
                      <input
                        type="date"
                        [name]="'pagatoIl' + i"
                        [attr.aria-label]="'Pagato il, di ' + r.nome"
                        data-campo="pagatoIl"
                        [attr.data-riga]="i"
                        [ngModel]="r.valori.pagatoIl"
                        (ngModelChange)="scrivi(r, 'pagatoIl', $event)"
                      />
                    </td>
                    <td>
                      <input
                        class="note"
                        maxlength="500"
                        [name]="'note' + i"
                        [attr.aria-label]="'Note di ' + r.nome"
                        data-campo="note"
                        [attr.data-riga]="i"
                        [ngModel]="r.valori.note"
                        (ngModelChange)="scrivi(r, 'note', $event)"
                      />
                    </td>
                    <td data-testid="stato-compenso">
                      @if (r.salvato; as s) {
                        <ion-badge [color]="s.pagatoIl ? 'success' : 'medium'">{{
                          s.pagatoIl ? 'Pagato' : 'Da pagare'
                        }}</ion-badge>
                        @if (s.incompleto) {
                          <ion-badge color="warning">Incompleto</ion-badge>
                        }
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
          <p data-testid="totali">
            Salvati: netto <strong>{{ euro(totali().netto) }}</strong> · da pagare
            <strong>{{ euro(totali().daPagare) }}</strong> · costo azienda
            <strong>{{ euro(totali().costo) }}</strong>
          </p>
          <ion-button type="submit" [disabled]="inCorso() || !modificate().length" data-testid="salva"
            >Salva</ion-button
          >
        </form>

        <div class="barra">
          <label
            >Data del pagamento
            <input type="date" [(ngModel)]="dataPagamento" data-testid="data-pagamento" />
          </label>
          <ion-button
            fill="outline"
            [disabled]="inCorso() || !scelti().size || !dataPagamento || modificate().length > 0"
            (click)="paga()"
            data-testid="segna-pagati"
          >
            Segna pagati ({{ scelti().size }})
          </ion-button>
          @if (modificate().length && scelti().size) {
            <span>Prima salva le modifiche.</span>
          }
        </div>
      }
    </ion-content>
  `,
})
export class StipendiPage implements OnInit {
  private readonly api = inject(StipendiService);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly nomiMesi = MESI;
  readonly tipi = TIPI;
  readonly importi = [
    { campo: 'netto', etichetta: 'Netto' },
    { campo: 'lordo', etichetta: 'Lordo' },
    { campo: 'costoAzienda', etichetta: 'Costo azienda' },
  ] as const;
  readonly euro = euro;

  private readonly oggi = new Date();
  readonly anni = Array.from({ length: 6 }, (_, i) => this.oggi.getFullYear() + 1 - i);
  /** Si parte dal mese scorso: è quello di cui arrivano i dati. */
  private readonly scorso = new Date(this.oggi.getFullYear(), this.oggi.getMonth() - 1, 1);
  readonly anno = signal(this.scorso.getFullYear());
  readonly mese = signal(this.scorso.getMonth() + 1);
  readonly tipo = signal<TipoCompenso>('Ordinario');

  readonly righe = signal<Riga[]>([]);
  readonly scelti = signal<ReadonlySet<number>>(new Set());
  readonly errore = signal('');
  readonly inCorso = signal(false);
  dataPagamento = oggiIso();

  private dati: StipendiMese | null = null;
  private richiesta = 0;

  readonly modificate = computed(() => this.righe().filter(modificata));
  readonly daPagare = computed(() => this.righe().filter((r) => this.pagabile(r)));
  readonly tuttiScelti = computed(
    () => this.daPagare().length > 0 && this.daPagare().every((r) => this.scelti().has(r.salvato!.id)),
  );
  readonly totali = computed(() => {
    const salvati = this.righe().flatMap((r) => (r.salvato ? [r.salvato] : []));
    const somma = (v: (c: Compenso) => number) => salvati.reduce((t, c) => t + Math.round(v(c) * 100), 0) / 100;
    return {
      netto: somma((c) => c.netto),
      daPagare: somma((c) => (c.pagatoIl ? 0 : c.netto)),
      costo: somma((c) => c.costoAzienda ?? 0),
    };
  });

  ngOnInit(): void {
    void this.carica();
  }

  async scegli(anno: number, mese: number): Promise<void> {
    if (!(await this.abbandona())) {
      // I selettori tornano al valore di prima.
      this.ripristina(this.anno, anno);
      this.ripristina(this.mese, mese);
      return;
    }
    this.anno.set(anno);
    this.mese.set(mese);
    await this.carica();
  }

  async cambiaTipo(tipo: TipoCompenso): Promise<void> {
    if (!(await this.abbandona())) {
      this.ripristina(this.tipo, tipo);
      return;
    }
    this.tipo.set(tipo);
    this.mostra();
  }

  scrivi(riga: Riga, campo: Campo, valore: string): void {
    this.righe.update((righe) =>
      righe.map((r) => (r.dipendenteId === riga.dipendenteId ? { ...r, valori: { ...r.valori, [campo]: valore } } : r)),
    );
  }

  pagabile(r: Riga): boolean {
    return !!r.salvato && !r.salvato.pagatoIl;
  }

  scegliRiga(r: Riga): void {
    const scelti = new Set(this.scelti());
    const id = r.salvato!.id;
    if (!scelti.delete(id)) scelti.add(id);
    this.scelti.set(scelti);
  }

  scegliTutti(evento: Event): void {
    const acceso = (evento.target as HTMLInputElement).checked;
    this.scelti.set(new Set(acceso ? this.daPagare().map((r) => r.salvato!.id) : []));
  }

  /** Invio e frecce passano alla stessa colonna della persona accanto; nella data le frecce cambiano il valore. */
  tasto(e: KeyboardEvent): void {
    if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') {
      e.preventDefault();
      void this.salva();
      return;
    }
    const campo = e.target as HTMLInputElement;
    const { campo: nome, riga } = campo.dataset;
    if (!nome || riga === undefined) return;
    const freccia = campo.type !== 'date' && (e.key === 'ArrowDown' || e.key === 'ArrowUp');
    if (e.key !== 'Enter' && !freccia) return;
    e.preventDefault();
    const passo = e.key === 'ArrowUp' || (e.key === 'Enter' && e.shiftKey) ? -1 : 1;
    const prossimo = (e.currentTarget as HTMLElement).querySelector<HTMLInputElement>(
      `input[data-campo="${nome}"][data-riga="${Number(riga) + passo}"]`,
    );
    prossimo?.focus();
    prossimo?.select();
  }

  async salva(): Promise<void> {
    const daInviare = this.modificate();
    if (!daInviare.length || this.inCorso()) return;
    const righe: CompensoInviato[] = [];
    for (const r of daInviare) {
      const riga = this.invio(r);
      if (!riga) {
        this.errore.set(`${r.nome}: importo non valido`);
        return;
      }
      righe.push(riga);
    }
    await this.esegui(async () => {
      try {
        this.dati = await this.api.salva(this.anno(), this.mese(), righe);
      } catch (e) {
        // L'errore del server indica la riga con un indice: lo si traduce nel nome della persona.
        const campi = (e as { error?: { errors?: Record<string, string[]> } }).error?.errors ?? {};
        const messaggi = Object.entries(campi).map(([chiave, m]) => {
          const i = /^righe\[(\d+)\]/.exec(chiave)?.[1];
          return i === undefined ? m.join(' · ') : `${daInviare[Number(i)].nome}: ${m.join(' · ')}`;
        });
        if (!messaggi.length) throw e;
        this.errore.set(messaggi.join(' — '));
        return;
      }
      this.mostra();
      await this.avvisa('Stipendi salvati');
    });
  }

  async paga(): Promise<void> {
    await this.esegui(async () => {
      await this.api.paga([...this.scelti()], this.dataPagamento);
      this.dati = await this.api.mese(this.anno(), this.mese());
      this.mostra();
      await this.avvisa('Pagamento registrato');
    });
  }

  private async carica(): Promise<void> {
    const richiesta = ++this.richiesta;
    this.errore.set('');
    this.righe.set([]);
    try {
      const dati = await this.api.mese(this.anno(), this.mese());
      if (richiesta !== this.richiesta) return;
      this.dati = dati;
      this.mostra();
    } catch (e) {
      if (richiesta === this.richiesta) this.errore.set(messaggioErroreApi(e));
    }
  }

  private mostra(): void {
    const tipo = this.tipo();
    this.scelti.set(new Set());
    this.righe.set(
      (this.dati?.righe ?? []).map((r) => {
        const salvato = r.compensi.find((c) => c.tipo === tipo) ?? null;
        return {
          dipendenteId: r.dipendenteId,
          nome: `${r.cognome} ${r.nome}`,
          attivo: r.attivo,
          salvato,
          altri: r.compensi.filter((c) => c.tipo !== tipo).map((c) => c.tipo),
          valori: valoriDi(salvato),
        };
      }),
    );
  }

  /** Null se un importo scritto non è un numero. */
  private invio(r: Riga): CompensoInviato | null {
    const { netto, lordo, costoAzienda, pagatoIl, note } = r.valori;
    if ([netto, lordo, costoAzienda].some((v) => v.trim() && numero(v.trim()) === null)) return null;
    return {
      dipendenteId: r.dipendenteId,
      tipo: this.tipo(),
      netto: numero(netto.trim()),
      lordo: numero(lordo.trim()),
      costoAzienda: numero(costoAzienda.trim()),
      pagatoIl: pagatoIl || null,
      note: note.trim() || null,
    };
  }

  private async abbandona(): Promise<boolean> {
    if (!this.modificate().length) return true;
    const a = await this.alert.create({
      header: 'Scartare le modifiche non salvate?',
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Scarta', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma' } },
      ],
    });
    await a.present();
    return (await a.onDidDismiss()).role === 'destructive';
  }

  /** Riporta un selettore al valore che il segnale ha ancora: serve un cambio perché il campo si ridisegni. */
  private ripristina<T>(valore: { (): T; set(v: T): void }, scartato: T): void {
    const attuale = valore();
    valore.set(scartato);
    setTimeout(() => valore.set(attuale));
  }

  private async esegui(azione: () => Promise<void>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string): Promise<void> {
    await (await this.toast.create({ message, duration: 2000, position: 'top' })).present();
  }
}

function valoriDi(c: Compenso | null): Record<Campo, string> {
  const testo = (v: number | null | undefined) => (v == null ? '' : v.toFixed(2).replace('.', ','));
  return {
    netto: testo(c?.netto),
    lordo: testo(c?.lordo),
    costoAzienda: testo(c?.costoAzienda),
    pagatoIl: c?.pagatoIl ?? '',
    note: c?.note ?? '',
  };
}

function modificata(r: Riga): boolean {
  const prima = valoriDi(r.salvato);
  return CAMPI.some((c) => prima[c] !== r.valori[c]);
}
