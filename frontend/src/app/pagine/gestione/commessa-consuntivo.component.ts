import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonBadge, IonButton, IonText } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { ConsuntivoService, type Consuntivo } from '../../core/consuntivo.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataOraIt, euro } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import { Scheda } from '../../shared/scheda';

/** Previsto, effettivo e differenza di una commessa, con la chiusura (Amministratore). */
@Component({
  selector: 'app-commessa-consuntivo',
  imports: [FormsModule, IonBadge, IonButton, IonText],
  template: `
    <h2>Consuntivo</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-consuntivo">{{ errore() }}</p></ion-text
      >
    }
    @if (d(); as d) {
      @if (d.chiuso) {
        <p data-testid="consuntivo-chiuso">
          <ion-badge color="success">Chiuso</ion-badge>
          {{ d.chiusoDa }} · {{ dataOra(d.chiusoIl!) }}. Ore, prelievi e costi non si modificano.
        </p>
      }
      @if (d.stima) {
        <p data-testid="consuntivo-stima">La manodopera è una stima a costi standard.</p>
      }
      <table data-testid="confronto">
        <thead>
          <tr>
            <th scope="col"></th>
            <th scope="col" class="num">Previsto</th>
            <th scope="col" class="num">Effettivo</th>
            <th scope="col" class="num">Differenza</th>
          </tr>
        </thead>
        <tbody>
          @for (r of righe(); track r.nome) {
            <tr [attr.data-testid]="'riga-' + r.id">
              <th scope="row">{{ r.nome }}</th>
              <td class="num">{{ r.previsto === null ? '—' : euro(r.previsto) }}</td>
              <td class="num">{{ euro(r.effettivo) }}</td>
              <td class="num">{{ r.previsto === null ? '—' : euro(r.effettivo - r.previsto) }}</td>
            </tr>
          }
        </tbody>
      </table>
      <p>
        Ricavo <strong data-testid="ricavo">{{ euro(d.ricavo) }}</strong> ({{ origine[d.origineRicavo] }}) · ore
        {{ formato(d.minuti) }}
        @if (d.conPreventivo) {
          su {{ formato(d.minutiPrevisti) }} previste
        }
        @if (d.minutiACorpo) {
          <span data-testid="ore-a-corpo"
            >· di cui {{ formato(d.minutiACorpo) }} a corpo, senza costo orario: il compenso è tra gli altri costi</span
          >
        }
        @if (d.residuo > 0) {
          · da fatturare {{ euro(d.residuo) }}
        }
      </p>
      <p>
        Margine di commessa <strong data-testid="margine">{{ euro(d.margine) }}</strong>
        @if (d.parziale) {
          <ion-badge color="warning" data-testid="parziale">parziale</ion-badge>
        }
        <small>Non comprende i costi generali (affitto, utenze).</small>
      </p>
      @if (d.mancanze.length) {
        <ion-text color="warning">
          <ul data-testid="mancanze">
            @for (m of d.mancanze; track $index) {
              <li>{{ m }}</li>
            }
          </ul>
        </ion-text>
      }
      @if (d.motivoRiapertura && !d.chiuso) {
        <p data-testid="motivo-riapertura">Riaperto: {{ d.motivoRiapertura }}</p>
      }

      @if (d.lavorazioni.length || d.articoli.length) {
        <details data-testid="dettaglio">
          <summary>Scostamento per lavorazione e per articolo</summary>
          @if (d.lavorazioni.length) {
            <table>
              <thead>
                <tr>
                  <th scope="col">Lavorazione</th>
                  <th scope="col" class="num">Ore previste</th>
                  <th scope="col" class="num">Ore effettive</th>
                  <th scope="col" class="num">Costo previsto</th>
                  <th scope="col" class="num">Costo effettivo</th>
                </tr>
              </thead>
              <tbody>
                @for (l of d.lavorazioni; track $index) {
                  <tr data-testid="scostamento-lavorazione">
                    <td>{{ l.nome }}</td>
                    <td class="num">{{ formato(l.minutiPrevisti) }}</td>
                    <td class="num">{{ formato(l.minuti) }}</td>
                    <td class="num">{{ euro(l.costoPrevisto) }}</td>
                    <td class="num">{{ euro(l.costo) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
          @if (d.articoli.length) {
            <table>
              <thead>
                <tr>
                  <th scope="col">Articolo</th>
                  <th scope="col" class="num">Q.tà prevista</th>
                  <th scope="col" class="num">Q.tà effettiva</th>
                  <th scope="col" class="num">Costo previsto</th>
                  <th scope="col" class="num">Costo effettivo</th>
                </tr>
              </thead>
              <tbody>
                @for (a of d.articoli; track a.articoloId) {
                  <tr data-testid="scostamento-articolo">
                    <td>{{ a.descrizione }}{{ a.aMagazzino ? '' : ' (non a magazzino: vale il previsto)' }}</td>
                    <td class="num">{{ a.quantitaPrevista }}</td>
                    <td class="num">{{ a.quantita }}</td>
                    <td class="num">{{ euro(a.costoPrevisto) }}</td>
                    <td class="num">{{ euro(a.costo) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
        </details>
      }

      @if (amministratore()) {
        @if (d.chiuso) {
          <form class="riga" (ngSubmit)="riapri()">
            <label>
              Motivo della riapertura
              <input name="motivo" maxlength="500" [(ngModel)]="motivo" data-testid="riapri-motivo" />
            </label>
            <ion-button type="submit" fill="outline" [disabled]="inCorso()" data-testid="consuntivo-riapri">
              Riapri il consuntivo
            </ion-button>
          </form>
        } @else if (stato() === 'Consegnata') {
          <ion-button (click)="chiudi()" [disabled]="inCorso()" data-testid="consuntivo-chiudi">
            Chiudi il consuntivo
          </ion-button>
        }
      }
    }
  `,
  styles: `
    table {
      border-collapse: collapse;
      width: 100%;
      max-width: 900px;
      margin: 8px 0;
    }
    th,
    td {
      padding: 4px 8px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      text-align: left;
    }
    .num {
      text-align: right;
    }
    .riga {
      display: flex;
      flex-wrap: wrap;
      align-items: end;
      gap: 12px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
  `,
})
export class CommessaConsuntivoComponent extends Scheda {
  private readonly api = inject(ConsuntivoService);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly commessaId = input.required<number>();
  readonly stato = input<string>();
  /** Cambia quando cambiano i costi esterni: i numeri si rileggono. */
  readonly versione = input(0);
  readonly chiusura = output<boolean>();

