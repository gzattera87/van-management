import { Component, computed, inject, input, signal, viewChild, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonBadge, IonButton, IonContent, IonText, type ViewWillEnter } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import {
  CommesseService,
  documentiMancanti,
  ETICHETTA_STATO,
  etichettaCommessa,
  fasiAperte,
  type Commessa,
  type DatiCommessa,
  type StatoCommessa,
} from '../../core/commesse.service';
import { messaggioErroreApi } from '../../core/errori';
import { scaricaFile } from '../../core/file';
import { dataIt, euro, numero } from '../../core/formati';
import { VeicoliService, type Veicolo } from '../../core/veicoli.service';
import { FotoCommessaComponent } from '../../shared/foto-commessa.component';
import { SceltaListinoComponent } from '../../shared/scelta-listino.component';
import { PesoAllestimentoComponent } from '../../shared/peso-allestimento.component';
import { Scheda } from '../../shared/scheda';

import { CommessaAccontiComponent } from './commessa-acconti.component';
import { CommessaConsuntivoComponent } from './commessa-consuntivo.component';
import { CommessaCostiComponent } from './commessa-costi.component';
import { CommessaFascicoloComponent } from './commessa-fascicolo.component';
import { CommessaFasiComponent } from './commessa-fasi.component';
import { CommessaFatturazioneComponent } from './commessa-fatturazione.component';
import { CommessaMaterialiComponent } from './commessa-materiali.component';
import { CommessaOreComponent } from './commessa-ore.component';
import { CommessaVincoliComponent } from './commessa-vincoli.component';
import { StatoPagamentiComponent } from './stato-pagamenti.component';

interface Azione {
  stato: StatoCommessa;
  etichetta: string;
  testid: string;
  /** Solo l'Amministratore. */
  amministratore?: boolean;
}

const AZIONI: Record<StatoCommessa, Azione[]> = {
  DaIniziare: [
    { stato: 'InLavorazione', etichetta: 'Inizia i lavori', testid: 'inizia' },
    { stato: 'Annullata', etichetta: 'Annulla la commessa', testid: 'annulla' },
  ],
  InLavorazione: [
    { stato: 'Completata', etichetta: 'Segna come completata', testid: 'completa' },
    { stato: 'Sospesa', etichetta: 'Sospendi', testid: 'sospendi' },
    { stato: 'Annullata', etichetta: 'Annulla la commessa', testid: 'annulla' },
  ],
  Sospesa: [
    { stato: 'InLavorazione', etichetta: 'Riprendi', testid: 'riprendi' },
    { stato: 'Annullata', etichetta: 'Annulla la commessa', testid: 'annulla' },
  ],
  Completata: [
    { stato: 'Consegnata', etichetta: 'Consegna il veicolo', testid: 'consegna' },
    { stato: 'InLavorazione', etichetta: 'Riporta in lavorazione', testid: 'riporta' },
    { stato: 'Annullata', etichetta: 'Annulla la commessa', testid: 'annulla' },
  ],
  Consegnata: [{ stato: 'InLavorazione', etichetta: 'Riapri', testid: 'riapri', amministratore: true }],
  Annullata: [],
};

