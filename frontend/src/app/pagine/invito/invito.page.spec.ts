import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AuthService } from '../../core/auth.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { prendiInvitoInSospeso } from '../../core/invito-in-sospeso';
import type { AnteprimaInvito } from '../../core/modelli';
import { SbloccoService } from '../../core/sblocco.service';
import { SessioneService } from '../../core/sessione.service';

import { InvitoPage } from './invito.page';

const anteprima: AnteprimaInvito = {
  aziendaId: 3,
  ragioneSociale: 'Verde Brianza',
  nomeDipendente: 'Luca Bianchi',
  invitanteNome: 'Mario Rossi',
  scadeIl: '2026-12-18T09:00:00Z',
  giaCollegato: false,
};

describe('InvitoPage', () => {
  const api = { anteprimaInvito: vi.fn(), accettaInvito: vi.fn() };
  const sessione = { carica: vi.fn(() => Promise.resolve({})) };
  const azienda = { imposta: vi.fn(() => Promise.resolve()) };
  const bloccato = signal(false);
  const errore = (status: number, title = '') => new HttpErrorResponse({ status, error: { title } });

  async function monta(autenticato = true) {
    await TestBed.configureTestingModule({
      imports: [InvitoPage],
      providers: [
        provideIonicAngular(),
        provideRouter([]),
        { provide: AnagraficheService, useValue: api },
        { provide: AuthService, useValue: { pronto: Promise.resolve(), autenticato } },
        { provide: SessioneService, useValue: sessione },
        { provide: AziendaCorrenteService, useValue: azienda },
        { provide: SbloccoService, useValue: { bloccato } },
      ],
    }).compileComponents();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    const fixture = TestBed.createComponent(InvitoPage);
    fixture.componentRef.setInput('codice', 'abc');
    const el = fixture.nativeElement as HTMLElement;
    /** La pagina legge Preferences e l'API in modo asincrono: si aspetta l'esito, non un tempo fisso. */
    const quando = (verifica: () => void) =>
      vi.waitFor(() => {
        fixture.detectChanges();
        verifica();
      });
    fixture.detectChanges();
    const trova = (id: string) => el.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const testo = () => el.textContent!.replace(/\s+/g, ' ');
    return { trova, testo, naviga, quando };
  }

  beforeEach(async () => {
    vi.clearAllMocks();
    bloccato.set(false);
    await prendiInvitoInSospeso();
    api.anteprimaInvito.mockResolvedValue(anteprima);
  });

  it('senza sessione ricorda il codice e va al login', async () => {
    const { naviga, quando } = await monta(false);

    await quando(() => expect(naviga).toHaveBeenCalledWith('/login', { replaceUrl: true }));
    expect(api.anteprimaInvito).not.toHaveBeenCalled();
    expect(await prendiInvitoInSospeso()).toBe('abc');
  });

  it('attende lo sblocco biometrico prima di leggere l’invito', async () => {
    bloccato.set(true);
    const { quando, trova } = await monta();
    // Qui non c'è un esito da aspettare: si lascia alla pagina il tempo di leggere l'invito, se volesse farlo.
    await new Promise((r) => setTimeout(r, 50));
    expect(api.anteprimaInvito).not.toHaveBeenCalled();

    bloccato.set(false);

    await quando(() => expect(trova('accetta')).not.toBeNull());
    expect(api.anteprimaInvito).toHaveBeenCalledWith('abc');
  });

  it('mostra chi invita, l’azienda e il dipendente; Accetta entra nell’azienda', async () => {
    api.accettaInvito.mockResolvedValue({ aziendaId: 3 });
    const { trova, testo, naviga, quando } = await monta();
    await quando(() => expect(testo()).toContain('Mario Rossi ti invita in Verde Brianza come Luca Bianchi'));
    expect(testo()).toContain('Non sono io');

    trova('accetta')!.click();

    await quando(() => expect(naviga).toHaveBeenCalledWith('/', { replaceUrl: true }));
    expect(api.accettaInvito).toHaveBeenCalledWith('abc');
    expect(sessione.carica).toHaveBeenCalled();
    expect(azienda.imposta).toHaveBeenCalledWith(3);
  });

  it('"Non sono io" esce senza accettare', async () => {
    const { trova, naviga, quando } = await monta();
    await quando(() => expect(trova('rifiuta')).not.toBeNull());

    trova('rifiuta')!.click();

    await quando(() => expect(naviga).toHaveBeenCalledWith('/', { replaceUrl: true }));
    expect(api.accettaInvito).not.toHaveBeenCalled();
  });

  it('un invito non più valido (410) lo dice', async () => {
    api.anteprimaInvito.mockRejectedValue(errore(410));
    const { testo, trova, quando } = await monta();

    await quando(() => expect(testo()).toContain("Invito non più valido: chiedi un nuovo link all'amministratore"));
    expect(trova('accetta')).toBeNull();
  });

  it('un 409 mostra il motivo e lascia l’invito sullo schermo', async () => {
    api.accettaInvito.mockRejectedValue(errore(409, 'Email già usata'));
    const { trova, quando, naviga } = await monta();
    await quando(() => expect(trova('accetta')).not.toBeNull());

    trova('accetta')!.click();

    await quando(() => expect(trova('errore')?.textContent).toContain('Email già usata'));
    expect(trova('accetta')).not.toBeNull();
    expect(naviga).not.toHaveBeenCalled();
  });

  it('chi è già collegato vede "Apri" al posto di "Accetta"', async () => {
    api.anteprimaInvito.mockResolvedValue({ ...anteprima, giaCollegato: true });
    const { trova, quando } = await monta();
    await quando(() => expect(trova('apri')).not.toBeNull());
    expect(trova('accetta')).toBeNull();

    trova('apri')!.click();

    await quando(() => expect(azienda.imposta).toHaveBeenCalledWith(3));
    expect(api.accettaInvito).not.toHaveBeenCalled();
  });
});
