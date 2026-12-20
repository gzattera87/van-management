import { Component, computed, inject, input, signal } from '@angular/core';
import { LogoAziendaService } from '../../core/logo-azienda.service';

const LOGO_APP = 'icons/icon.svg';

/** Logo dell'azienda; quello dell'app se l'azienda non ne ha uno o se non si riesce a mostrarlo. */
@Component({
  selector: 'app-logo-azienda',
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
    }
    img {
      height: 28px;
      max-width: 96px;
      object-fit: contain;
    }
  `,
  template: ` <img
    [src]="sorgente()"
    [alt]="nome()"
    data-testid="logo-azienda"
    [attr.data-logo]="proprio() ? 'azienda' : 'app'"
    (error)="rotto.set(sorgente())"
  />`,
})
export class LogoAziendaComponent {
  private readonly loghi = inject(LogoAziendaService);

  readonly aziendaId = input<number | null>(null);
  readonly versione = input<string | null>(null);
  readonly nome = input('Allestimenti');

  /** Data URL che il browser non è riuscito a mostrare. */
  readonly rotto = signal<string | null>(null);
  private readonly segnale = computed(() => {
    const id = this.aziendaId();
    return id === null ? null : this.loghi.logo(id, this.versione());
  });
  readonly proprio = computed(() => {
    const dataUrl = this.segnale()?.() ?? null;
    return dataUrl === this.rotto() ? null : dataUrl;
  });
  readonly sorgente = computed(() => this.proprio() ?? LOGO_APP);
}
