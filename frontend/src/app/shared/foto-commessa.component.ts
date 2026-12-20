import { Component, inject, input, signal, type OnDestroy, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';

import { CommesseService, type Foto, type MomentoFoto } from '../core/commesse.service';
import { dataOraIt } from '../core/formati';
import { preparaFoto } from '../core/ridimensiona-foto';

import { Scheda } from './scheda';

const MOMENTI: { valore: MomentoFoto; etichetta: string }[] = [
  { valore: 'Arrivo', etichetta: 'Arrivo' },
  { valore: 'Lavorazione', etichetta: 'In lavorazione' },
  { valore: 'Consegna', etichetta: 'Consegna' },
  { valore: 'Danno', etichetta: 'Danno' },
];

/**
 * Foto di una commessa, per Gestione e Officina: scatto o scelta dalla galleria, riduzione sul dispositivo (1600 px,
 * miniatura da 320 px), invio e consultazione.
 */
@Component({
  selector: 'app-foto-commessa',
  imports: [FormsModule, IonButton, IonText],
  template: `
    <h2>Foto</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-foto">{{ errore() }}</p></ion-text
      >
    }
    @if (aggiungibile()) {
      <div class="nuova">
        <label>
          Momento
          <select [(ngModel)]="momento" data-testid="foto-momento">
            @for (m of momenti; track m.valore) {
              <option [value]="m.valore">{{ m.etichetta }}</option>
            }
          </select>
        </label>
        @if (fasi().length) {
          <label>
            Fase
            <select [(ngModel)]="faseId" data-testid="foto-fase">
              <option [ngValue]="null">Nessuna</option>
              @for (f of fasi(); track f.id) {
                <option [ngValue]="f.id">{{ f.descrizione }}</option>
              }
            </select>
          </label>
        }
        <label>
          Didascalia
          <input maxlength="200" [(ngModel)]="didascalia" data-testid="foto-didascalia" />
        </label>
        <ion-button [disabled]="inCorso()" (click)="scelta.click()" data-testid="foto-scatta">
          {{ inCorso() ? 'Invio in corso…' : 'Scatta o scegli una foto' }}
        </ion-button>
        <input
          #scelta
          type="file"
          accept="image/*"
          capture="environment"
          hidden
          (change)="scelte($event)"
          data-testid="foto-file"
        />
      </div>
    }

    <ul class="galleria">
      @for (f of foto(); track f.id) {
        <li data-testid="foto">
          <button type="button" class="miniatura" (click)="apri(f)" [attr.aria-label]="'Apri la foto ' + f.momento">
            @if (miniature()[f.id]; as src) {
              <img [src]="src" [alt]="f.didascalia ?? f.momento" />
            }
          </button>
          <span class="dati">
            {{ etichetta(f.momento) }}{{ f.fase ? ' · ' + f.fase : '' }}<br />
            {{ f.autore }} · {{ data(f.scattataIl) }}
            @if (f.didascalia) {
              <br />{{ f.didascalia }}
            }
          </span>
          @if (f.eliminabile) {
            <ion-button size="small" fill="clear" color="danger" (click)="elimina(f)" data-testid="foto-elimina"
              >Elimina</ion-button
            >
          }
        </li>
      }
    </ul>
    @if (caricato() && !foto().length) {
      <p data-testid="nessuna-foto">Nessuna foto.</p>
    }
  `,
  styles: `
    .nuova {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: flex-end;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.85rem;
    }
    .galleria {
      list-style: none;
      padding: 0;
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(150px, 1fr));
      gap: 12px;
    }
    .miniatura {
      display: block;
      width: 100%;
      aspect-ratio: 4 / 3;
      padding: 0;
      border: 1px solid var(--ion-border-color, #ddd);
      background: #f3f3f3;
      cursor: pointer;
    }
    .miniatura img {
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
    .dati {
      display: block;
      font-size: 0.8rem;
    }
  `,
})
export class FotoCommessaComponent extends Scheda implements OnInit, OnDestroy {
  private readonly api = inject(CommesseService);

  readonly commessaId = input.required<number>();
  readonly fasi = input<{ id: number; descrizione: string }[]>([]);
  /** Falso per una commessa annullata. */
  readonly aggiungibile = input(true);

  readonly foto = signal<Foto[]>([]);
  readonly miniature = signal<Record<number, string>>({});
  readonly caricato = signal(false);
  readonly momenti = MOMENTI;
  readonly data = dataOraIt;
  momento: MomentoFoto = 'Lavorazione';
  faseId: number | null = null;
  didascalia = '';
  private readonly creati: string[] = [];

  async ngOnInit(): Promise<void> {
    await this.ricarica();
  }

  ngOnDestroy(): void {
    for (const u of this.creati) URL.revokeObjectURL(u);
  }

  etichetta(m: MomentoFoto): string {
    return MOMENTI.find((x) => x.valore === m)?.etichetta ?? m;
  }

  async ricarica(): Promise<void> {
    await this.esegui(async () => {
      const foto = await this.api.foto(this.commessaId());
      this.foto.set(foto);
      this.caricato.set(true);
      const risolte: Record<number, string> = {};
      await Promise.all(
        foto.map(async (f) => {
          const src = await this.api.immagine(f.urlMiniatura);
          if (src.startsWith('blob:')) this.creati.push(src);
          risolte[f.id] = src;
        }),
      );
      this.miniature.set(risolte);
    });
  }

  async scelte(e: Event): Promise<void> {
    const campo = e.target as HTMLInputElement;
    const file = campo.files?.[0];
    campo.value = '';
    if (!file) return;
    const ok = await this.esegui(async () => {
      const { foto, miniatura } = await preparaFoto(file);
      await this.api.caricaFoto(this.commessaId(), {
        foto,
        miniatura,
        momento: this.momento,
        faseId: this.faseId,
        didascalia: this.didascalia,
      });
      this.didascalia = '';
    });
    if (ok) await this.ricarica();
  }

  async apri(f: Foto): Promise<void> {
    const finestra = window.open('', '_blank');
    await this.esegui(async () => {
      const src = await this.api.immagine(f.url);
      if (src.startsWith('blob:')) this.creati.push(src);
      if (finestra) finestra.location.href = src;
      else window.location.assign(src);
    });
  }

  async elimina(f: Foto): Promise<void> {
    if (!(await this.conferma('Eliminare questa foto?'))) return;
    if (await this.esegui(async () => this.api.eliminaFoto(this.commessaId(), f.id))) await this.ricarica();
  }
}
