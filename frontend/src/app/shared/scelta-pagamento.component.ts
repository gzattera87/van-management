import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { messaggioErroreApi } from '../core/errori';
import { PagamentiService, type CondizionePagamento, type ModalitaPagamento } from '../core/pagamenti.service';

/** Scelta di condizione e modalità di pagamento: le attive e quella già scelta, anche se disattivata. */
@Component({
  selector: 'app-scelta-pagamento',
  imports: [FormsModule],
  template: `
    @if (!soloModalita()) {
      <label>
        Condizione di pagamento
        <select
          [ngModel]="condizioneId()"
          (ngModelChange)="condizioneCambiata.emit($event)"
          [ngModelOptions]="{ standalone: true }"
          [disabled]="disabilitato()"
          [attr.data-testid]="prefisso() + 'condizione'"
        >
          @if (annullabile() || condizioneId() === null) {
            <option [ngValue]="null">{{ vuoto() }}</option>
          }
          @for (c of condizioni(); track c.id) {
            <option [ngValue]="c.id">{{ c.nome }}{{ c.attivo ? '' : ' (disattivata)' }}</option>
          }
        </select>
      </label>
    }
    <label>
      Modalità di pagamento
      <select
        [ngModel]="modalitaId()"
        (ngModelChange)="modalitaCambiata.emit($event)"
        [ngModelOptions]="{ standalone: true }"
        [disabled]="disabilitato()"
        [attr.data-testid]="prefisso() + 'modalita'"
      >
        @if (annullabile() || modalitaId() === null) {
          <option [ngValue]="null">{{ vuoto() }}</option>
        }
        @for (m of modalita(); track m.id) {
          <option [ngValue]="m.id">{{ m.nome }}{{ m.attivo ? '' : ' (disattivata)' }}</option>
        }
      </select>
    </label>
    @if (errore()) {
      <small role="alert">{{ errore() }}</small>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 8px;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
  `,
})
export class SceltaPagamentoComponent {
  private readonly api = inject(PagamentiService);

  readonly condizioneId = input.required<number | null>();
  readonly modalitaId = input.required<number | null>();
  readonly disabilitato = input(false);
  /** Le note di credito non hanno rate. */
  readonly soloModalita = input(false);
  /** Il valore scelto si può togliere (sul soggetto); sui documenti si può solo cambiare. */
  readonly annullabile = input(false);
  /** Testo della scelta vuota. */
  readonly vuoto = input('Nessuna');
  readonly prefisso = input('');
  readonly condizioneCambiata = output<number | null>();
  readonly modalitaCambiata = output<number | null>();

  private readonly tutteLeCondizioni = signal<CondizionePagamento[]>([]);
  private readonly tutteLeModalita = signal<ModalitaPagamento[]>([]);
  readonly errore = signal('');
  readonly condizioni = computed(() =>
    this.tutteLeCondizioni().filter((c) => c.attivo || c.id === this.condizioneId()),
  );
  readonly modalita = computed(() => this.tutteLeModalita().filter((m) => m.attivo || m.id === this.modalitaId()));

  constructor() {
    effect(() => {
      this.api.versione();
      untracked(() => void this.carica());
    });
    // Un documento riletto può avere un valore creato nel frattempo da altri.
    effect(() => {
      const condizione = this.condizioneId();
      const modalita = this.modalitaId();
      if (manca(condizione, untracked(this.tutteLeCondizioni)) || manca(modalita, untracked(this.tutteLeModalita))) {
        untracked(() => void this.carica());
      }
    });
  }

  private async carica(): Promise<void> {
    try {
      this.errore.set('');
      const [condizioni, modalita] = await Promise.all([this.api.tutteLeCondizioni(), this.api.tutteLeModalita()]);
      this.tutteLeCondizioni.set(condizioni);
      this.tutteLeModalita.set(modalita);
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}

const manca = (id: number | null, elenco: { id: number }[]) =>
  id !== null && elenco.length > 0 && !elenco.some((x) => x.id === id);
