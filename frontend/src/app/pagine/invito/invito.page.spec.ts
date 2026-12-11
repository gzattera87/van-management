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
    const aggiorna = async () => {
      fixture.detectChanges();
      await new Promise((r) => setTimeout(r, 10));
      fixture.detectChanges();
    };
    await aggiorna();
    const trova = (id: string) => el.querySelector<HTMLElement>(`[data-testid="${id}"]`);
    const testo = () => el.textContent!.replace(/\s+/g, ' ');
    return { trova, testo, naviga, aggiorna };
  }

  beforeEach(async () => {
    vi.clearAllMocks();
    bloccato.set(false);
    await prendiInvitoInSospeso();
    api.anteprimaInvito.mockResolvedValue(anteprima);
  });

  it('senza sessione ricorda il codice e va al login', async () => {
    const { naviga } = await monta(false);

    expect(naviga).toHaveBeenCalledWith('/login', { replaceUrl: true });
    expect(api.anteprimaInvito).not.toHaveBeenCalled();
    expect(await prendiInvitoInSospeso()).toBe('abc');
  });

  it('attende lo sblocco biometrico prima di leggere l’invito', async () => {
    bloccato.set(true);
    const { aggiorna, trova } = await monta();
    expect(api.anteprimaInvito).not.toHaveBeenCalled();

    bloccato.set(false);
    await aggiorna();

    expect(api.anteprimaInvito).toHaveBeenCalledWith('abc');
    expect(trova('accetta')).not.toBeNull();
  });

  it('mostra chi invita, l’azienda e il dipendente; Accetta entra nell’azienda', async () => {
    api.accettaInvito.mockResolvedValue({ aziendaId: 3 });
    const { trova, testo, naviga, aggiorna } = await monta();
    expect(testo()).toContain('Mario Rossi ti invita in Verde Brianza come Luca Bianchi');
    expect(testo()).toContain('Non sono io');

    trova('accetta')!.click();
    await aggiorna();

    expect(api.accettaInvito).toHaveBeenCalledWith('abc');
    expect(sessione.carica).toHaveBeenCalled();
    expect(azienda.imposta).toHaveBeenCalledWith(3);
    expect(naviga).toHaveBeenCalledWith('/', { replaceUrl: true });
  });

  it('"Non sono io" esce senza accettare', async () => {
    const { trova, naviga, aggiorna } = await monta();

    trova('rifiuta')!.click();
    await aggiorna();

    expect(api.accettaInvito).not.toHaveBeenCalled();
    expect(naviga).toHaveBeenCalledWith('/', { replaceUrl: true });
  });

  it('un invito non più valido (410) lo dice', async () => {
    api.anteprimaInvito.mockRejectedValue(errore(410));
    const { testo, trova } = await monta();

    expect(testo()).toContain("Invito non più valido: chiedi un nuovo link all'amministratore");
    expect(trova('accetta')).toBeNull();
  });

  it('un 409 mostra il motivo e lascia l’invito sullo schermo', async () => {
    api.accettaInvito.mockRejectedValue(errore(409, 'Email già usata'));
    const { trova, aggiorna, naviga } = await monta();

    trova('accetta')!.click();
    await aggiorna();

    expect(trova('errore')?.textContent).toContain('Email già usata');
    expect(trova('accetta')).not.toBeNull();
    expect(naviga).not.toHaveBeenCalled();
  });

  it('chi è già collegato vede "Apri" al posto di "Accetta"', async () => {
    api.anteprimaInvito.mockResolvedValue({ ...anteprima, giaCollegato: true });
    const { trova, aggiorna } = await monta();
    expect(trova('accetta')).toBeNull();

    trova('apri')!.click();
    await aggiorna();

    expect(api.accettaInvito).not.toHaveBeenCalled();
    expect(azienda.imposta).toHaveBeenCalledWith(3);
  });
});
