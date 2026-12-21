import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  CanActivateFn,
  Router,
  UrlTree,
  convertToParamMap,
  provideRouter,
} from '@angular/router';

import { AziendaCorrenteService } from './azienda-corrente.service';
import { importazionePermessa, soloAmministratore, soloGestione, soloOfficina } from './guards';
import type { Me, Ruolo } from './modelli';
import { SessioneService } from './sessione.service';

describe('pagine per ruolo', () => {
  async function accedi(ruolo: Ruolo, registraOre = true) {
    const me: Me = {
      id: 1,
      email: 'x@test.it',
      nomeVisualizzato: null,
      gestorePiattaforma: false,
      aziende: [{ id: 1, ragioneSociale: 'Officina', dipendenteId: 2, ruolo, registraOre, logoVersione: null }],
    };
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    TestBed.inject(SessioneService).me.set(me);
    await TestBed.inject(AziendaCorrenteService).inizializza(me);
  }

  /** `true`, oppure l'indirizzo a cui la guard rimanda. */
  function esito(guard: CanActivateFn, params: Record<string, string> = {}) {
    const route = { paramMap: convertToParamMap(params) } as ActivatedRouteSnapshot;
    const r = TestBed.runInInjectionContext(() => guard(route, {} as never));
    return r instanceof UrlTree ? TestBed.inject(Router).serializeUrl(r) : r;
  }

  const pagina = () => TestBed.inject(AziendaCorrenteService).paginaIniziale();

  it('Amministratore: apre la Gestione e può passare in Officina', async () => {
    await accedi('Amministratore');
    expect(pagina()).toBe('/gestione');
    expect(esito(soloAmministratore)).toBe(true);
    expect(esito(soloOfficina)).toBe(true);
    expect(esito(importazionePermessa, { anagrafica: 'dipendenti' })).toBe(true);
    expect(esito(importazionePermessa, { anagrafica: 'aliquote-iva' })).toBe(true);
    expect(esito(importazionePermessa, { anagrafica: 'tipi-lavorazione' })).toBe(true);
  });

  it('Amministratore che non registra ore: niente Officina', async () => {
    await accedi('Amministratore', false);
    expect(esito(soloOfficina)).toBe('/gestione');
  });

  it('Ufficio: Gestione senza dipendenti né impostazioni', async () => {
    await accedi('Ufficio');
    expect(pagina()).toBe('/gestione');
    expect(esito(soloGestione)).toBe(true);
    expect(esito(soloAmministratore)).toBe('/gestione');
    expect(esito(soloOfficina)).toBe('/gestione');
    expect(esito(importazionePermessa, { anagrafica: 'unita-misura' })).toBe(true);
    expect(esito(importazionePermessa, { anagrafica: 'dipendenti' })).toBe('/gestione');
    expect(esito(importazionePermessa, { anagrafica: 'aliquote-iva' })).toBe('/gestione');
    expect(esito(importazionePermessa, { anagrafica: 'tipi-lavorazione' })).toBe('/gestione');
    expect(esito(importazionePermessa, { anagrafica: 'categorie' })).toBe(true);
  });

  it('Operatore: ogni pagina di Gestione riporta in Officina', async () => {
    await accedi('Operatore');
    expect(pagina()).toBe('/officina');
    expect(esito(soloOfficina)).toBe(true);
    expect(esito(soloGestione)).toBe('/officina');
    expect(esito(soloAmministratore)).toBe('/officina');
    expect(esito(importazionePermessa, { anagrafica: 'unita-misura' })).toBe('/officina');
  });
});
