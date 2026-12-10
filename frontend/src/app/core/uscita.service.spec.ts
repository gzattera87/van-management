import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { AuthService } from './auth.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { CataloghiService } from './cataloghi.service';
import { ClientiService } from './clienti.service';
import { CodaService } from './coda.service';
import { DbLocaleService } from './db-locale.service';
import { NotificheService } from './notifiche.service';
import { CHIAVE_SBLOCCO, SbloccoService } from './sblocco.service';
import { SessioneService } from './sessione.service';
import { SincronizzazioneService } from './sincronizzazione.service';
import { UscitaService, avvisoNonInviati } from './uscita.service';

describe('UscitaService', () => {
  it('esce, rimuove la chiave di sblocco e resta bloccata fino al login', async () => {
    localStorage.setItem(CHIAVE_SBLOCCO, JSON.stringify({ uid: 'luca', credentialId: 'AQID' }));
    const passi: string[] = [];
    const passo = (nome: string) =>
      vi.fn(async () => {
        passi.push(`${nome}:${sblocco.bloccato() ? 'bloccata' : 'sbloccata'}`);
      });
    const auth = { utente: signal({ uid: 'luca' }), pronto: Promise.resolve(), esci: passo('auth') };
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: AziendaCorrenteService, useValue: { aziende: () => [{ id: 1 }], imposta: passo('azienda') } },
        { provide: CataloghiService, useValue: { svuota: vi.fn() } },
        { provide: ClientiService, useValue: { svuota: vi.fn() } },
        { provide: CodaService, useValue: { svuota: vi.fn(), contaTutti: async () => 2 } },
        { provide: DbLocaleService, useValue: { eliminaTutto: passo('database') } },
        { provide: NotificheService, useValue: { rimuoviDispositivo: passo('dispositivo') } },
        { provide: SessioneService, useValue: { svuota: vi.fn() } },
        { provide: SincronizzazioneService, useValue: { ferma: vi.fn() } },
        { provide: Router, useValue: { navigateByUrl: passo('login') } },
      ],
    });
    const sblocco: SbloccoService = TestBed.inject(SbloccoService);
    const uscita = TestBed.inject(UscitaService);

    expect(await uscita.contaNonInviati()).toBe(2);
    await uscita.esegui();

    expect(passi).toEqual([
      'dispositivo:bloccata',
      'auth:bloccata',
      'database:bloccata',
      'azienda:bloccata',
      'login:bloccata',
    ]);
    expect(localStorage.getItem(CHIAVE_SBLOCCO)).toBeNull();
    expect(sblocco.bloccato()).toBe(false);
  });

  it('scrive l’avviso al singolare e al plurale', () => {
    expect(avvisoNonInviati(1)).toBe('1 intervento non ancora inviato andrà perso');
    expect(avvisoNonInviati(2)).toBe('2 interventi non ancora inviati andranno persi');
  });
});
