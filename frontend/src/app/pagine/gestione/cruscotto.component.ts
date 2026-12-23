import { Component, inject, signal, type OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonText } from '@ionic/angular';

import { ETICHETTA_STATO } from '../../core/commesse.service';
import { ConsuntivoService, type Cruscotto, type RifCommessa } from '../../core/consuntivo.service';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';

/** Situazione delle commesse nella pagina iniziale: nessun costo, la vede anche l'Ufficio. */
@Component({
  selector: 'app-cruscotto',
  imports: [IonText, RouterLink],
  template: `
    <section data-testid="cruscotto">
      <h2>Commesse</h2>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert">{{ errore() }}</p></ion-text
        >
      }
      @if (d(); as d) {
        <div class="indicatori">
          @for (s of d.stati; track s.stato) {
            <a routerLink="/gestione/commesse" data-testid="conteggio-stato">
              <strong>{{ s.quante }}</strong> {{ stati[s.stato] }}
            </a>
          }
          <span
            ><strong>{{ formato(d.minuti) }}</strong> lavorate su {{ formato(d.minutiPrevisti) }} previste</span
          >
          <span
            ><strong data-testid="residuo-totale">{{ euro(d.residuo) }}</strong> da fatturare</span
          >
          <span
            ><strong data-testid="fatturato-mese">{{ euro(d.fatturatoMese) }}</strong> fatturato nel mese</span
          >
        </div>

        @if (d.consegnate.length) {
          <h3>Consegnate e non fatturate</h3>
          <ul>
            @for (x of d.consegnate; track x.commessa.id) {
              <li data-testid="da-fatturare">
                <a [routerLink]="['/gestione/commesse', x.commessa.id]">{{ nome(x.commessa) }}</a>
                · <ion-text color="danger">{{ euro(x.importo) }}</ion-text>
              </li>
            }
          </ul>
        }
        @if (d.inRitardo.length) {
          <h3>In ritardo sulla consegna</h3>
          <ul>
            @for (x of d.inRitardo; track x.commessa.id) {
              <li data-testid="in-ritardo">
                <a [routerLink]="['/gestione/commesse', x.commessa.id]">{{ nome(x.commessa) }}</a>
                · prevista il {{ data(x.consegnaPrevista) }} ·
                <ion-text color="danger">{{ x.giorni === 1 ? '1 giorno' : x.giorni + ' giorni' }}</ion-text>
              </li>
            }
          </ul>
        }
        @if (d.senzaRegistrazioni.length) {
          <details>
            <summary>Consegnate senza ore o senza prelievi ({{ d.senzaRegistrazioni.length }})</summary>
            <ul>
              @for (x of d.senzaRegistrazioni; track x.commessa.id) {
                <li data-testid="senza-registrazioni">
                  <a [routerLink]="['/gestione/commesse', x.commessa.id]">{{ nome(x.commessa) }}</a>
                  ·
                  {{ x.senzaOre && x.senzaPrelievi ? 'né ore né prelievi' : x.senzaOre ? 'zero ore' : 'zero prelievi' }}
                </li>
              }
            </ul>
          </details>
        }
      }
    </section>
  `,
  styles: `
    .indicatori {
      display: flex;
      flex-wrap: wrap;
      gap: 8px 24px;
    }
  `,
})
export class CruscottoComponent implements OnInit {
  private readonly api = inject(ConsuntivoService);
  readonly d = signal<Cruscotto | null>(null);
  readonly errore = signal('');
  readonly stati = ETICHETTA_STATO;
  readonly euro = euro;
  readonly data = dataIt;
  readonly formato = formatoMinuti;

  ngOnInit(): void {
    void this.carica();
  }

  async carica(): Promise<void> {
    this.errore.set('');
    try {
      this.d.set(await this.api.cruscotto());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  nome(c: RifCommessa): string {
    return `${c.numero}/${c.anno} ${c.titolo} (${c.cliente})`;
  }
}
