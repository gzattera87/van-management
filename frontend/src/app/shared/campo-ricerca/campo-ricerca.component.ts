import { CdkConnectedOverlay, CdkOverlayOrigin } from '@angular/cdk/overlay';
import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  forwardRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

import { messaggioErroreApi } from '../../core/errori';

export interface Voce {
  id: number;
  etichetta: string;
}

let contatore = 0;

const FOCALIZZABILI = 'input, textarea, select, button, a[href], ion-select, ion-toggle, ion-button, [tabindex]';

/** Porta il cursore al controllo che segue nella stessa pagina (o form). */
export function focalizzaSuccessivo(da: HTMLElement): void {
  const radice = da.closest('form') ?? da.closest('.ion-page') ?? da.ownerDocument.body;
  const tutti = Array.from(radice.querySelectorAll<HTMLElement>(FOCALIZZABILI)).filter(
    (e) => e === da || (e.getAttribute('tabindex') !== '-1' && !e.hasAttribute('disabled') && !e.closest('[hidden]')),
  );
  tutti[tutti.indexOf(da) + 1]?.focus();
}

/**
 * Scelta di una voce con ricerca sul server, usabile con la sola tastiera: scrivendo si apre l'elenco, le frecce
 * scorrono, Invio sceglie e passa al campo successivo, Esc chiude.
 */
@Component({
  selector: 'app-campo-ricerca',
  imports: [CdkOverlayOrigin, CdkConnectedOverlay],
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => CampoRicercaComponent), multi: true }],
  template: `
    <label [for]="id" [class.solo-lettori]="nascondiEtichetta()">{{ etichetta() }}</label>
    <input
      #campo
      cdkOverlayOrigin
      #origine="cdkOverlayOrigin"
      type="text"
      role="combobox"
      autocomplete="off"
      aria-autocomplete="list"
      [id]="id"
      [value]="testo()"
      [placeholder]="suggerimento()"
      [disabled]="disabilitato()"
      [attr.aria-expanded]="aperto()"
      [attr.aria-controls]="aperto() ? id + '-elenco' : null"
      [attr.aria-activedescendant]="aperto() && attiva() >= 0 ? id + '-' + attiva() : null"
      (input)="scritto(campo.value)"
      (keydown)="tasto($event)"
      (blur)="lasciato()"
    />
    @if (errore()) {
      <p class="errore" role="alert">{{ errore() }}</p>
    }

    <ng-template
      cdkConnectedOverlay
      [cdkConnectedOverlayOrigin]="origine"
      [cdkConnectedOverlayOpen]="aperto()"
      [cdkConnectedOverlayWidth]="campo.offsetWidth"
    >
      <ul class="campo-ricerca-elenco" role="listbox" [id]="id + '-elenco'">
        @for (v of voci(); track v.id; let i = $index) {
          <!-- La tastiera agisce sul campo (aria-activedescendant): le opzioni non ricevono il focus. -->
          <!-- eslint-disable-next-line @angular-eslint/template/click-events-have-key-events, @angular-eslint/template/interactive-supports-focus -->
          <li
            role="option"
            [id]="id + '-' + i"
            [attr.aria-selected]="attiva() === i"
            data-testid="voce"
            (mousedown)="$event.preventDefault()"
            (click)="scegli(v)"
          >
            {{ v.etichetta }}
          </li>
        }
        @if (!voci().length && !cercando()) {
          <li class="vuoto" role="presentation">Nessun risultato</li>
        }
        @if (nuovo()) {
          <!-- eslint-disable-next-line @angular-eslint/template/click-events-have-key-events, @angular-eslint/template/interactive-supports-focus -->
          <li
            role="option"
            [id]="id + '-' + voci().length"
            [attr.aria-selected]="attiva() === voci().length"
            data-testid="voce-nuovo"
            (mousedown)="$event.preventDefault()"
            (click)="chiediNuovo()"
          >
            {{ nuovo() }}
          </li>
        }
      </ul>
    </ng-template>
  `,
  styles: `
    :host {
      display: block;
    }
    label {
      display: block;
      font-size: 0.85rem;
      margin-bottom: 4px;
    }
    input {
      width: 100%;
      padding: 10px;
      font: inherit;
      border-radius: 6px;
      border: 1px solid var(--ion-border-color, #bbb);
      background: var(--ion-background-color, #fff);
      color: var(--ion-text-color, #000);
    }
    label.solo-lettori {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip-path: inset(50%);
    }
    .errore {
      color: var(--ion-color-danger);
      margin: 4px 0;
    }
  `,
})
export class CampoRicercaComponent implements ControlValueAccessor {
  readonly etichetta = input.required<string>();
  readonly cerca = input.required<(q: string) => Promise<Voce[]>>();
  /** Testo della voce per crearne una nuova, es. "+ Nuovo…"; null = non offerta. */
  readonly nuovo = input<string | null>(null);
  /** Per le righe di una griglia: l'etichetta resta solo per chi usa un lettore di schermo. */
  readonly nascondiEtichetta = input(false);
  readonly suggerimento = input('');
  /** Il primo risultato è già evidenziato: basta Invio. */
  readonly primaAttiva = input(false);
  /** Attesa dopo l'ultimo tasto prima di interrogare il server (ms). */
  readonly ritardo = input(250);
  readonly scelta = output<Voce | null>();
  readonly nuovoRichiesto = output<string>();

