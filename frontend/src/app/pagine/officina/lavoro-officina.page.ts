import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonText } from '@ionic/angular';

import {
  CommesseService,
  ETICHETTA_STATO,
  ETICHETTA_STATO_FASE,
  etichettaCommessa,
  type LavoroDettaglio,
  type StatoFase,
} from '../../core/commesse.service';
import { dataIt, dataOraIt } from '../../core/formati';
import { MaterialiService } from '../../core/materiali.service';
import { FotoCommessaComponent } from '../../shared/foto-commessa.component';
import { Scheda } from '../../shared/scheda';

import { MaterialiLavoroComponent } from './materiali-lavoro.component';

/** Dettaglio di un lavoro: fasi da segnare e foto. Nessun importo. */
@Component({
  selector: 'app-lavoro-officina',
  imports: [RouterLink, IonContent, IonButton, IonText, MaterialiLavoroComponent, FotoCommessaComponent],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/officina/lavori">← Lavori</a>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (lavoro(); as l) {
        <h1 data-testid="titolo">{{ l.titolo }}</h1>
        <p>{{ numero(l) }} · {{ stati[l.stato] }} · {{ l.veicolo ?? 'Veicolo da indicare' }} · {{ l.cliente }}</p>
        <p>
          @if (l.arrivoPrevisto) {
            Arrivo previsto {{ data(l.arrivoPrevisto) }}.
          }
          @if (l.consegnaPrevista) {
            Consegna prevista {{ data(l.consegnaPrevista) }}.
          }
        </p>
        @if (l.noteOfficina) {
          <p class="note" data-testid="note-officina">{{ l.noteOfficina }}</p>
        }

        <app-materiali-lavoro [commessaId]="l.id" />

        <h2>Fasi ({{ l.fasiFatte }}/{{ l.fasiTotali }})</h2>
        @for (f of l.fasi; track f.id) {
          <div class="fase" data-testid="fase" [attr.data-stato]="f.stato">
            <div>
              <strong>{{ f.descrizione }}</strong>
              @if (f.minutiPrevisti) {
                <span> · {{ ore(f.minutiPrevisti) }}</span>
              }
              <div class="piccolo">
                {{ statiFase[f.stato] }}
                @if (f.fattaIl) {
                  · {{ f.fattaDa }} il {{ dataOra(f.fattaIl) }}
                }
              </div>
            </div>
            <div class="azioni">
              @for (s of opzioni; track s) {
                <ion-button
                  size="small"
                  [fill]="f.stato === s ? 'solid' : 'outline'"
                  [disabled]="inCorso() || l.stato === 'Completata'"
                  (click)="segna(f.id, s)"
                  [attr.data-testid]="'fase-' + s"
                >
                  {{ statiFase[s] }}
                </ion-button>
              }
            </div>
          </div>
        }

        <app-foto-commessa [commessaId]="l.id" [fasi]="l.fasi" />
      }
    </ion-content>
  `,
  styles: `
    .fase {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: 8px;
      padding: 8px 0;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .piccolo {
      font-size: 0.8rem;
    }
    .note {
      background: #fff8e1;
      padding: 8px;
      border-radius: 6px;
    }
  `,
})
export class LavoroOfficinaPage extends Scheda implements OnInit {
  private readonly api = inject(CommesseService);
  private readonly copia = inject(MaterialiService);

  readonly id = input.required<string>();
  readonly lavoro = signal<LavoroDettaglio | null>(null);
  readonly opzioni: StatoFase[] = ['DaFare', 'InCorso', 'Fatta'];
  readonly stati = ETICHETTA_STATO;
  readonly statiFase = ETICHETTA_STATO_FASE;
  readonly numero = etichettaCommessa;
  readonly data = dataIt;
  readonly dataOra = dataOraIt;

  async ngOnInit(): Promise<void> {
    await this.esegui(async () => this.lavoro.set(await this.copia.lavoro(Number(this.id()))));
  }

  ore(minuti: number): string {
    const h = Math.floor(minuti / 60);
    const m = minuti % 60;
    return `${h ? h + ' h' : ''}${h && m ? ' ' : ''}${m ? m + ' min' : ''}`;
  }

  async segna(faseId: number, stato: StatoFase): Promise<void> {
    await this.esegui(async () => this.lavoro.set(await this.api.statoFase(Number(this.id()), faseId, stato)));
  }
}
