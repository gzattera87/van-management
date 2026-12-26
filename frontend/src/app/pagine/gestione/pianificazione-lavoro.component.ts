import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonText } from '@ionic/angular';

import { numero } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';
import {
  PianificazioneService,
  etichettaLavoro,
  etichettaPersona,
  type LavoroInput,
  type LavoroPianificato,
  type Persona,
  type RifFase,
} from '../../core/pianificazione.service';
import { Scheda } from '../../shared/scheda';

/** Cosa si sta scrivendo: un lavoro nuovo su una fase, oppure uno esistente. */
export interface Bozza {
  fase: RifFase;
  lavoro: LavoroPianificato | null;
  data: string;
  dipendenteId: number | null;
  minuti: number;
}

/** Modulo di un lavoro pianificato: chi, quando, per quanto. */
@Component({
  selector: 'app-pianificazione-lavoro',
  imports: [FormsModule, RouterLink, IonButton, IonText],
  styles: `
    :host {
      display: block;
      border: 2px solid var(--ion-color-primary);
      border-radius: 8px;
      padding: 8px 12px;
      margin: 8px 0;
    }
    h2 {
      margin: 0 0 4px;
      font-size: 1.1rem;
    }
    .campi {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
    }
    label {
      display: flex;
      flex-direction: column;
      font-size: 0.8rem;
      flex: 1 1 140px;
    }
    input,
    select {
      min-height: 36px;
      font: inherit;
    }
  `,
  template: `
    <h2>{{ bozza().lavoro ? 'Modifica il lavoro' : 'Nuovo lavoro' }}</h2>
    <p>
      <a [routerLink]="['/gestione/commesse', bozza().fase.commessaId]">{{ titolo(bozza().fase) }}</a> ·
      {{ bozza().fase.fase }}
      @if (bozza().lavoro; as l) {
        @if (l.registrati) {
          · registrate {{ formato(l.registrati) }}
        }
      }
    </p>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-lavoro">{{ errore() }}</p></ion-text
      >
    }
    <div class="campi">
      <label
        >Persona
        <select [(ngModel)]="dipendenteId" data-testid="lavoro-persona">
          @for (p of persone(); track p.id) {
            <option [ngValue]="p.id">{{ etichetta(p) }}</option>
          }
        </select></label
      >
      <label>Giorno <input type="date" [(ngModel)]="data" data-testid="lavoro-data" /></label>
      <label>Ore <input inputmode="decimal" [(ngModel)]="ore" data-testid="lavoro-ore" /></label>
      <label>Inizio (facoltativo) <input type="time" [(ngModel)]="oraInizio" data-testid="lavoro-inizio" /></label>
      <label>Note <input maxlength="500" [(ngModel)]="note" data-testid="lavoro-note" /></label>
    </div>
    <ion-button size="small" [disabled]="inCorso()" (click)="salva()" data-testid="lavoro-salva">Salva</ion-button>
    <ion-button size="small" fill="clear" (click)="chiuso.emit(false)" data-testid="lavoro-annulla">Annulla</ion-button>
    @if (bozza().lavoro) {
      <ion-button
        size="small"
        fill="outline"
        color="danger"
        [disabled]="inCorso()"
        (click)="elimina()"
        data-testid="lavoro-elimina"
        >Elimina</ion-button
      >
    }
  `,
})
export class PianificazioneLavoroComponent extends Scheda {
  private readonly api = inject(PianificazioneService);

  readonly bozza = input.required<Bozza>();
  readonly persone = input.required<Persona[]>();
  /** true se qualcosa è stato salvato o eliminato. */
  readonly chiuso = output<boolean>();

  readonly titolo = etichettaLavoro;
  readonly etichetta = etichettaPersona;
  readonly formato = formatoMinuti;
  readonly dipendenteId = signal<number | null>(null);
  data = '';
  ore = '';
  oraInizio = '';
  note = '';

  constructor() {
    super();
    effect(() => {
      const b = this.bozza();
      this.dipendenteId.set(b.dipendenteId);
      this.data = b.data;
      this.ore = b.minuti ? String(Math.round((b.minuti / 60) * 100) / 100).replace('.', ',') : '';
      this.oraInizio = b.lavoro?.oraInizio?.slice(0, 5) ?? '';
      this.note = b.lavoro?.note ?? '';
      this.errore.set('');
    });
  }

  async salva(): Promise<void> {
    const b = this.bozza();
    const dipendenteId = this.dipendenteId();
    const minuti = Math.round((numero(this.ore) ?? 0) * 60);
    if (dipendenteId === null) return this.errore.set('Scegli la persona');
    if (!this.data) return this.errore.set('Indica il giorno');
    if (minuti <= 0) return this.errore.set('Indica quante ore');
    const input: LavoroInput = {
      faseId: b.fase.faseId,
      dipendenteId,
      data: this.data,
      minuti,
      oraInizio: this.oraInizio || null,
      note: this.note.trim() || null,
      xmin: b.lavoro?.xmin ?? 0,
    };
    const ok = await this.esegui(async () => {
      if (b.lavoro) await this.api.salva(b.lavoro.id, input);
      else await this.api.crea(input);
    });
    if (ok) this.chiuso.emit(true);
  }

  async elimina(): Promise<void> {
    const l = this.bozza().lavoro;
    if (!l || !(await this.conferma('Eliminare il lavoro pianificato?'))) return;
    if (await this.esegui(() => this.api.elimina(l.id))) this.chiuso.emit(true);
  }
}
