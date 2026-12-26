import { Component, computed, inject, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import { messaggioErroreApi } from '../../core/errori';
import { dataIt, euro } from '../../core/formati';
import {
  ScadenzarioService,
  type AnteprimaFattura,
  type EsitoImportazioneFatture,
} from '../../core/scadenzario.service';

interface Riga extends AnteprimaFattura {
  escludi: boolean;
  ordineId: number | null;
}

/** File XML, p7m o zip dal portale: anteprima, poi conferma. I file validi si registrano anche se altri non lo sono. */
@Component({
  selector: 'app-importa-fatture',
  imports: [FormsModule, IonButton, IonText],
  template: `
    <h2>Importa dal portale</h2>
    <label>
      File XML, p7m o zip (al massimo 50, 5 MB l'uno)
      <input type="file" multiple accept=".xml,.p7m,.zip" (change)="scegli($event)" data-testid="file" />
    </label>
    @if (inCorso()) {
      <p>Attendi…</p>
    }
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-importazione">{{ errore() }}</p></ion-text
      >
    }
    @if (righe().length) {
      <ul class="anteprima">
        @for (r of righe(); track r.chiave) {
          <li data-testid="anteprima">
            @if (r.stato === 'Valido') {
              <label class="spunta">
                <input type="checkbox" [checked]="!r.escludi" (change)="escludi(r, !$any($event.target).checked)" />
                <strong>{{ r.fornitore }}</strong>
              </label>
              @if (r.nuovoFornitore) {
                <p data-testid="nuovo-fornitore">
                  Fornitore nuovo: sarà creato con i dati del file (P. IVA {{ r.partitaIva }}).
                </p>
              }
            } @else {
              <strong>{{ r.fornitore ?? r.file }}</strong>
              <ion-text [color]="r.stato === 'Errore' ? 'danger' : 'medium'">
                <p data-testid="motivo">{{ r.stato === 'Errore' ? r.errori.join(' · ') : 'Già presente' }}</p>
              </ion-text>
            }
            @if (r.numero) {
              <p>
                {{ r.tipoDocumento === 'TD04' ? 'Nota di credito' : 'Fattura' }} {{ r.numero }} del
                {{ giorno(r.data!) }} · imponibile {{ euro(r.imponibile) }} · IVA {{ euro(r.iva) }} · totale
                <strong>{{ euro(r.totale) }}</strong>
              </p>
              <p>
                Scadenze:
                @for (s of r.scadenze; track $index) {
                  <span>{{ giorno(s.data) }} {{ euro(s.importo) }}{{ $last ? '' : ', ' }}</span>
                }
                @if (r.scadenzeCalcolate) {
                  <em data-testid="scadenze-calcolate">(calcolate dalla condizione del fornitore)</em>
                }
              </p>
            }
            <small>{{ r.file }}</small>
            @if (r.stato === 'Valido' && r.ordini.length) {
              <label>
                Ordine collegato
                <select [ngModel]="r.ordineId" (ngModelChange)="collega(r, $event)">
                  <option [ngValue]="null">Nessuno</option>
                  @for (o of r.ordini; track o.id) {
                    <option [ngValue]="o.id">{{ o.numero }} ({{ euro(o.totale) }})</option>
                  }
                </select>
              </label>
              @if (differenza(r); as diff) {
                <p>La fattura differisce dall’ordine di {{ euro(diff) }} (l’ordine è senza IVA).</p>
              }
            }
          </li>
        }
      </ul>
      <ion-button (click)="conferma()" [disabled]="inCorso() || !daRegistrare()" data-testid="conferma"
        >Registra {{ daRegistrare() }}</ion-button
      >
      <ion-button fill="clear" (click)="annulla()">Annulla</ion-button>
    }
    @if (esito(); as e) {
      <p data-testid="esito">Registrate: {{ e.registrate }}.</p>
      @if (e.scartate.length) {
        <p>Non registrate:</p>
        <ul data-testid="scartate">
          @for (s of e.scartate; track $index) {
            <li>{{ s.file }}{{ s.numero ? ' (' + s.numero + ')' : '' }}: {{ s.motivo }}</li>
          }
        </ul>
      }
    }
  `,
  styles: `
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .spunta {
      flex-direction: row;
      align-items: center;
      font-size: 1rem;
    }
    .anteprima {
      list-style: none;
      padding: 0;
    }
    .anteprima li {
      border-bottom: 1px solid var(--ion-border-color, #ddd);
      padding: 8px 0;
      overflow-wrap: anywhere;
    }
    p {
      margin: 4px 0;
    }
  `,
})
export class ImportaFattureComponent {
  private readonly api = inject(ScadenzarioService);

  readonly importate = output<void>();
  readonly righe = signal<Riga[]>([]);
  readonly esito = signal<EsitoImportazioneFatture | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);
  readonly daRegistrare = computed(() => this.righe().filter((r) => r.stato === 'Valido' && !r.escludi).length);
  readonly euro = euro;
  readonly giorno = dataIt;

  private file: File[] = [];
  private campo: HTMLInputElement | null = null;

  async scegli(evento: Event): Promise<void> {
    this.campo = evento.target as HTMLInputElement;
    this.file = Array.from(this.campo.files ?? []);
    this.righe.set([]);
    this.esito.set(null);
    if (!this.file.length) return;
    await this.esegui(async () => {
      this.righe.set((await this.api.anteprima(this.file)).map((r) => ({ ...r, escludi: false, ordineId: null })));
    });
  }

  escludi(r: Riga, escludi: boolean): void {
    this.cambia(r, { escludi });
  }
  collega(r: Riga, ordineId: number | null): void {
    this.cambia(r, { ordineId });
  }
  /** Totale dell'ordine collegato contro l'imponibile, perché gli ordini non hanno l'IVA. */
  differenza(r: Riga): number {
    const ordine = r.ordini.find((o) => o.id === r.ordineId);
    return ordine ? Math.round((r.imponibile - ordine.totale) * 100) / 100 : 0;
  }

  async conferma(): Promise<void> {
    await this.esegui(async () => {
      const scelte = this.righe().map((r) => ({ chiave: r.chiave, ordineId: r.ordineId, escludi: r.escludi }));
      this.esito.set(await this.api.conferma(this.file, scelte));
      this.annulla();
      this.importate.emit();
    });
  }

  annulla(): void {
    this.righe.set([]);
    this.file = [];
    // Così si può scegliere di nuovo lo stesso file.
    if (this.campo) this.campo.value = '';
  }

  private cambia(r: Riga, modifiche: Partial<Riga>): void {
    this.righe.update((righe) => righe.map((x) => (x.chiave === r.chiave ? { ...x, ...modifiche } : x)));
  }

  private async esegui(azione: () => Promise<void>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
