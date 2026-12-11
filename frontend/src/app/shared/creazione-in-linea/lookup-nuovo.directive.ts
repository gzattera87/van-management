import { Directive, booleanAttribute, inject, input, output } from '@angular/core';

import { CreazioneInLineaService, type TipoVoce, type VociCreate } from './creazione-in-linea.service';

/** Valore dell'opzione «+ Nuovo…»: gli id veri sono IDENTITY positivi. */
export const NUOVO = -1;

/**
 * Creazione in linea da un `ion-select`. L'ultima opzione è, solo per l'Amministratore:
 * `@if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }`
 * L'ospite usa `(scelto)` al posto di `(ionChange)` e non vede mai `NUOVO`.
 * Scelta «+ Nuovo…», il campo torna al valore di `[value]` e si apre la modale; salvata, `(creato)` dà la voce (per chi
 * tiene un proprio elenco) e `(scelto)` il suo id, aggiunto alla selezione se il campo è multiplo.
 */
@Directive({
  selector: 'ion-select[appLookupNuovo]',
  host: { '(ionChange)': 'cambia($event)' },
})
export class LookupNuovoDirective {
  private readonly creazione = inject(CreazioneInLineaService);

  readonly appLookupNuovo = input.required<TipoVoce>();
  readonly lookupProprieta = input<Record<string, unknown>>({});
  /** Gli stessi `[value]` e `[multiple]` dell'`ion-select`. */
  readonly value = input<unknown>(null);
  readonly multiple = input(false, { transform: booleanAttribute });

  readonly scelto = output<unknown>();
  readonly creato = output<VociCreate[TipoVoce]>();

  async cambia(ev: Event): Promise<void> {
    const select = ev.target as HTMLIonSelectElement;
    const valore: unknown = (ev as CustomEvent<{ value: unknown }>).detail.value;
    const altri = this.multiple() ? (valore as number[]).filter((x) => x !== NUOVO) : null;
    const chiesto = altri ? altri.length < (valore as number[]).length : valore === NUOVO;
    if (!chiesto) {
      this.scelto.emit(valore);
      return;
    }
    select.value = altri ?? this.value();
    // Nel multiplo le altre spunte date insieme a «+ Nuovo…» valgono anche se poi si annulla.
    if (altri) this.scelto.emit(altri);
    const voce = await this.creazione.crea(this.appLookupNuovo(), this.lookupProprieta());
    if (!voce) return;
    this.creato.emit(voce);
    this.scelto.emit(altri ? [...altri, voce.id] : voce.id);
  }
}