  readonly d = signal<Consuntivo | null>(null);
  readonly amministratore = this.azienda.amministratore;
  readonly euro = euro;
  readonly dataOra = dataOraIt;
  readonly formato = formatoMinuti;
  readonly origine = { Preventivo: 'da preventivo', Fatturato: 'fatturato', DaFatturare: 'da fatturare a consuntivo' };
  motivo = '';

  readonly righe = computed(() => {
    const d = this.d();
    if (!d) return [];
    const voce = (id: 'manodopera' | 'materiali' | 'altro' | 'totale', nome: string) => ({
      id,
      nome,
      previsto: d.conPreventivo ? d.previsto[id] : null,
      effettivo: d.effettivo[id],
    });
    return [
      voce('manodopera', 'Manodopera'),
      voce('materiali', 'Materiali'),
      voce('altro', 'Altri costi'),
      voce('totale', 'Totale costi'),
    ];
  });

  constructor() {
    super();
    effect(() => {
      this.stato();
      this.versione();
      this.commessaId();
      void this.ricarica();
    });
  }

  async ricarica(): Promise<void> {
    const id = this.commessaId();
    await this.esegui(async () => this.mostra(await this.api.consuntivo(id)));
  }

  private mostra(d: Consuntivo): void {
    this.d.set(d);
    this.chiusura.emit(d.chiuso);
  }

  async chiudi(conferma = false): Promise<void> {
    try {
      this.errore.set('');
      this.inCorso.set(true);
      this.mostra(await this.api.chiudi(this.commessaId(), conferma));
    } catch (e) {
      const p = daConfermare(e);
      this.inCorso.set(false);
      if (p && !conferma) {
        const elenco = p.mancanze.length ? ` Manca: ${p.mancanze.join('; ')}.` : '';
        if (await this.conferma(`${p.titolo}.${elenco}`, 'Chiudi comunque')) await this.chiudi(true);
        return;
      }
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }

  async riapri(): Promise<void> {
    if (!this.motivo.trim()) {
      this.errore.set('Indica il motivo della riapertura');
      return;
    }
    if (await this.esegui(async () => this.mostra(await this.api.riapri(this.commessaId(), this.motivo.trim())))) {
      this.motivo = '';
    }
  }
}

/** La chiusura chiede conferma quando il consuntivo è parziale o resta da fatturare. */
function daConfermare(e: unknown): { titolo: string; mancanze: string[] } | null {
  if (!(e instanceof HttpErrorResponse) || e.status !== 409) return null;
  const p = e.error as { type?: string; title?: string; mancanze?: string[] } | null;
  return p?.type === 'conferma-chiusura' ? { titolo: p.title ?? '', mancanze: p.mancanze ?? [] } : null;
}
