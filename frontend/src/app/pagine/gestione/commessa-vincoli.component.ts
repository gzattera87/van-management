import { HttpClient } from '@angular/common/http';
import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { IonButton, IonText } from '@ionic/angular';
import { firstValueFrom } from 'rxjs';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import type { Commessa, Fase, VincoliFase } from '../../core/commesse.service';
import { oggiIso } from '../../core/formati';
import { PianificazioneService, type Persona } from '../../core/pianificazione.service';
import { Scheda } from '../../shared/scheda';

type Riga = VincoliFase & { id: number; descrizione: string; modificata: boolean };

/** Vincoli di pianificazione delle fasi salvate: quando si può iniziare, entro quando, chi e dopo quale fase. */
@Component({
  selector: 'app-commessa-vincoli',
  imports: [FormsModule, IonButton, IonText],
  styles: `
    .fase {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      align-items: flex-end;
      padding: 6px 0;
      border-bottom: 1px solid var(--ion-border-color, #ddd);
    }
    .fase strong {
      flex: 1 1 100%;
    }
    label {
      display: flex;
      flex-direction: column;
      font-size: 0.8rem;
      flex: 1 1 140px;
    }
    input,
    select {
      min-height: 32px;
      font: inherit;
    }
  `,
  template: `
    @if (righe().length) {
      <details data-testid="vincoli">
        <summary>Vincoli di pianificazione</summary>
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore-vincoli">{{ errore() }}</p></ion-text
          >
        }
        @for (r of righe(); track r.id) {
          <div class="fase" data-testid="vincoli-fase">
            <strong>{{ r.descrizione }}</strong>
            <label
              >Non prima del
              <input
                type="date"
                [(ngModel)]="r.nonPrimaDel"
                (ngModelChange)="r.modificata = true"
                [disabled]="!modificabile()"
                data-testid="vincolo-non-prima"
            /></label>
            <label
              >Entro il
              <input
                type="date"
                [(ngModel)]="r.entroIl"
                (ngModelChange)="r.modificata = true"
                [disabled]="!modificabile()"
                data-testid="vincolo-entro"
            /></label>
            <label
              >Preferenza
              <select
                [(ngModel)]="r.dipendentePreferitoId"
                (ngModelChange)="r.modificata = true"
                [disabled]="!modificabile()"
                data-testid="vincolo-preferito"
              >
                <option [ngValue]="null">Nessuna</option>
                @for (p of persone(); track p.id) {
                  <option [ngValue]="p.id">{{ p.nome }}</option>
                }
              </select></label
            >
            <label
              >Dopo la fase
              <select
                [(ngModel)]="r.dopoFaseId"
                (ngModelChange)="r.modificata = true"
                [disabled]="!modificabile()"
                data-testid="vincolo-dopo"
              >
                <option [ngValue]="null">Nessuna</option>
                @for (altra of righe(); track altra.id) {
                  @if (altra.id !== r.id) {
                    <option [ngValue]="altra.id">{{ altra.descrizione }}</option>
                  }
                }
              </select></label
            >
            @if (modificabile()) {
              <ion-button
                size="small"
                [disabled]="inCorso() || !r.modificata"
                (click)="salva(r)"
                data-testid="vincoli-salva"
                >Salva</ion-button
              >
            }
          </div>
        }
      </details>
    }
  `,
})
export class CommessaVincoliComponent extends Scheda {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly pianificazione = inject(PianificazioneService);

  readonly commessa = input.required<Commessa>();
  readonly aggiornata = output<Commessa>();

  readonly righe = signal<Riga[]>([]);
  readonly persone = signal<Persona[]>([]);

  constructor() {
    super();
    effect(() => {
      this.righe.set(
        this.commessa().fasi.map((f: Fase) => ({
          id: f.id,
          descrizione: f.descrizione,
          nonPrimaDel: f.nonPrimaDel,
          entroIl: f.entroIl,
          dipendentePreferitoId: f.dipendentePreferitoId,
          dopoFaseId: f.dopoFaseId,
          modificata: false,
        })),
      );
    });
    void this.leggiPersone();
  }

  modificabile(): boolean {
    const s = this.commessa().stato;
    return s !== 'Consegnata' && s !== 'Annullata';
  }

  private async leggiPersone(): Promise<void> {
    const oggi = oggiIso();
    try {
      this.persone.set((await this.pianificazione.occupazione(oggi, oggi)).persone);
    } catch {
      /* senza l'elenco restano gli altri vincoli */
    }
  }

  async salva(r: Riga): Promise<void> {
    const vincoli: VincoliFase = {
      nonPrimaDel: r.nonPrimaDel || null,
      entroIl: r.entroIl || null,
      dipendentePreferitoId: r.dipendentePreferitoId,
      dopoFaseId: r.dopoFaseId,
    };
    const url = this.azienda.url(`gestione/commesse/${this.commessa().id}/fasi/${r.id}/vincoli`);
    await this.esegui(async () => {
      this.aggiornata.emit(await firstValueFrom(this.http.put<Commessa>(url, vincoli)));
      await this.avvisa('Vincoli salvati');
    });
  }
}
