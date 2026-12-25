import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { ArticoliService } from '../core/articoli.service';
import { euro } from '../core/formati';
import type { ArticoloSimile } from '../core/modelli';

/** Quanto si aspetta dopo l'ultima battuta prima di cercare. */
export const ATTESA_SIMILI_MS = 300;

/**
 * Mentre si scrive un nuovo articolo mostra quelli dal nome simile. Avvisa e basta: si salva comunque, e una ricerca
 * fallita non mostra nulla. Ogni voce si apre in un'altra scheda del browser, per non perdere i dati inseriti.
 */
@Component({
  selector: 'app-articoli-simili',
  imports: [RouterLink],
  template: `
    @if (simili().length) {
      <div class="simili" role="status" data-testid="articoli-simili">
        <p><strong>Ci sono articoli simili.</strong> Controlla di non crearne un doppione:</p>
        <ul>
          @for (s of simili(); track s.id) {
            <li data-testid="articolo-simile">
              <a [routerLink]="['/gestione/articoli', s.id]" target="_blank" rel="noopener">
                {{ s.codice }} · {{ s.descrizione }}
              </a>
              <span>
                {{ s.categoria ?? 'Senza categoria' }} · {{ prezzo(s.prezzoListino)
                }}{{ s.attivo ? '' : ' · Disattivato' }}
              </span>
            </li>
          }
        </ul>
      </div>
    }
  `,
  styles: `
    .simili {
      padding: 12px;
      margin: 12px 0;
      border-radius: 8px;
      border: 1px solid var(--ion-color-warning);
    }
    ul {
      list-style: none;
      padding: 0;
      margin: 0;
    }
    li {
      display: flex;
      flex-wrap: wrap;
      gap: 4px 12px;
      padding: 4px 0;
    }
    a {
      overflow-wrap: anywhere;
    }
  `,
})
export class ArticoliSimiliComponent {
  private readonly api = inject(ArticoliService);

  readonly descrizione = input.required<string>();
  readonly simili = signal<ArticoloSimile[]>([]);
  readonly prezzo = euro;

  constructor() {
    effect((alCambio) => {
      const testo = this.descrizione().trim();
      // Il server ignora le parole di meno di 3 caratteri: sotto quella soglia non c'è nulla da chiedere.
      if (testo.length < 3) {
        this.simili.set([]);
        return;
      }
      let superata = false;
      const attesa = setTimeout(async () => {
        const trovati = await this.api.simili(testo).catch(() => []);
        // Una risposta arrivata quando il testo è già cambiato si scarta.
        if (!superata) this.simili.set(trovati);
      }, ATTESA_SIMILI_MS);
      alCambio(() => {
        superata = true;
        clearTimeout(attesa);
      });
    });
  }
}
