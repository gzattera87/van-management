import { Component, inject, input, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  IonBackButton,
  IonButton,
  IonButtons,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonList,
  IonNote,
  IonText,
  IonTitle,
  IonToggle,
  IonToolbar,
} from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { dataIt, euro, numero } from '../../core/formati';
import {
  PagamentiService,
  type CondizioneInput,
  type CondizionePagamento,
  type Scadenza,
} from '../../core/pagamenti.service';
import { Scheda } from '../../shared/scheda';

/** Il server ne accetta al massimo 12. */
const MASSIMO_RATE = 12;

/** L'Ufficio la legge soltanto: modifica e crea l'Amministratore. */
@Component({
  selector: 'app-condizione-pagamento',
  imports: [
    FormsModule,
    IonHeader,
    IonToolbar,
    IonButtons,
    IonBackButton,
    IonTitle,
    IonContent,
    IonList,
    IonItem,
    IonInput,
    IonToggle,
    IonButton,
    IonText,
    IonNote,
  ],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-buttons slot="start">
          <ion-back-button defaultHref="/gestione/condizioni-pagamento" text="Condizioni di pagamento" />
        </ion-buttons>
        <ion-title>{{ condizione()?.nome ?? 'Nuova condizione' }}</ion-title>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }
      @if (form(); as f) {
        @if (!modificabile()) {
          <ion-note data-testid="sola-lettura">Solo l'Amministratore può modificare le condizioni.</ion-note>
        }
        <form (ngSubmit)="salva(f)">
          <ion-list lines="full">
            <ion-item>
              <ion-input
                label="Nome"
                labelPlacement="floating"
                name="nome"
                maxlength="60"
                [(ngModel)]="f.nome"
                [disabled]="!modificabile()"
                required
                data-testid="campo-nome"
              />
            </ion-item>
            <ion-item>
              <ion-input
                label="Descrizione nei documenti (se manca, il nome)"
                labelPlacement="floating"
                name="descrizione"
                maxlength="200"
                [(ngModel)]="f.descrizione"
                [disabled]="!modificabile()"
                data-testid="campo-descrizione"
              />
            </ion-item>
            <ion-item>
              <ion-toggle
                name="predefinita"
                [(ngModel)]="f.predefinita"
                [disabled]="!modificabile() || (condizione()?.predefinita ?? false)"
                data-testid="campo-predefinita"
                >Predefinita</ion-toggle
              >
            </ion-item>
            @if (condizione()) {
              <ion-item
                ><ion-toggle name="attivo" [(ngModel)]="f.attivo" [disabled]="!modificabile()"
                  >Attiva</ion-toggle
                ></ion-item
              >
            }
          </ion-list>

          <h2>Rate</h2>
          <table class="rate">
            <thead>
              <tr>
                <th>%</th>
                <th>Giorni</th>
                <th>Fine mese</th>
                <th>Giorno del mese dopo</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (r of f.rate; track r; let i = $index) {
                <tr data-testid="rata">
                  <td>
                    <input
                      type="number"
                      min="0.01"
                      max="100"
                      step="0.01"
                      inputmode="decimal"
                      aria-label="Percentuale"
                      [name]="'percentuale' + i"
                      [(ngModel)]="r.percentuale"
                      (ngModelChange)="rateCambiate()"
                      [disabled]="!modificabile()"
                      data-testid="rata-percentuale"
                    />
                  </td>
                  <td>
                    <input
                      type="number"
                      min="0"
                      max="365"
                      step="1"
                      inputmode="numeric"
                      aria-label="Giorni"
                      [name]="'giorni' + i"
                      [(ngModel)]="r.giorni"
                      (ngModelChange)="rateCambiate()"
                      [disabled]="!modificabile()"
                      data-testid="rata-giorni"
                    />
                  </td>
                  <td>
                    <input
                      type="checkbox"
                      aria-label="Fine mese"
                      [name]="'fineMese' + i"
                      [(ngModel)]="r.fineMese"
                      (ngModelChange)="rateCambiate()"
                      [disabled]="!modificabile()"
                      data-testid="rata-fine-mese"
                    />
                  </td>
                  <td>
                    <input
                      type="number"
                      min="0"
                      max="31"
                      step="1"
                      inputmode="numeric"
                      aria-label="Giorno del mese dopo"
                      [name]="'giorniDopo' + i"
                      [(ngModel)]="r.giorniDopo"
                      (ngModelChange)="rateCambiate()"
                      [disabled]="!modificabile() || !r.fineMese"
                    />
                  </td>
                  <td>
                    @if (modificabile() && f.rate.length > 1) {
                      <button type="button" (click)="togliRata(f, i)" data-testid="togli-rata">Togli</button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <p data-testid="totale-percentuali" [class.errata]="totale(f) !== 100">
            Totale: {{ totale(f).toLocaleString('it-IT') }}%
            @if (totale(f) !== 100) {
              (deve essere 100%)
            }
          </p>
          @if (modificabile()) {
            @if (f.rate.length < massimo) {
              <ion-button fill="outline" size="small" (click)="aggiungiRata(f)" data-testid="aggiungi-rata">
                Aggiungi rata
              </ion-button>
            }
            <div>
              <ion-button type="submit" [disabled]="inCorso() || totale(f) !== 100" data-testid="salva"
                >Salva</ion-button
              >
              @if (condizione()) {
                <ion-button
                  fill="clear"
                  color="danger"
                  [disabled]="inCorso()"
                  (click)="elimina()"
                  data-testid="elimina"
                >
                  Elimina
                </ion-button>
              }
            </div>
          }
        </form>

        @if (esempio().length) {
          <h2>Esempio</h2>
          <p>Documento di oggi da {{ euro(1000) }}:</p>
          <ul data-testid="esempio">
            @for (s of esempio(); track $index) {
              <li>{{ data(s.data) }}: {{ euro(s.importo) }}</li>
            }
          </ul>
        }
      }
    </ion-content>
  `,
  styles: `
    .rate input[type='number'] {
      width: 6rem;
    }
    .rate td,
    .rate th {
      padding: 4px 8px;
      text-align: left;
    }
    .errata {
      color: var(--ion-color-danger);
    }
  `,
})
export class CondizionePagamentoPage extends Scheda implements OnInit {
  private readonly api = inject(PagamentiService);
  private readonly router = inject(Router);
  readonly modificabile = inject(AziendaCorrenteService).amministratore;

  readonly massimo = MASSIMO_RATE;
  readonly euro = euro;
  readonly data = dataIt;

  readonly id = input<string>();
  readonly condizione = signal<CondizionePagamento | null>(null);
  readonly form = signal<CondizioneInput | null>(null);
  readonly esempio = signal<Scadenza[]>([]);

  async ngOnInit(): Promise<void> {
    const id = Number(this.id());
    await this.esegui(async () => {
      const condizione = id ? await this.api.condizione(id) : null;
      this.condizione.set(condizione);
      this.form.set(
        condizione
          ? { ...condizione, rate: condizione.rate.map((r) => ({ ...r })) }
          : {
              nome: '',
              descrizione: null,
              predefinita: false,
              attivo: true,
              rate: [{ percentuale: 100, giorni: 30, fineMese: false, giorniDopo: 0 }],
            },
      );
      if (condizione) this.esempio.set(await this.api.esempio(condizione.id));
    });
  }

  totale(f: CondizioneInput): number {
    return Math.round(f.rate.reduce((s, r) => s + (numero(r.percentuale) ?? 0), 0) * 100) / 100;
  }

  /** L'esempio vale per le rate salvate. */
  rateCambiate(): void {
    this.esempio.set([]);
  }

  aggiungiRata(f: CondizioneInput): void {
    const resto = Math.max(0, Math.round((100 - this.totale(f)) * 100) / 100);
    const ultima = f.rate[f.rate.length - 1];
    f.rate.push({
      percentuale: resto,
      giorni: (numero(ultima.giorni) ?? 0) + 30,
      fineMese: ultima.fineMese,
      giorniDopo: 0,
    });
    this.rateCambiate();
  }

  togliRata(f: CondizioneInput, i: number): void {
    f.rate.splice(i, 1);
    this.rateCambiate();
  }

  async salva(f: CondizioneInput): Promise<void> {
    if (this.totale(f) !== 100) return;
    await this.esegui(async () => {
      await this.api.salvaCondizione(
        {
          ...f,
          descrizione: f.descrizione?.trim() || null,
          rate: f.rate.map((r) => ({
            percentuale: numero(r.percentuale) ?? 0,
            giorni: numero(r.giorni) ?? 0,
            fineMese: r.fineMese,
            giorniDopo: r.fineMese ? (numero(r.giorniDopo) ?? 0) : 0,
          })),
        },
        this.condizione()?.id,
      );
      await this.avvisa('Condizione salvata');
      await this.router.navigateByUrl('/gestione/condizioni-pagamento');
    });
  }

  async elimina(): Promise<void> {
    const c = this.condizione()!;
    if (!(await this.conferma(`Eliminare ${c.nome}?`))) return;
    await this.esegui(async () => {
      const disattivata = await this.api.eliminaCondizione(c.id);
      await this.avvisa(disattivata ? 'Condizione in uso: è stata disattivata' : 'Condizione eliminata');
      await this.router.navigateByUrl('/gestione/condizioni-pagamento');
    });
  }
}
