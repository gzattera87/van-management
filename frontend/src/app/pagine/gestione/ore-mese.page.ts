import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataOraIt } from '../../core/formati';
import { scaricaFile } from '../../core/file';
import { ETICHETTA_ASSENZA, ETICHETTA_INDISPONIBILE, ETICHETTA_PERIODO, formatoMinuti } from '../../core/ore.service';
import { PeriodiService, type Anomalia, type Periodo, type Prospetto } from '../../core/periodi.service';
import { Scheda } from '../../shared/scheda';

const MESI = ['gennaio', 'febbraio', 'marzo', 'aprile', 'maggio', 'giugno', 'luglio', 'agosto', 'settembre', 'ottobre', 'novembre', 'dicembre'];

/**
 * Ore e mesi (Amministratore): stato del mese, anomalie da ignorare o correggere, chiusura con il costo orario congelato
 * e prospetto per il consulente, con l'Excel. Nessun importo.
 */
@Component({
  selector: 'app-ore-mese',
  imports: [FormsModule, IonContent, IonButton, IonBadge, IonText],
  styles: `
    .selettori {
      display: flex;
      gap: 8px;
      align-items: center;
      flex-wrap: wrap;
    }
    select {
      min-height: 36px;
      font: inherit;
    }
    table {
      border-collapse: collapse;
      width: 100%;
      margin: 8px 0 16px;
    }
    th,
    td {
      padding: 4px 8px;
      border-bottom: 1px solid var(--ion-color-light-shade);
      text-align: start;
    }
    .num {
      text-align: end;
    }
    .anomalia {
      display: flex;
      gap: 8px;
      align-items: center;
      justify-content: space-between;
      padding: 4px 0;
    }
  `,
  template: `
    <ion-content class="ion-padding">
      <h1>Ore e mesi</h1>
      <div class="selettori">
        <select aria-label="Mese" [ngModel]="mese()" (ngModelChange)="scegli(anno(), $event)" data-testid="selettore-mese">
          @for (m of nomiMesi; track $index; let i = $index) {
            <option [ngValue]="i + 1">{{ m }}</option>
          }
        </select>
        <select aria-label="Anno" [ngModel]="anno()" (ngModelChange)="scegli($event, mese())" data-testid="selettore-anno">
          @for (a of anni(); track a) {
            <option [ngValue]="a">{{ a }}</option>
          }
        </select>
        @if (periodo(); as p) {
          <ion-badge [color]="p.stato === 'Chiuso' ? 'success' : p.stato === 'InVerifica' ? 'warning' : 'medium'" data-testid="stato-mese">{{
            stati[p.stato]
          }}</ion-badge>
        }
      </div>

      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      @if (periodo(); as p) {
        <p data-testid="kpi">
          {{ p.kpi.registrazioni }} registrazioni · {{ formato(p.kpi.minuti) }} · {{ p.kpi.dipendenti }} persone
          @if (p.kpi.minutiAttivitaInterne) {
            · di cui attività interne {{ formato(p.kpi.minutiAttivitaInterne) }}
          }
        </p>
        <div>
          @if (p.stato === 'Aperto') {
            <ion-button [disabled]="inCorso()" (click)="avvia()" data-testid="avvia-verifica">Avvia la verifica</ion-button>
          }
          @if (p.stato === 'InVerifica') {
            <ion-button [disabled]="inCorso()" (click)="chiudi()" data-testid="chiudi">Chiudi il mese</ion-button>
            <ion-button fill="outline" [disabled]="inCorso()" (click)="riapriModifiche()" data-testid="riapri-modifiche"
              >Riapri alle modifiche</ion-button
            >
          }
          @if (p.stato === 'Chiuso') {
            <ion-button fill="outline" [disabled]="inCorso()" (click)="riapri()" data-testid="riapri">Riapri il mese</ion-button>
            @if (p.chiusoIl) {
              <small>Chiuso il {{ dataOra(p.chiusoIl) }}</small>
            }
          }
        </div>

        @if (p.stato !== 'Chiuso') {
          <h2>Anomalie ({{ p.anomalie.length }})</h2>
          @for (a of p.anomalie; track a.chiave) {
            <div class="anomalia" data-testid="anomalia" [attr.data-tipo]="a.tipo">
              <span
                >{{ a.descrizione }}
                @if (a.bloccante) {
                  <ion-badge color="danger">Blocca la chiusura</ion-badge>
                }
              </span>
              @if (!a.bloccante) {
                <ion-button size="small" fill="outline" [disabled]="inCorso()" (click)="ignora(a)" data-testid="ignora">Ignora</ion-button>
              }
            </div>
          }
          @if (!p.anomalie.length) {
            <p data-testid="nessuna-anomalia">Nessuna anomalia.</p>
          }
        }

        @if (p.registro.length) {
          <h2>Registro</h2>
          @for (r of p.registro; track $index) {
            <div data-testid="registro">
              {{ dataOra(r.il) }} · {{ stati[r.daStato] }} → {{ stati[r.aStato] }} · {{ r.dipendente }}
              @if (r.motivo) {
                · «{{ r.motivo }}»
              }
            </div>
          }
        }
      }

      @if (prospetto(); as pr) {
        <h2>Prospetto ore{{ pr.provvisorio ? ' (provvisorio)' : '' }}</h2>
        <table data-testid="prospetto">
          <thead>
            <tr>
              <th scope="col">Dipendente</th>
              <th scope="col" class="num">Lavorate</th>
              <th scope="col">Assenze</th>
              <th scope="col" class="num">Totale</th>
            </tr>
          </thead>
          <tbody>
            @for (d of pr.dipendenti; track d.id) {
              <tr data-testid="prospetto-riga">
                <td>{{ d.nome }}</td>
                <td class="num">{{ ore(d.totali.minutiLavorati) }}</td>
                <td>{{ assenze(d.totali) }}</td>
                <td class="num">{{ ore(d.totali.minutiTotali) }}</td>
              </tr>
            }
          </tbody>
          <tfoot>
            <tr>
              <th scope="row">Tutti</th>
              <td class="num">{{ ore(pr.totali.minutiLavorati) }}</td>
              <td>{{ assenze(pr.totali) }}</td>
              <td class="num">{{ ore(pr.totali.minutiTotali) }}</td>
            </tr>
          </tfoot>
        </table>
        <ion-button fill="outline" (click)="scarica()" data-testid="scarica-excel">Scarica l'Excel per il consulente</ion-button>
        @if (pr.collaboratori.length) {
          <h2>Collaboratori</h2>
          <p>A partita IVA: non sono nei totali né nell'Excel per il consulente.</p>
          <table data-testid="prospetto-collaboratori">
            <thead>
              <tr>
                <th scope="col">Collaboratore</th>
                <th scope="col" class="num">Lavorate</th>
                <th scope="col">Indisponibilità</th>
              </tr>
            </thead>
            <tbody>
              @for (d of pr.collaboratori; track d.id) {
                <tr data-testid="collaboratore-riga">
                  <td>{{ d.nome }}</td>
                  <td class="num">{{ ore(d.totali.minutiLavorati) }}</td>
                  <td>{{ indisponibilita(d.totali) }}</td>
                </tr>
              }
            </tbody>
          </table>
        }
      }
    </ion-content>
  `,
})
export class OreMesePage extends Scheda implements OnInit {
  private readonly api = inject(PeriodiService);

