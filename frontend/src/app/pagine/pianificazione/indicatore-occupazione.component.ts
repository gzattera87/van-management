import { booleanAttribute, ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

import { numeroIt } from '../../core/formati';
import { livelloOccupazione } from '../../core/pianificazione.service';

export const SPIEGAZIONE_STIMA = 'Stima: alcuni lavori non hanno durata';

const ore = (minuti: number) => numeroIt(Math.round((minuti / 60) * 100) / 100);

/**
 * Occupazione di una giornata: barra colorata per livello e testo "ore pianificate/capienza", così il livello si
 * legge anche senza colori. L'asterisco segnala una stima (lavori senza durate previste).
 */
@Component({
  selector: 'app-occupazione',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    :host { display: flex; align-items: center; gap: 6px; font-size: 0.75rem; line-height: 1.2; min-width: 0; }
    :host(.compatto) { gap: 2px 4px; font-size: 0.7rem; flex-wrap: wrap; }
    .barra {
      position: relative; flex: 1 1 24px; min-width: 24px; height: 6px; border-radius: 3px;
      background: var(--ion-color-light-shade);
    }
    .pieno { position: absolute; inset: 0 auto 0 0; border-radius: 3px; background: var(--colore); }
    .pieno.con-registrate { opacity: 0.45; }
    .registrato { position: absolute; inset: 0 auto 0 0; border-radius: 3px; background: var(--colore); }
    .oltre .barra::after {
      content: ''; position: absolute; right: -3px; top: -3px; width: 4px; height: 12px; border-radius: 2px;
      background: var(--ion-color-danger);
    }
    .testo { white-space: nowrap; font-variant-numeric: tabular-nums; }
    .oltre .testo { color: var(--ion-color-danger); font-weight: 600; }
    .stima { cursor: help; }
    .contenitore { display: contents; }
  `,
  host: {
    '[class.compatto]': 'compatto()',
    '[attr.data-livello]': 'livello()',
    '[attr.title]': 'stima() ? spiegazioneStima : null',
    role: 'img',
    '[attr.aria-label]': 'descrizione()',
    'data-testid': 'occupazione',
  },
  template: `
    <span class="contenitore" [class]="livello()" [style.--colore]="colore()">
      <span class="barra" aria-hidden="true"><span class="pieno" [class.con-registrate]="registrati() > 0" [style.width.%]="percentuale()"></span>@if (registrati() > 0) {<span class="registrato" data-testid="barra-registrate" [style.width.%]="percentualeRegistrate()"></span>}</span>
      <span class="testo" aria-hidden="true">{{ testo() }}@if (stima()) {<span class="stima" [attr.title]="spiegazioneStima">*</span>}</span>
    </span>
  `,
})
export class IndicatoreOccupazioneComponent {
  readonly minuti = input.required<number>();
  readonly capienza = input.required<number>();
  readonly stima = input(false);
  /** Minuti già registrati (segmento pieno della barra, prima di quelli pianificati). */
  readonly registrati = input(0);
  /** Cosa misura la barra, per chi usa un lettore di schermo. */
  readonly nome = input('Occupazione');
  /** Variante stretta (celle della griglia, mese): senza "h". */
  readonly compatto = input(false, { transform: booleanAttribute });

  readonly spiegazioneStima = SPIEGAZIONE_STIMA;
  readonly livello = computed(() => livelloOccupazione(this.minuti() + this.registrati(), this.capienza()));
  readonly colore = computed(() => `var(--ion-color-${COLORI[this.livello()]})`);
  private readonly quota = (m: number) => {
    const c = this.capienza();
    if (m <= 0) return 0;
    return c <= 0 ? 100 : Math.min(100, (m / c) * 100);
  };
  readonly percentuale = computed(() => this.quota(this.minuti() + this.registrati()));
  readonly percentualeRegistrate = computed(() => this.quota(this.registrati()));
  /** "pianificate/capienza", oppure "registrate + pianificate/capienza" se ci sono ore registrate. */
  readonly testo = computed(() => {
    const parte = this.registrati() > 0 ? `${ore(this.registrati())} + ${ore(this.minuti())}` : ore(this.minuti());
    return `${parte}/${ore(this.capienza())}${this.compatto() ? '' : ' h'}`;
  });
  readonly descrizione = computed(() => {
    const registrate = this.registrati() > 0 ? `${ore(this.registrati())} ore registrate e ` : '';
    const base = `${this.nome()} ${registrate}${ore(this.minuti())} ore su ${ore(this.capienza())}, ${ETICHETTE[this.livello()]}`;
    return this.stima() ? `${base}. ${SPIEGAZIONE_STIMA}` : base;
  });
}

const COLORI = { libera: 'medium', parziale: 'primary', piena: 'success', oltre: 'danger' } as const;
const ETICHETTE = { libera: 'libera', parziale: 'parziale', piena: 'piena', oltre: 'oltre la capienza' } as const;
