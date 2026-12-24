import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText } from '@ionic/angular';

import { dataIt, euro, numero, oggiIso } from '../../core/formati';
import { MagazzinoService, type Movimento, type SchedaMagazzino } from '../../core/magazzino.service';
import { Scheda } from '../../shared/scheda';

const quantita = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 3 });

/** Scheda di magazzino di un articolo: giacenza, impegni per commessa, carico, rettifica e movimenti. */
@Component({
  selector: 'app-magazzino-articolo',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonText],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/magazzino">← Magazzino</a>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (scheda(); as s) {
        <h1 data-testid="titolo">{{ s.articolo.codice }} · {{ s.articolo.descrizione }}</h1>
        <p><a [routerLink]="['/gestione/articoli', s.articolo.articoloId]">Apri l'anagrafica</a></p>
        @if (s.articolo.giacenza < 0) {
          <ion-text color="danger"><p>Giacenza negativa: manca un carico o un inventario.</p></ion-text>
        } @else if (s.articolo.sottoScorta) {
          <ion-text color="warning"
            ><p>Sotto la scorta minima di {{ q(s.articolo.scortaMinima!) }}.</p></ion-text
          >
        }
        <dl class="numeri">
          <div>
            <dt>Giacenza</dt>
            <dd data-testid="giacenza">{{ q(s.articolo.giacenza) }} {{ s.articolo.unita }}</dd>
          </div>
          <div>
            <dt>Impegnato</dt>
            <dd data-testid="impegnato">{{ q(s.articolo.impegnato) }}</dd>
          </div>
          <div>
            <dt>Disponibile</dt>
            <dd data-testid="disponibile">{{ q(s.articolo.disponibile) }}</dd>
          </div>
          <div>
            <dt>In arrivo</dt>
            <dd data-testid="in-arrivo">
              {{ q(s.articolo.inArrivo) }}
              @if (s.articolo.consegnaPrevista) {
                <small>dal {{ data(s.articolo.consegnaPrevista) }}</small>
              }
            </dd>
          </div>
          <div>
            <dt>Costo medio</dt>
            <dd data-testid="costo-medio">
              {{ s.articolo.costoMedio === null ? '—' : euro(s.articolo.costoMedio) }}
            </dd>
          </div>
          <div>
            <dt>Valore</dt>
            <dd>{{ s.articolo.valore === null ? '—' : euro(s.articolo.valore) }}</dd>
          </div>
        </dl>

        @if (s.impegni.length) {
          <h2>Impegni</h2>
          @for (i of s.impegni; track i.commessaId) {
            <p data-testid="impegno">
              <a [routerLink]="['/gestione/commesse', i.commessaId]">{{ i.numero }}/{{ i.anno }}</a> · {{ i.titolo }}:
              previsti {{ q(i.previsto) }}, prelevati {{ q(i.prelevato) }}, impegnati {{ q(i.impegnato) }}
            </p>
          }
        }

        <h2>Carico</h2>
        <form (ngSubmit)="carica()">
          <label
            >Quantità <input name="cq" inputmode="decimal" [(ngModel)]="carico.quantita" data-testid="carico-quantita"
          /></label>
          <label
            >Costo unitario <input name="cc" inputmode="decimal" [(ngModel)]="carico.costo" data-testid="carico-costo"
          /></label>
          <label>Data <input type="date" name="cd" [(ngModel)]="carico.data" /></label>
          <label>Causale <input name="cn" maxlength="200" [(ngModel)]="carico.causale" /></label>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="carico-salva">Carica</ion-button>
        </form>

        <h2>Rettifica</h2>
        <form (ngSubmit)="rettifica()">
          <label>
            Differenza (negativa per togliere)
            <input name="rq" [(ngModel)]="rett.quantita" data-testid="rettifica-quantita" />
          </label>
          <label>Data <input type="date" name="rd" [(ngModel)]="rett.data" /></label>
          <label
            >Causale <input name="rn" maxlength="200" [(ngModel)]="rett.causale" data-testid="rettifica-causale"
          /></label>
          <ion-button type="submit" [disabled]="inCorso()" data-testid="rettifica-salva">Rettifica</ion-button>
        </form>

        <h2>Movimenti</h2>
        <div class="tabella">
          <table>
            <thead>
              <tr>
                <th scope="col">Data</th>
                <th scope="col">Tipo</th>
                <th scope="col" class="num">Quantità</th>
                <th scope="col" class="num">Costo unitario</th>
                <th scope="col">Commessa / causale</th>
                <th scope="col">Autore</th>
                <th scope="col"><span class="solo-lettori">Azioni</span></th>
              </tr>
            </thead>
            <tbody>
              @for (m of movimenti(); track m.id) {
                <tr data-testid="movimento">
                  <td>{{ data(m.data) }}</td>
                  <td>{{ m.tipo }}{{ m.stornato ? ' (stornato)' : '' }}</td>
                  <td class="num">{{ q(m.quantita) }}</td>
                  <td class="num">{{ m.costoUnitario === null ? '—' : euro(m.costoUnitario) }}</td>
                  <td>
                    @if (m.commessaId) {
                      <a [routerLink]="['/gestione/commesse', m.commessaId]"
                        >{{ m.commessaNumero }}/{{ m.commessaAnno }}</a
                      >
                    }
                    {{ m.causale }}
                  </td>
                  <td>{{ m.autore }}</td>
                  <td>
                    @if (m.tipo !== 'Storno' && !m.stornato) {
                      <ion-button
                        size="small"
                        fill="clear"
                        [disabled]="inCorso()"
                        (click)="storna(m)"
                        data-testid="storna"
                        >Storna</ion-button
                      >
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (movimenti().length < totale()) {
          <ion-button fill="clear" [disabled]="inCorso()" (click)="altri()">Mostra i precedenti</ion-button>
        }
      }
    </ion-content>
  `,
  styles: `
    .numeri {
      display: flex;
      flex-wrap: wrap;
      gap: 24px;
    }
    dt {
      color: var(--ion-color-medium);
      font-size: 0.85rem;
    }
    dd {
      margin: 0;
      font-weight: 600;
    }
    form {
      display: flex;
      flex-wrap: wrap;
      align-items: end;
      gap: 8px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .tabella {
      overflow-x: auto;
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
    .solo-lettori {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }
  `,
})
export class MagazzinoArticoloPage extends Scheda implements OnInit {
  private readonly api = inject(MagazzinoService);

  readonly id = input.required<string>();
  readonly scheda = signal<SchedaMagazzino | null>(null);
  readonly movimenti = signal<Movimento[]>([]);
  readonly totale = signal(0);
  private pagina = 1;
  carico = { quantita: '', costo: '', data: oggiIso(), causale: '' };
  rett = { quantita: '', data: oggiIso(), causale: '' };

  readonly euro = euro;
  readonly data = dataIt;

  async ngOnInit(): Promise<void> {
    await this.esegui(() => this.ricarica());
  }

  q(v: number): string {
    return quantita.format(v);
  }

  private async ricarica(): Promise<void> {
    const id = Number(this.id());
    const [scheda, movimenti] = await Promise.all([this.api.scheda(id), this.api.movimenti(id)]);
    this.pagina = 1;
    this.scheda.set(scheda);
    this.movimenti.set(movimenti.elementi);
    this.totale.set(movimenti.totale);
  }

  async altri(): Promise<void> {
    await this.esegui(async () => {
      const p = await this.api.movimenti(Number(this.id()), this.pagina + 1);
      this.pagina++;
      this.movimenti.update((m) => [...m, ...p.elementi]);
      this.totale.set(p.totale);
    });
  }

  async carica(): Promise<void> {
    const n = numero(this.carico.quantita);
    if (n === null) {
      this.errore.set('Indica la quantità');
      return;
    }
    // Un costo illeggibile non diventa "nessun costo": il movimento non si potrebbe più correggere.
    const costo = numero(this.carico.costo);
    if (this.carico.costo.trim() && costo === null) {
      this.errore.set('Costo unitario non valido: scrivi solo cifre, con la virgola per i decimali');
      return;
    }
    await this.registra(async () => {
      await this.api.carico({
        articoloId: Number(this.id()),
        quantita: n,
        costoUnitario: costo,
        data: this.carico.data || oggiIso(),
        causale: this.carico.causale,
      });
      this.carico = { quantita: '', costo: '', data: oggiIso(), causale: '' };
    }, 'Carico registrato');
  }

  async rettifica(): Promise<void> {
    const n = numero(this.rett.quantita);
    if (n === null) {
      this.errore.set('Indica la differenza');
      return;
    }
    await this.registra(async () => {
      await this.api.rettifica({
        articoloId: Number(this.id()),
        quantita: n,
        causale: this.rett.causale,
        data: this.rett.data || oggiIso(),
      });
      this.rett = { quantita: '', data: oggiIso(), causale: '' };
    }, 'Rettifica registrata');
  }

  async storna(m: Movimento): Promise<void> {
    if (!(await this.conferma(`Stornare il movimento di ${this.q(m.quantita)} ${m.unita}?`, 'Storna'))) return;
    await this.registra(async () => void (await this.api.storna(m.id)), 'Movimento stornato');
  }

  private async registra(azione: () => Promise<void>, messaggio: string): Promise<void> {
    if (this.inCorso()) return;
    const ok = await this.esegui(async () => {
      await azione();
      await this.ricarica();
    });
    if (ok) await this.avvisa(messaggio);
  }
}
