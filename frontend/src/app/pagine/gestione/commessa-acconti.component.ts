import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import {
  CommesseService,
  ETICHETTA_EVENTO,
  type AccontoRichiesta,
  type Commessa,
  type EventoRata,
} from '../../core/commesse.service';
import { euro, numero } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

interface RigaAcconto {
  descrizione: string;
  evento: EventoRata;
  /** "%" o "€": come si definisce l'acconto. */
  modo: '%' | '€';
  valore: string;
  dataPrevista: string;
  importo: number | null;
}

/** Piano degli acconti: si definiscono in percentuale o in importo, il saldo è la differenza (IVA esclusa). */
@Component({
  selector: 'app-commessa-acconti',
  imports: [FormsModule, IonButton, IonText],
  template: `
    <h2>Acconti</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-acconti">{{ errore() }}</p></ion-text
      >
    }
    @for (r of righe(); track $index; let i = $index) {
      <div class="riga" data-testid="acconto">
        <input
          aria-label="Descrizione"
          maxlength="100"
          [(ngModel)]="r.descrizione"
          [disabled]="!modificabile()"
          (ngModelChange)="sporco.set(true)"
          data-testid="acconto-descrizione"
        />
        <select
          aria-label="Quando"
          [(ngModel)]="r.evento"
          [disabled]="!modificabile()"
          (ngModelChange)="sporco.set(true)"
          data-testid="acconto-evento"
        >
          @for (e of eventi; track e[0]) {
            <option [value]="e[0]">{{ e[1] }}</option>
          }
        </select>
        @if (r.evento === 'Data') {
          <input
            type="date"
            aria-label="Data prevista"
            [(ngModel)]="r.dataPrevista"
            [disabled]="!modificabile()"
            (ngModelChange)="sporco.set(true)"
          />
        }
        <input
          class="num"
          inputmode="decimal"
          aria-label="Valore"
          [(ngModel)]="r.valore"
          [disabled]="!modificabile()"
          (ngModelChange)="sporco.set(true)"
          data-testid="acconto-valore"
        />
        <select
          aria-label="Percentuale o importo"
          [(ngModel)]="r.modo"
          [disabled]="!modificabile()"
          (ngModelChange)="sporco.set(true)"
          data-testid="acconto-modo"
        >
          <option value="%">%</option>
          <option value="€">€</option>
        </select>
        @if (r.importo !== null) {
          <span data-testid="acconto-importo">{{ euro(r.importo) }}</span>
        }
        @if (modificabile()) {
          <button type="button" (click)="togli(i)" aria-label="Togli l'acconto">×</button>
        }
      </div>
    }
    @if (modificabile()) {
      <ion-button fill="outline" size="small" (click)="aggiungi()" data-testid="acconto-aggiungi">
        Aggiungi acconto
      </ion-button>
      <ion-button size="small" [disabled]="inCorso() || !sporco()" (click)="salva()" data-testid="acconti-salva">
        Salva gli acconti
      </ion-button>
    }
    <p>
      Ricavo previsto {{ euro(commessa().ricavoPrevisto) }} · acconti {{ euro(commessa().totaleAcconti) }} · saldo
      <strong data-testid="saldo">{{ euro(commessa().saldo) }}</strong> (IVA esclusa)
    </p>
  `,
  styles: `
    .riga {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: center;
      margin-bottom: 8px;
    }
    input.num {
      max-width: 90px;
      text-align: right;
    }
  `,
})
export class CommessaAccontiComponent extends Scheda {
  private readonly api = inject(CommesseService);

  readonly commessa = input.required<Commessa>();
  readonly aggiornata = output<Commessa>();

  readonly righe = signal<RigaAcconto[]>([]);
  readonly sporco = signal(false);
  readonly eventi = Object.entries(ETICHETTA_EVENTO);
  readonly euro = euro;

  constructor() {
    super();
    effect(() => {
      this.righe.set(
        this.commessa().acconti.map((a) => ({
          descrizione: a.descrizione,
          evento: a.evento,
          modo: a.percentuale === null ? '€' : '%',
          valore: String(a.percentuale ?? a.importo).replace('.', ','),
          dataPrevista: a.dataPrevista ?? '',
          importo: a.importo,
        })),
      );
      this.sporco.set(false);
    });
  }

  modificabile(): boolean {
    const s = this.commessa().stato;
    return s !== 'Consegnata' && s !== 'Annullata';
  }

  aggiungi(): void {
    this.righe.update((r) => [
      ...r,
      { descrizione: '', evento: 'Conferma', modo: '%', valore: '', dataPrevista: '', importo: null },
    ]);
    this.sporco.set(true);
  }

  togli(i: number): void {
    this.righe.update((r) => r.filter((_, k) => k !== i));
    this.sporco.set(true);
  }

  async salva(): Promise<void> {
    const acconti: AccontoRichiesta[] = [];
    for (const r of this.righe()) {
      const v = numero(r.valore);
      if (!r.descrizione.trim() || v === null) {
        this.errore.set('Ogni acconto ha una descrizione e un valore');
        return;
      }
      acconti.push({
        descrizione: r.descrizione.trim(),
        evento: r.evento,
        percentuale: r.modo === '%' ? v : null,
        importo: r.modo === '€' ? v : null,
        dataPrevista: r.evento === 'Data' ? r.dataPrevista || null : null,
      });
    }
    await this.esegui(async () => this.aggiornata.emit(await this.api.acconti(this.commessa().id, acconti)));
  }
}