  readonly nomiMesi = MESI.map((m) => m[0].toUpperCase() + m.slice(1));
  readonly stati = ETICHETTA_PERIODO;
  readonly formato = formatoMinuti;
  readonly dataOra = dataOraIt;

  private readonly oggi = new Date();
  readonly anno = signal(this.oggi.getFullYear());
  readonly mese = signal(this.oggi.getMonth() + 1);
  readonly anni = computed(() => [this.oggi.getFullYear() - 2, this.oggi.getFullYear() - 1, this.oggi.getFullYear(), this.oggi.getFullYear() + 1]);
  readonly periodo = signal<Periodo | null>(null);
  readonly prospetto = signal<Prospetto | null>(null);

  private readonly rotta = inject(ActivatedRoute);

  async ngOnInit(): Promise<void> {
    const q = this.rotta.snapshot.queryParamMap;
    const anno = Number(q.get('anno'));
    const mese = Number(q.get('mese'));
    if (anno && mese >= 1 && mese <= 12) {
      this.anno.set(anno);
      this.mese.set(mese);
    }
    await this.carica();
  }

  async scegli(anno: number, mese: number): Promise<void> {
    this.anno.set(anno);
    this.mese.set(mese);
    await this.carica();
  }

  /** Ore in centesimi d'ora, come nell'Excel: 90 minuti → "1,50". */
  ore(minuti: number): string {
    return (Math.round((minuti / 60) * 100) / 100).toLocaleString('it-IT', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  assenze(t: Prospetto['totali']): string {
    return t.assenze
      .filter((a) => a.minuti)
      .map((a) => `${ETICHETTA_ASSENZA[a.tipo]} ${this.ore(a.minuti)}`)
      .join(' · ');
  }

  indisponibilita(t: Prospetto['totali']): string {
    const minuti = t.assenze.reduce((s, a) => s + a.minuti, 0);
    return minuti ? `${ETICHETTA_INDISPONIBILE} ${this.ore(minuti)}` : '';
  }

  avvia = () => this.transizione(() => this.api.avviaVerifica(this.anno(), this.mese()));
  riapriModifiche = () => this.transizione(() => this.api.riapriModifiche(this.anno(), this.mese()));

  async riapri(): Promise<void> {
    const motivo = await this.chiediMotivo();
    if (motivo) await this.transizione(() => this.api.riapri(this.anno(), this.mese(), motivo));
  }

  async ignora(a: Anomalia): Promise<void> {
    await this.transizione(() => this.api.ignora(this.anno(), this.mese(), a.chiave));
  }

  /** Le anomalie non bloccanti si confermano una volta sola; quelle bloccanti vanno risolte. */
  async chiudi(): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.api.chiudi(this.anno(), this.mese(), false);
      await this.avvisa('Mese chiuso');
    } catch (e) {
      const da = e instanceof HttpErrorResponse ? (e.error as { anomalie?: Anomalia[] } | null)?.anomalie : undefined;
      if (da?.length && !da.some((a) => a.bloccante)) {
        this.inCorso.set(false);
        if (await this.conferma(`Chiudere il mese con ${da.length} anomalie non ignorate?`, 'Chiudi comunque')) {
          this.inCorso.set(true);
          try {
            await this.api.chiudi(this.anno(), this.mese(), true);
            await this.avvisa('Mese chiuso');
          } catch (e2) {
            this.errore.set(messaggioErroreApi(e2));
          }
        }
      } else {
        this.errore.set(messaggioErroreApi(e));
      }
    } finally {
      this.inCorso.set(false);
    }
    await this.carica();
  }

