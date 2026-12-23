import { Component, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText } from '@ionic/angular';

import { ConsuntivoService, type Risultati } from '../../core/consuntivo.service';
import { dataIt, euro, oggiIso } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import { Scheda } from '../../shared/scheda';

/** Margini e scostamenti delle commesse consegnate in un periodo. Solo Amministratore. */
@Component({
  selector: 'app-risultati',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonBadge, IonText],
  template: `
    <ion-content class="ion-padding">
      <h1>Risultati</h1>
      <p>
        Contano le commesse consegnate nel periodo. Il margine di commessa non comprende i costi generali (affitto,
        utenze).
      </p>
      <form class="periodo" (ngSubmit)="carica()">
        <label>Dal <input type="date" name="dal" [(ngModel)]="dal" data-testid="dal" /></label>
        <label>Al <input type="date" name="al" [(ngModel)]="al" data-testid="al" /></label>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="mostra">Mostra</ion-button>
      </form>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (d(); as d) {
        <h2>Per commessa</h2>
        @if (d.commesse.length) {
          <table>
            <thead>
              <tr>
                <th scope="col">Commessa</th>
                <th scope="col">Consegnata</th>
                <th scope="col" class="num">Ricavo</th>
                <th scope="col" class="num">Costo</th>
                <th scope="col" class="num">Margine</th>
              </tr>
            </thead>
            <tbody>
              @for (x of d.commesse; track x.commessa.id) {
                <tr data-testid="risultato">
                  <td>
                    <a [routerLink]="['/gestione/commesse', x.commessa.id]"
                      >{{ x.commessa.numero }}/{{ x.commessa.anno }} {{ x.commessa.titolo }}</a
                    >
                    · {{ x.commessa.cliente }}
                    @if (x.provvisorio) {
                      <ion-badge color="medium">provvisorio</ion-badge>
                    }
                    @if (x.parziale) {
                      <ion-badge color="warning">parziale</ion-badge>
                    }
                  </td>
                  <td>{{ data(x.consegnatoIl) }}</td>
                  <td class="num">{{ euro(x.ricavo) }}</td>
                  <td class="num">{{ euro(x.costo) }}</td>
                  <td class="num">{{ euro(x.margine) }}</td>
                </tr>
              }
            </tbody>
          </table>

          <h2>Per tipo</h2>
          <table>
            <tbody>
              @for (t of d.tipi; track t.tipo) {
                <tr data-testid="risultato-tipo">
                  <th scope="row">
                    {{ t.tipo }} ({{ t.quante }})
                    @if (t.provvisorio) {
                      <ion-badge color="medium">provvisorio</ion-badge>
                    }
                  </th>
                  <td class="num">ricavo {{ euro(t.ricavo) }}</td>
                  <td class="num">costo {{ euro(t.costo) }}</td>
                  <td class="num">margine {{ euro(t.margine) }}</td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nessuna commessa consegnata nel periodo.</p>
        }

        @if (d.lavorazioni.length) {
          <h2>Ore per lavorazione</h2>
          <table>
            <thead>
              <tr>
                <th scope="col">Lavorazione</th>
                <th scope="col" class="num">Previste</th>
                <th scope="col" class="num">Effettive</th>
                <th scope="col" class="num">Scostamento</th>
              </tr>
            </thead>
            <tbody>
              @for (l of d.lavorazioni; track $index) {
                <tr data-testid="scostamento">
                  <td>{{ l.nome }}</td>
                  <td class="num">{{ formato(l.minutiPrevisti) }}</td>
                  <td class="num">{{ formato(l.minuti) }}</td>
                  <td class="num">{{ percentuale(l.percentuale) }}</td>
                </tr>
              }
            </tbody>
          </table>
        }

        <h2>Attività interne</h2>
        <p data-testid="attivita-interne">
          {{ formato(d.attivitaInterne.minuti) }} · costo {{ euro(d.attivitaInterne.costo) }}
          @if (d.attivitaInterne.provvisorio) {
            <ion-badge color="medium">provvisorio: ci sono mesi non chiusi</ion-badge>
          }
          @if (d.attivitaInterne.minutiSenzaCosto) {
            <ion-badge color="warning"
              >parziale: {{ formato(d.attivitaInterne.minutiSenzaCosto) }} senza costo orario</ion-badge
            >
          }
        </p>
      }
    </ion-content>
  `,
  styles: `
    .periodo {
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
    table {
      border-collapse: collapse;
      width: 100%;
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
  `,
})
export class RisultatiPage extends Scheda implements OnInit {
  private readonly api = inject(ConsuntivoService);
  readonly d = signal<Risultati | null>(null);
  readonly euro = euro;
  readonly data = dataIt;
  readonly formato = formatoMinuti;
  /** Dall'inizio dell'anno a oggi. */
  al = oggiIso();
  dal = `${this.al.slice(0, 4)}-01-01`;

  ngOnInit(): void {
    void this.carica();
  }

  async carica(): Promise<void> {
    await this.esegui(async () => this.d.set(await this.api.risultati(this.dal, this.al)));
  }

  percentuale(p: number | null): string {
    return p === null ? '—' : `${p > 0 ? '+' : ''}${p.toLocaleString('it-IT')}%`;
  }
}