/** Scheda della commessa: dati, budget, fasi, costi, consuntivo, acconti, varianti e foto. */
@Component({
  selector: 'app-commessa',
  imports: [
    FormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonBadge,
    IonText,
    CommessaFasiComponent,
    CommessaVincoliComponent,
    CommessaMaterialiComponent,
    CommessaOreComponent,
    CommessaAccontiComponent,
    CommessaConsuntivoComponent,
    CommessaCostiComponent,
    CommessaFatturazioneComponent,
    StatoPagamentiComponent,
    FotoCommessaComponent,
    SceltaListinoComponent,
    CommessaFascicoloComponent,
    PesoAllestimentoComponent,
  ],
  template: `
    <ion-content class="ion-padding">
      <a routerLink="/gestione/commesse">← Commesse</a>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (c(); as c) {
        <div class="titolo">
          <h1 data-testid="titolo">{{ c.tipo }} {{ numero(c) }}</h1>
          <ion-badge data-testid="stato" [color]="c.stato === 'Annullata' ? 'medium' : 'primary'">{{
            stati[c.stato]
          }}</ion-badge>
        </div>
        <p>
          <a [routerLink]="['/gestione/soggetti', c.soggettoId]">{{ c.soggetto }}</a>
          @if (c.veicoloId) {
            · <a [routerLink]="['/gestione/veicoli', c.veicoloId]">{{ c.veicolo }}</a>
          }
          @if (c.preventivoId) {
            · preventivo <a [routerLink]="['/gestione/preventivi', c.preventivoId]">{{ c.preventivo }}</a>
          }
        </p>
        @if (c.motivoAnnullo) {
          <p>Annullata: {{ c.motivoAnnullo }}</p>
        }

        <div class="azioni">
          @for (a of azioni(); track a.testid) {
            <ion-button
              [fill]="a.stato === 'Annullata' ? 'clear' : 'solid'"
              [color]="a.stato === 'Annullata' ? 'danger' : 'primary'"
              [disabled]="inCorso()"
              (click)="vai(a)"
              [attr.data-testid]="a.testid"
            >
              {{ a.etichetta }}
            </ion-button>
          }
        </div>
        @if (annullando()) {
          <form class="pannello" (ngSubmit)="annulla()" data-testid="pannello-annulla">
            <label>
              Motivo dell'annullamento
              <input name="motivo" maxlength="500" [(ngModel)]="motivo" data-testid="motivo" />
            </label>
            <ion-button type="submit" color="danger" [disabled]="inCorso()" data-testid="annulla-conferma">
              Conferma l'annullamento
            </ion-button>
            <ion-button fill="clear" (click)="annullando.set(false)">Indietro</ion-button>
          </form>
        }

        <h2>Dati</h2>
        <form class="dati" (ngSubmit)="salvaDati()">
          <label class="largo">
            Titolo
            <input name="titolo" maxlength="200" [(ngModel)]="dati.titolo" data-testid="dati-titolo" />
          </label>
          <label>
            Veicolo
            <select name="veicolo" [(ngModel)]="dati.veicoloId" data-testid="dati-veicolo">
              <option [ngValue]="null">Da indicare</option>
              @if (c.veicoloId && !veicoli().length) {
                <option [ngValue]="c.veicoloId">{{ c.veicolo }}</option>
              }
              @for (v of veicoli(); track v.id) {
                <option [ngValue]="v.id">{{ v.marca }} {{ v.modello }} {{ v.targa ?? v.telaio }}</option>
              }
            </select>
          </label>
          <label>
            Arrivo previsto
            <input type="date" name="arrivoPrevisto" [(ngModel)]="dati.arrivoPrevisto" />
          </label>
          <label>
            Consegna prevista
            <input
              type="date"
              name="consegnaPrevista"
              [(ngModel)]="dati.consegnaPrevista"
              data-testid="dati-consegna"
            />
          </label>
          <label>
            Arrivato il
            <input type="date" name="arrivatoIl" [(ngModel)]="dati.arrivatoIl" />
          </label>
          <label>
            Km all'arrivo
            <input name="kmArrivo" inputmode="numeric" [(ngModel)]="km" />
          </label>
          <app-scelta-listino
            [valore]="dati.listinoId"
            [disabilitato]="!c.listinoModificabile"
            (cambiato)="dati.listinoId = $event"
          />
          <label class="largo">
            Note per l'officina (le vede l'Operatore)
            <textarea name="noteOfficina" rows="2" maxlength="2000" [(ngModel)]="dati.noteOfficina"></textarea>
          </label>
          <label class="largo">
            Note interne
            <textarea name="noteInterne" rows="2" maxlength="2000" [(ngModel)]="dati.noteInterne"></textarea>
          </label>
          @if (c.consegnatoIl) {
            <p class="largo">Consegnata il {{ data(c.consegnatoIl) }}.</p>
          }
          <ion-button type="submit" [disabled]="inCorso() || c.stato === 'Annullata'" data-testid="dati-salva">
            Salva i dati
          </ion-button>
        </form>

        <h2>Budget</h2>
        <p data-testid="riepilogo-budget">
          Ricavo previsto <strong>{{ euro(c.ricavoPrevisto) }}</strong> · costo preventivato
          <strong>{{ euro(c.costoPreventivato) }}</strong> · costo delle voci
          <strong data-testid="costo-budget">{{ euro(c.costoBudget) }}</strong> · margine previsto
          <strong>{{ euro(c.margine) }}</strong>
        </p>
        @if (c.costoParziale) {
          <ion-text color="warning"
            ><p data-testid="budget-parziale">
              Budget parziale: mancano i costi di {{ c.vociSenzaCosto.length }} voci ({{ senzaCosto() }}).
            </p></ion-text
          >
        }
        @if (c.voci.length) {
          <table>
            <thead>
              <tr>
                <th scope="col">Voce</th>
                <th scope="col">Tipo</th>
                <th scope="col" class="num">Quantità</th>
                <th scope="col" class="num">Minuti</th>
                <th scope="col" class="num">Costo unitario</th>
                <th scope="col" class="num">Costo</th>
              </tr>
            </thead>
            <tbody>
              @for (v of c.voci; track v.id) {
                <tr data-testid="voce-budget">
                  <td>{{ v.descrizione }}</td>
                  <td>{{ v.tipo }}</td>
                  <td class="num">{{ v.quantita }} {{ v.unitaMisura }}</td>
                  <td class="num">{{ v.minuti || '' }}</td>
                  <td class="num">{{ v.costoUnitario === null ? '—' : euro(v.costoUnitario) }}</td>
                  <td class="num">{{ v.costo === null ? '—' : euro(v.costo) }}</td>
                </tr>
              }
            </tbody>
          </table>
        } @else {
          <p>Nessuna voce di budget: un intervento senza preventivo si fattura a consuntivo.</p>
        }

        <app-commessa-materiali [commessaId]="c.id" />
        <app-peso-allestimento di="commesse" [id]="c.id" [versione]="c.xmin" />
        <app-commessa-fasi [commessa]="c" (aggiornata)="aggiorna($event)" />
        <app-commessa-vincoli [commessa]="c" (aggiornata)="aggiorna($event)" />
        <app-commessa-ore [commessaId]="c.id" />
        <app-commessa-costi [commessaId]="c.id" [bloccato]="chiuso()" (cambiati)="versione.set(versione() + 1)" />
        <app-commessa-consuntivo
          [commessaId]="c.id"
          [stato]="c.stato"
          [versione]="versione()"
          (chiusura)="chiuso.set($event)"
        />
        <app-commessa-acconti [commessa]="c" (aggiornata)="aggiorna($event)" />
        <app-commessa-fatturazione [commessaId]="c.id" [stato]="c.stato" [conPreventivo]="c.preventivoId !== null" />
        <app-stato-pagamenti [commessaId]="c.id" />

        @if (c.preventivoId) {
          <h2>Conferma d'ordine</h2>
          <div class="azioni">
            <ion-button
              fill="outline"
              [disabled]="inCorso() || c.stato === 'Annullata'"
              (click)="generaConferma()"
              data-testid="conferma-genera"
            >
              {{ c.confermaArchiviata ? 'Rigenera la conferma d’ordine' : 'Genera la conferma d’ordine' }}
            </ion-button>
            @if (c.confermaArchiviata) {
              <ion-button
                fill="outline"
                [disabled]="inCorso()"
                (click)="scaricaConferma()"
                data-testid="conferma-scarica"
              >
                Scarica il PDF
              </ion-button>
            }
          </div>
        }

        <h2>Varianti</h2>
        @for (v of c.varianti; track v.preventivoId) {
          <p data-testid="variante">
            <a [routerLink]="['/gestione/preventivi', v.preventivoId]">{{ v.numero }}/{{ v.anno }}</a>
            · {{ v.oggetto }} · {{ v.stato }} · {{ euro(v.imponibile) }}
          </p>
        }
        @if (c.stato !== 'Consegnata' && c.stato !== 'Annullata') {
          <ion-button fill="outline" [disabled]="inCorso()" (click)="nuovaVariante()" data-testid="variante-nuova">
            Nuova variante
          </ion-button>
        }

        <app-commessa-fascicolo
          [commessaId]="c.id"
          [modificabile]="c.stato !== 'Annullata'"
          (cambiato)="ricaricaPeso()"
        />

        <app-foto-commessa [commessaId]="c.id" [fasi]="c.fasi" [aggiungibile]="c.stato !== 'Annullata'" />
      }
    </ion-content>
  `,
  styles: `
    .titolo {
      display: flex;
      align-items: center;
      gap: 12px;
    }
    .azioni {
      display: flex;
      flex-wrap: wrap;
      gap: 4px;
    }
    .pannello {
      border: 1px solid var(--ion-border-color, #ddd);
      border-radius: 8px;
      padding: 12px;
      max-width: 520px;
    }
    .dati {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
      gap: 12px;
      max-width: 900px;
    }
    .dati .largo {
      grid-column: 1 / -1;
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
      text-align: left;
      padding: 4px;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .num {
      text-align: right;
    }
  `,
})
export class CommessaPage extends Scheda implements OnInit, ViewWillEnter {
  private readonly api = inject(CommesseService);
  private readonly apiVeicoli = inject(VeicoliService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly router = inject(Router);

  private readonly materiali = viewChild(CommessaMaterialiComponent);
  private readonly consuntivo = viewChild(CommessaConsuntivoComponent);
  private readonly peso = viewChild(PesoAllestimentoComponent);
  private readonly fascicolo = viewChild(CommessaFascicoloComponent);

  readonly id = input.required<string>();
  readonly c = signal<Commessa | null>(null);
  readonly veicoli = signal<Veicolo[]>([]);
  readonly annullando = signal(false);
  readonly chiuso = signal(false);
  readonly versione = signal(0);
  dati: DatiCommessa = {
    titolo: '',
    veicoloId: null,
    arrivoPrevisto: null,
    consegnaPrevista: null,
    arrivatoIl: null,
    kmArrivo: null,
    noteInterne: null,
    noteOfficina: null,
    listinoId: null,
    xmin: 0,
  };
  km = '';
  motivo = '';

  readonly stati = ETICHETTA_STATO;
  readonly numero = etichettaCommessa;
  readonly data = dataIt;
  readonly euro = euro;
  readonly azioni = computed(() => {
    const c = this.c();
    return c ? AZIONI[c.stato].filter((a) => !a.amministratore || this.azienda.amministratore()) : [];
  });
  readonly senzaCosto = computed(() => {
    const c = this.c();
    return c
      ? c.voci
          .filter((v) => v.costo === null)
          .map((v) => v.descrizione)
          .join(', ')
      : '';
  });

  async ngOnInit(): Promise<void> {
    await this.ricarica();
  }

  ionViewWillEnter(): void {
    // Tornando dall'editor di una variante il budget può essere cambiato.
    if (this.c()) void this.ricarica();
    // E l'officina può aver prelevato.
    void this.materiali()?.ricarica();
    void this.consuntivo()?.ricarica();
    // Le masse del veicolo e la conferma dei modelli si cambiano altrove.
    void this.peso()?.ricarica();
    void this.fascicolo()?.ricarica();
  }

  ricaricaPeso(): void {
    void this.peso()?.ricarica();
  }

  async ricarica(): Promise<void> {
    await this.esegui(async () => {
      this.mostra(await this.api.commessa(Number(this.id())));
      this.veicoli.set(await this.apiVeicoli.delSoggetto(this.c()!.soggettoId));
    });
  }

  private mostra(c: Commessa): void {
    this.c.set(c);
    this.dati = {
      titolo: c.titolo,
      veicoloId: c.veicoloId,
      arrivoPrevisto: c.arrivoPrevisto,
      consegnaPrevista: c.consegnaPrevista,
      arrivatoIl: c.arrivatoIl,
      kmArrivo: c.kmArrivo,
      noteInterne: c.noteInterne,
      noteOfficina: c.noteOfficina,
      listinoId: c.listinoId,
      xmin: c.xmin,
    };
    this.km = c.kmArrivo === null ? '' : String(c.kmArrivo);
  }

  aggiorna(c: Commessa): void {
    this.mostra(c);
  }

  async salvaDati(): Promise<void> {
    const c = this.c()!;
    await this.esegui(async () =>
      this.mostra(
        await this.api.salva(c.id, {
          ...this.dati,
          titolo: this.dati.titolo.trim(),
          arrivoPrevisto: this.dati.arrivoPrevisto || null,
          consegnaPrevista: this.dati.consegnaPrevista || null,
          arrivatoIl: this.dati.arrivatoIl || null,
          kmArrivo: numero(this.km),
          xmin: c.xmin,
        }),
      ),
    );
    if (!this.errore()) await this.avvisa('Dati salvati');
  }

  async vai(a: Azione): Promise<void> {
    if (a.stato === 'Annullata') {
      this.motivo = '';
      this.annullando.set(true);
      return;
    }
    await this.cambiaStato(a.stato, null);
  }

  async annulla(): Promise<void> {
    if (!this.motivo.trim()) {
      this.errore.set('Indica il motivo dell’annullamento');
      return;
    }
    if (await this.cambiaStato('Annullata', this.motivo.trim())) this.annullando.set(false);
  }

  private async cambiaStato(
    stato: StatoCommessa,
    motivo: string | null,
    confermaFasi = false,
    confermaDocumenti = false,
  ): Promise<boolean> {
    const c = this.c()!;
    try {
      this.errore.set('');
      this.inCorso.set(true);
      this.mostra(await this.api.stato(c.id, stato, motivo, confermaFasi, confermaDocumenti));
      return true;
    } catch (e) {
      const aperte = fasiAperte(e);
      this.inCorso.set(false);
      if (aperte && !confermaFasi) {
        const elenco = aperte.map((f) => f.descrizione).join(', ');
        if (await this.conferma(`Ci sono fasi non fatte (${elenco}). Completare comunque?`, 'Completa')) {
          return this.cambiaStato(stato, motivo, true, confermaDocumenti);
        }
        return false;
      }
      const documenti = documentiMancanti(e);
      if (documenti && !confermaDocumenti) {
        const elenco = documenti.map((d) => d.titolo).join('; ');
        if (await this.conferma(`Mancano documenti del fascicolo (${elenco}). Consegnare comunque?`, 'Consegna')) {
          return this.cambiaStato(stato, motivo, confermaFasi, true);
        }
        return false;
      }
      this.errore.set(aperte ? 'Ci sono fasi non fatte' : messaggioErroreApi(e));
      return false;
    } finally {
      this.inCorso.set(false);
    }
  }

  async generaConferma(): Promise<void> {
    await this.esegui(async () => this.mostra(await this.api.generaConferma(this.c()!.id)));
    if (!this.errore()) await this.avvisa('Conferma d’ordine generata');
  }

  async scaricaConferma(): Promise<void> {
    const finestra = window.open('', '_blank');
    await this.esegui(async () => {
      const r = await this.api.conferma(this.c()!.id);
      if ('file' in r) {
        finestra?.close();
        scaricaFile(r.file);
      } else if (finestra) finestra.location.href = r.url;
      else window.location.assign(r.url);
    });
  }

  async nuovaVariante(): Promise<void> {
    await this.esegui(async () => {
      const v = await this.api.variante(this.c()!.id);
      await this.router.navigate(['/gestione/preventivi', v.id]);
    });
  }
}