  async scarica(): Promise<void> {
    await this.esegui(async () => scaricaFile(await this.api.prospettoExcel(this.anno(), this.mese())));
  }

  private async transizione(azione: () => Promise<unknown>): Promise<void> {
    await this.esegui(async () => void (await azione()));
    await this.carica();
  }

  private async carica(): Promise<void> {
    await this.esegui(async () => {
      const [periodo, prospetto] = await Promise.all([
        this.api.periodo(this.anno(), this.mese()),
        this.api.prospetto(this.anno(), this.mese()),
      ]);
      this.periodo.set(periodo);
      this.prospetto.set(prospetto);
    });
  }

  private async chiediMotivo(): Promise<string | null> {
    const a = await this.alert.create({
      header: 'Riapri il mese',
      message: 'I costi orari congelati si azzerano e si rileggono alla nuova chiusura.',
      inputs: [{ name: 'motivo', type: 'text', placeholder: 'Motivo della riapertura', attributes: { maxlength: 500, 'data-testid': 'motivo' } }],
      buttons: [
        { text: 'Annulla', role: 'cancel' },
        { text: 'Riapri', role: 'confirm', htmlAttributes: { 'data-testid': 'conferma-riapertura' } },
      ],
    });
    await a.present();
    const r = await a.onDidDismiss<{ values?: { motivo?: string } }>();
    const motivo = r.data?.values?.motivo?.trim();
    return r.role === 'confirm' && motivo ? motivo : null;
  }
}