  readonly id = `campo-ricerca-${++contatore}`;
  private readonly campo = viewChild.required<ElementRef<HTMLInputElement>>('campo');

  readonly valore = signal<Voce | null>(null);
  readonly testo = signal('');
  readonly voci = signal<Voce[]>([]);
  readonly attiva = signal(-1);
  readonly aperto = signal(false);
  readonly cercando = signal(false);
  readonly disabilitato = signal(false);
  readonly errore = signal('');
  private readonly opzioni = computed(() => this.voci().length + (this.nuovo() ? 1 : 0));

  private timer?: ReturnType<typeof setTimeout>;
  private numero = 0;
  private cambiato: (v: Voce | null) => void = () => undefined;
  private toccato: () => void = () => undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  writeValue(v: Voce | null): void {
    this.valore.set(v);
    this.testo.set(v?.etichetta ?? '');
  }
  registerOnChange(f: (v: Voce | null) => void): void {
    this.cambiato = f;
  }
  registerOnTouched(f: () => void): void {
    this.toccato = f;
  }
  setDisabledState(d: boolean): void {
    this.disabilitato.set(d);
  }

  scritto(testo: string): void {
    this.testo.set(testo);
    this.apri(testo, this.ritardo());
  }

  tasto(e: KeyboardEvent): void {
    switch (e.key) {
      case 'ArrowDown':
      case 'ArrowUp': {
        e.preventDefault();
        if (!this.aperto()) {
          this.apri('', 0);
          return;
        }
        const n = this.opzioni();
        const i = this.attiva();
        // Senza una voce attiva la freccia in su parte dall'ultima.
        if (n) this.attiva.set(e.key === 'ArrowDown' ? (i + 1) % n : i <= 0 ? n - 1 : i - 1);
        document.getElementById(`${this.id}-${this.attiva()}`)?.scrollIntoView?.({ block: 'nearest' });
        return;
      }
      case 'Enter': {
        if (!this.aperto()) return;
        e.preventDefault(); // non invia il form
        const i = this.attiva();
        if (i < 0) return;
        const voce = this.voci()[i];
        if (voce) {
          this.scegli(voce);
          focalizzaSuccessivo(this.campo().nativeElement);
        } else this.chiediNuovo();
        return;
      }
      case 'Escape':
        if (!this.aperto()) return;
        e.preventDefault();
        e.stopPropagation(); // non chiude anche la finestra che contiene il campo
        this.chiudi();
        this.testo.set(this.valore()?.etichetta ?? '');
        return;
      case 'Tab':
        this.chiudi();
    }
  }

  scegli(v: Voce): void {
    this.chiudi();
    this.imposta(v);
  }

  chiediNuovo(): void {
    const testo = this.testo().trim();
    this.chiudi();
    this.testo.set(this.valore()?.etichetta ?? '');
    this.nuovoRichiesto.emit(testo);
  }

  /** Testo cancellato = nessuna scelta; testo lasciato a metà = resta la scelta di prima. */
  lasciato(): void {
    this.chiudi();
    if (!this.testo().trim() && this.valore()) this.imposta(null);
    else this.testo.set(this.valore()?.etichetta ?? '');
    this.toccato();
  }

  private imposta(v: Voce | null): void {
    this.valore.set(v);
    this.testo.set(v?.etichetta ?? '');
    this.cambiato(v);
    this.scelta.emit(v);
  }

  private apri(testo: string, ritardo: number): void {
    clearTimeout(this.timer);
    const numero = ++this.numero;
    this.aperto.set(true);
    this.attiva.set(-1);
    this.voci.set([]);
    this.cercando.set(true);
    this.errore.set('');
    this.timer = setTimeout(async () => {
      try {
        const voci = await this.cerca()(testo.trim());
        if (numero !== this.numero) return;
        this.voci.set(voci);
        if (this.primaAttiva() && this.opzioni()) this.attiva.set(0);
      } catch (e) {
        if (numero !== this.numero) return;
        this.errore.set(messaggioErroreApi(e));
      }
      this.cercando.set(false);
    }, ritardo);
  }

  private chiudi(): void {
    clearTimeout(this.timer);
    this.numero++;
    this.aperto.set(false);
    this.attiva.set(-1);
  }
}
