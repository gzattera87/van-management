import { Component, effect, inject, input, signal } from '@angular/core';
import { IonText } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { messaggioErroreApi } from '../../core/errori';
import { dataIt } from '../../core/formati';
import { formatoMinuti } from '../../core/ore.service';

interface OreCommessa {
  minuti: number;
  fasi: { faseId: number | null; descrizione: string; minutiPrevisti: number; minuti: number }[];
  persone: { dipendenteId: number; nome: string; minuti: number }[];
  righe: { id: number; data: string; dipendente: string; fase: string | null; minuti: number; note: string | null }[];
}

/** Ore lavorate su una commessa, per fase e per persona, a confronto con le ore previste. Mai costi. */
@Component({
  selector: 'app-commessa-ore',
  imports: [IonText],
  styles: `
    table {
      border-collapse: collapse;
      width: 100%;
      margin: 8px 0 16px;
    }
    th,
    td {
      padding: 4px 8px;
      border-bottom: 1px solid var(--ion-color-light-shade);
      text-align: start;
    }
    .num {
      text-align: end;
    }
  `,
  template: `
    <h2>Ore lavorate</h2>
    @if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-ore">{{ errore() }}</p></ion-text
      >
    }
    @if (ore(); as o) {
      @if (o.righe.length) {
        <p data-testid="ore-totale">Totale: {{ formato(o.minuti) }}</p>
        <table>
          <thead>
            <tr>
              <th scope="col">Fase</th>
              <th scope="col" class="num">Previste</th>
              <th scope="col" class="num">Lavorate</th>
            </tr>
          </thead>
          <tbody>
            @for (f of o.fasi; track $index) {
              <tr data-testid="ore-fase">
                <td>{{ f.descrizione }}</td>
                <td class="num">{{ f.minutiPrevisti ? formato(f.minutiPrevisti) : '—' }}</td>
                <td class="num">{{ formato(f.minuti) }}</td>
              </tr>
            }
          </tbody>
        </table>
        <table>
          <thead>
            <tr>
              <th scope="col">Persona</th>
              <th scope="col" class="num">Ore</th>
            </tr>
          </thead>
          <tbody>
            @for (p of o.persone; track p.dipendenteId) {
              <tr data-testid="ore-persona">
                <td>{{ p.nome }}</td>
                <td class="num">{{ formato(p.minuti) }}</td>
              </tr>
            }
          </tbody>
        </table>
        <details>
          <summary>Registrazioni ({{ o.righe.length }})</summary>
          <table>
            <tbody>
              @for (r of o.righe; track r.id) {
                <tr>
                  <td>{{ data(r.data) }}</td>
                  <td>{{ r.dipendente }}</td>
                  <td>{{ r.fase ?? '' }}{{ r.note ? ' · ' + r.note : '' }}</td>
                  <td class="num">{{ formato(r.minuti) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </details>
      } @else {
        <p data-testid="nessuna-ora">Nessuna ora registrata su questa commessa.</p>
      }
    }
  `,
})
export class CommessaOreComponent {
  private readonly http = inject(HttpClient);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly commessaId = input.required<number>();
  readonly ore = signal<OreCommessa | null>(null);
  readonly errore = signal('');
  readonly formato = formatoMinuti;
  readonly data = dataIt;

  constructor() {
    effect(() => void this.carica(this.commessaId()));
  }

  private async carica(id: number): Promise<void> {
    this.errore.set('');
    try {
      this.ore.set(await firstValueFrom(this.http.get<OreCommessa>(this.azienda.url(`gestione/commesse/${id}/ore`))));
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }
}
