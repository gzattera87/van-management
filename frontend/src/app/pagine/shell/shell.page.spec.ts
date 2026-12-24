import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { SbloccoService } from '../../core/sblocco.service';
import { SessioneService } from '../../core/sessione.service';
import { UscitaService } from '../../core/uscita.service';
import { CHIAVE_MENU_COMPRESSO, ShellPage } from './shell.page';

function monta(gestione = true) {
  TestBed.configureTestingModule({
    imports: [ShellPage],
    providers: [
      provideIonicAngular(),
      provideRouter([]),
      {
        provide: AziendaCorrenteService,
        useValue: {
          aziendaId: signal(1),
          corrente: signal(null),
          aziende: signal([]),
          piuAziende: signal(false),
          amministratore: signal(true),
          gestione: signal(gestione),
          officina: signal(false),
        },
      },
      { provide: SessioneService, useValue: { gestore: signal(false) } },
      { provide: SbloccoService, useValue: { disponibile: signal(false), attivo: signal(false) } },
      { provide: UscitaService, useValue: {} },
    ],
  });
  const fixture = TestBed.createComponent(ShellPage);
  fixture.detectChanges();
  return fixture;
}

describe('ShellPage: menu comprimibile', () => {
  beforeEach(() => localStorage.removeItem(CHIAVE_MENU_COMPRESSO));
  afterEach(() => localStorage.removeItem(CHIAVE_MENU_COMPRESSO));

  it('parte con il menu aperto', () => {
    expect(monta().componentInstance.menuCompresso()).toBe(false);
  });

  it('il pulsante comprime e riapre il menu e ricorda la scelta', () => {
    const fixture = monta();
    const shell = fixture.componentInstance;
    const pulsante = () =>
      (fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('[data-testid="comprimi-menu"]')!;

    pulsante().click();
    fixture.detectChanges();
    expect(shell.menuCompresso()).toBe(true);
    expect(localStorage.getItem(CHIAVE_MENU_COMPRESSO)).toBe('1');
    expect(pulsante().getAttribute('aria-label')).toBe('Riapri il menu laterale');

    pulsante().click();
    expect(shell.menuCompresso()).toBe(false);
    expect(localStorage.getItem(CHIAVE_MENU_COMPRESSO)).toBe('0');
  });

  it('rilegge la scelta salvata sul dispositivo', () => {
    localStorage.setItem(CHIAVE_MENU_COMPRESSO, '1');
    expect(monta().componentInstance.menuCompresso()).toBe(true);
  });
});

describe('ShellPage: voce Listini', () => {
  const voce = (gestione: boolean) =>
    (monta(gestione).nativeElement as HTMLElement).querySelector('[data-testid="menu-listini"]');

  it('c’è nell’area Gestione', () => {
    expect(voce(true)).not.toBeNull();
  });

  it('non c’è per l’Operatore', () => {
    expect(voce(false)).toBeNull();
  });
});
