import { Component, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText } from '@ionic/angular';

import { CollaboratoriService, type RiepilogoCollaboratori } from '../../core/collaboratori.service';
import { euro, oggiIso } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import { Scheda } from '../../shared/scheda';

/** Compensi maturati dai collaboratori a confronto con le fatture ricevute. Solo Amministratore. */
@Component({
  selector: 'app-collaboratori',
  imports: [FormsModule, RouterLink, IonContent, IonButton, IonBadge, IonText],
  template: `
    <ion-content class="ion-padding">
      <h1>Collaboratori</h1>
      <p>
        Compensi maturati e fatture ricevute, IVA esclusa. È un controllo: se la fattura comprende contributi
        previdenziali (rivalsa o cassa), il fatturato supera il maturato di quell'importo.
      </p>
      <form class="periodo" (ngSubmit)="carica()">
        <label>Dal mese <input type="month" name="dal" [(ngModel)]="dal" data-testid="dal" /></label>
        <label>Al mese <input type="month" name="al" [(ngModel)]="al" data-testid="al" /></label>
        <ion-button type="submit" [disabled]="inCorso()" data-testid="mostra">Mostra</ion-button>
      </form>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (d(); as d) {
        @if (d.righe.length) {
          <div class="tabella">
            <table>
              <thead>
                <tr>
                  <th scope="col">Fornitore</th>
                  <th scope="col" class="num">A ore</th>
                  <th scope="col" class="num">A corpo e altri costi</th>
                  <th scope="col" class="num">Maturato</th>
                  <th scope="col" class="num">Fatturato</th>
                  <th scope="col" class="num">Da fatturare</th>
                </tr>
              </thead>
              <tbody>
                @for (r of d.righe; track r.soggettoId) {
                  <tr data-testid="riga-collaboratore">
                    <td>
                      <strong>{{ r.fornitore }}</strong>
                      @if (r.parziale) {
                        <ion-badge color="warning" data-testid="parziale">parziale</ion-badge>
                      }
                      @for (p of r.persone; track p.dipendenteId) {
                        <div data-testid="persona">
                          <a [routerLink]="['/gestione/dipendenti', p.dipendenteId]">{{ p.nome }}</a>:
                          {{ formato(p.minutiAOre) }} a ore
                          @if (p.minutiACorpo) {
                            · {{ formato(p.minutiACorpo) }} a corpo
                          }
                          @if (p.minutiSenzaTariffa) {
                            <ion-text color="warning">· {{ formato(p.minutiSenzaTariffa) }} senza tariffa</ion-text>
                          }
                        </div>
                      }
                      <a
                        routerLink="/gestione/fatture-fornitori"
                        [queryParams]="{ q: r.fornitore }"
                        data-testid="fatture"
                        >Fatture ricevute</a
                      >
                    </td>
                    <td class="num">{{ euro(r.aOre) }}</td>
                    <td class="num">{{ euro(r.aCorpo) }}</td>
                    <td class="num" data-testid="maturato">{{ euro(r.maturato) }}</td>
                    <td class="num">{{ euro(r.fatturato) }}</td>
                    <td class="num" data-testid="differenza">{{ euro(r.differenza) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        } @else {
          <p data-testid="nessuno">
            Nessun collaboratore. Si aggiungono da
            <a routerLink="/gestione/dipendenti">Dipendenti e collaboratori</a>.
          </p>
        }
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
    .tabella {
      overflow-x: auto;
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
      vertical-align: top;
    }
    .num {
      text-align: right;
      white-space: nowrap;
    }
  `,
})
export class CollaboratoriPage extends Scheda implements OnInit {
  private readonly api = inject(CollaboratoriService);
  readonly d = signal<RiepilogoCollaboratori | null>(null);
  readonly euro = euro;
  readonly formato = formatoMinuti;
  /** Da gennaio al mese corrente: le fatture arrivano spesso il mese dopo. */
  al = oggiIso().slice(0, 7);
  dal = `${this.al.slice(0, 4)}-01`;

  ngOnInit(): void {
    void this.carica();
  }

  async carica(): Promise<void> {
    this.d.set(null);
    await this.esegui(async () => this.d.set(await this.api.riepilogo(this.dal, this.al)));
  }
}
