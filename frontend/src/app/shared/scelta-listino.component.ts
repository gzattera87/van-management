import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import type { AlertController } from '@ionic/angular';

import { messaggioErroreApi } from '../core/errori';
import { ListiniService, type ListinoElenco } from '../core/listini.service';

/** Chiede se le righe già scritte devono prendere i prezzi del nuovo listino. */
export async function chiediRicalcolo(alert: AlertController): Promise<boolean> {
  const a = await alert.create({
    header: 'Ricalcolare i prezzi?',
    message:
      'Le righe da articolo prendono i prezzi del nuovo listino. Quantità, sconti e le altre righe non cambiano.',
    backdropDismiss: false,
    buttons: [
      { text: 'Tieni i prezzi', role: 'cancel', htmlAttributes: { 'data-testid': 'tieni-prezzi' } },
      { text: 'Ricalcola', role: 'confirm', htmlAttributes: { 'data-testid': 'ricalcola' } },
    ],
  });
  await a.present();
  return (await a.onDidDismiss()).role === 'confirm';
}

/** Scelta del listino di vendita: i listini attivi, quello già scelto e il prezzo base. */
@Component({
  selector: 'app-scelta-listino',
  imports: [FormsModule],
  template: `
    <label>
      Listino
      <select
        [ngModel]="valore()"
        (ngModelChange)="cambiato.emit($event)"
        [ngModelOptions]="{ standalone: true }"
        [disabled]="disabilitato()"
        data-testid="campo-listino"
      >
        <option [ngValue]="null">Prezzo base</option>
        @for (l of scelte(); track l.id) {
          <option [ngValue]="l.id">{{ l.nome }}{{ l.attivo ? '' : ' (disattivato)' }}</option>
        }
      </select>
    </label>
    @if (errore()) {
      <small role="alert">{{ errore() }}</small>
    }
  `,
  styles: `
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
  `,
})
export class SceltaListinoComponent {
  private readonly api = inject(ListiniService);

  readonly valore = input.required<number | null>();
  readonly disabilitato = input(false);
  readonly cambiato = output<number | null>();

  private readonly tutti = signal<ListinoElenco[]>([]);
  readonly errore = signal('');
  readonly scelte = computed(() => this.tutti().filter((l) => l.attivo || l.id === this.valore()));

  constructor() {
    effect(() => {
      this.api.versione();
      untracked(() => void this.carica());
    });
    // Un documento riletto può avere un listino creato nel frattempo da altri.
    effect(() => {
      const valore = this.valore();
      const elenco = untracked(this.tutti);
      if (valore !== null && elenco.length && !elenco.some((l) => l.id === valore)) untracked(() => void this.carica());
    });
  }

  private async carica(): Promise<void> {
    try {
      this.errore.set('');
      this.tutti.set(await this.api.tutti());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
