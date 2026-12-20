import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import { CommesseService, ETICHETTA_STATO_FASE, type Commessa, type FaseRichiesta } from '../../core/commesse.service';
import { numero } from '../../core/formati';
import { Scheda } from '../../shared/scheda';

interface RigaFase {
  id: number | null;
  tipoLavorazioneId: number | null;
  descrizione: string;
  /** Ore, come si scrivono; il server vuole i minuti. */
  ore: string;
  stato: string;
}

const inOre = (minuti: number): string =>
  minuti ? String(Math.round((minuti / 60) * 100) / 100).replace('.', ',') : '';

/** Fasi di lavoro: operative, si modificano; il budget invece resta quello dell'apertura. */
@Component({
  selector: 'app-commessa-fasi',
  imports: [FormsModule, IonButton, IonText],
  template: `
    <h2>Fasi</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-fasi">{{ errore() }}</p></ion-text
      >
    }
    <table>
      <thead>
        <tr>
          <th scope="col">Descrizione</th>
          <th scope="col">Ore previste</th>
          <th scope="col">Stato</th>
          <th scope="col"><span class="solo-lettori">Azioni</span></th>
        </tr>
      </thead>
      <tbody>
        @for (r of righe(); track $index; let i = $index) {
          <tr data-testid="fase">
            <td>
              <input
                aria-label="Descrizione della fase"
                maxlength="200"
                [(ngModel)]="r.descrizione"
                [disabled]="!modificabile()"
                (ngModelChange)="sporco.set(true)"
                data-testid="fase-descrizione"
              />
            </td>
            <td>
              <input
                class="num"
                inputmode="decimal"
                aria-label="Ore previste"
                [(ngModel)]="r.ore"
                [disabled]="!modificabile()"
                (ngModelChange)="sporco.set(true)"
                data-testid="fase-ore"
              />
            </td>
            <td>{{ r.stato }}</td>
            <td>
              @if (modificabile()) {
                <button type="button" (click)="sposta(i, -1)" [disabled]="i === 0" aria-label="Sposta su">↑</button>
                <button
                  type="button"
                  (click)="sposta(i, 1)"
                  [disabled]="i === righe().length - 1"
                  aria-label="Sposta giù"
                >
                  ↓
                </button>
                <button type="button" (click)="togli(i)" aria-label="Togli la fase" data-testid="fase-togli">×</button>
              }
            </td>
          </tr>
        }
      </tbody>
    </table>
    @if (modificabile()) {
      <ion-button fill="outline" size="small" (click)="aggiungi()" data-testid="fase-aggiungi"
        >Aggiungi fase</ion-button
      >
      <ion-button size="small" [disabled]="inCorso() || !sporco()" (click)="salva()" data-testid="fasi-salva">
        Salva le fasi
      </ion-button>
    }
  `,
  styles: `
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
    input {
      width: 100%;
    }
    input.num {
      max-width: 90px;
      text-align: right;
    }
  `,
})
export class CommessaFasiComponent extends Scheda {
  private readonly api = inject(CommesseService);

  readonly commessa = input.required<Commessa>();
  readonly aggiornata = output<Commessa>();

  readonly righe = signal<RigaFase[]>([]);
  readonly sporco = signal(false);

  constructor() {
    super();
    effect(() => {
      const c = this.commessa();
      this.righe.set(
        c.fasi.map((f) => ({
          id: f.id,
          tipoLavorazioneId: f.tipoLavorazioneId,
          descrizione: f.descrizione,
          ore: inOre(f.minutiPrevisti),
          stato: ETICHETTA_STATO_FASE[f.stato],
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
      { id: null, tipoLavorazioneId: null, descrizione: '', ore: '', stato: ETICHETTA_STATO_FASE.DaFare },
    ]);
    this.sporco.set(true);
  }

  togli(i: number): void {
    this.righe.update((r) => r.filter((_, k) => k !== i));
    this.sporco.set(true);
  }

  sposta(i: number, verso: -1 | 1): void {
    this.righe.update((r) => {
      const copia = [...r];
      [copia[i], copia[i + verso]] = [copia[i + verso], copia[i]];
      return copia;
    });
    this.sporco.set(true);
  }

  async salva(): Promise<void> {
    const fasi: FaseRichiesta[] = this.righe().map((r) => ({
      id: r.id,
      tipoLavorazioneId: r.tipoLavorazioneId,
      descrizione: r.descrizione.trim(),
      minutiPrevisti: Math.round((numero(r.ore) ?? 0) * 60),
    }));
    if (fasi.some((f) => !f.descrizione)) {
      this.errore.set('Ogni fase ha una descrizione');
      return;
    }
    await this.esegui(async () => this.aggiornata.emit(await this.api.fasi(this.commessa().id, fasi)));
  }
}
