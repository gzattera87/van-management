import { TestBed } from '@angular/core/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { routes } from '../app.routes';
import { AuthService } from './auth.service';
import { authGuard, aziendaDaLink, soloAmministratore } from './guards';
import { prendiInvitoInSospeso, salvaInvitoInSospeso } from './invito-in-sospeso';
import { Me } from './modelli';
import { SessioneService } from './sessione.service';
import { AziendaCorrenteService } from './azienda-corrente.service';

const esegui = (g: Function) => TestBed.runInInjectionContext(() => g({}, {}));

function config(autenticato: boolean, profilo: Me | null) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      { provide: AuthService, useValue: { pronto: Promise.resolve(), autenticato, esci: async () => undefined } },
      { provide: SessioneService, useValue: { me: Object.assign(() => profilo, { set: () => undefined }), carica: async () => profilo!, gestore: () => profilo?.gestorePiattaforma } },
    ],
  });
}
const profilo = (aziende: Me['aziende'], gestore = false): Me =>
  ({ id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: gestore, aziende });

describe('guard', () => {
  beforeEach(() => localStorage.clear());

  it('senza sessione porta al login', async () => {
    config(false, null);
    const r = (await esegui(authGuard)) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/login');
  });

  it('account senza aziende porta a "non abilitato"', async () => {
    config(true, profilo([]));
    const r = (await esegui(authGuard)) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/non-abilitato');
  });

  it('con un invito in sospeso riporta all\'invito, anche senza aziende, una volta sola', async () => {
    await salvaInvitoInSospeso('abc123');
    config(true, profilo([]));
    const router = TestBed.inject(Router);
    expect(router.serializeUrl((await esegui(authGuard)) as UrlTree)).toBe('/invito/abc123');
    expect(await prendiInvitoInSospeso()).toBeNull();
    expect(router.serializeUrl((await esegui(authGuard)) as UrlTree)).toBe('/non-abilitato');
  });

  it('senza sessione l\'invito in sospeso resta per dopo il login', async () => {
    await salvaInvitoInSospeso('abc123');
    config(false, null);
    expect(TestBed.inject(Router).serializeUrl((await esegui(authGuard)) as UrlTree)).toBe('/login');
    expect(await prendiInvitoInSospeso()).toBe('abc123');
  });

  it('account con un\'azienda entra', async () => {
    config(true, profilo([{ id: 1, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Operatore', registraOre: true, logoVersione: null }]));
    expect(await esegui(authGuard)).toBe(true);
  });

  it('link di una notifica: passa all\'azienda indicata e prosegue senza il parametro', async () => {
    config(true, profilo([
      { id: 1, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Operatore', registraOre: true, logoVersione: null },
      { id: 2, ragioneSociale: 'B', dipendenteId: 2, ruolo: 'Amministratore', registraOre: true, logoVersione: null },
    ]));
    const az = TestBed.inject(AziendaCorrenteService);
    await az.imposta(1);
    const router = TestBed.inject(Router);
    const link = (url: string) => TestBed.runInInjectionContext(() => aziendaDaLink({} as never, { url } as never));

    const r = (await link('/mese?azienda=2&anno=2025')) as UrlTree;
    expect(router.serializeUrl(r)).toBe('/mese?anno=2025');
    expect(az.aziendaId()).toBe(2);
    // Senza parametro si prosegue; un'azienda non propria è ignorata.
    expect(await link('/oggi')).toBe(true);
    expect(router.serializeUrl((await link('/oggi/nuovo?azienda=99')) as UrlTree)).toBe('/oggi/nuovo');
    expect(az.aziendaId()).toBe(2);
  });

  it('link di una notifica di un lavoro: apre Oggi nell\'azienda indicata alla data del lavoro', async () => {
    config(true, profilo([
      { id: 1, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Operatore', registraOre: true, logoVersione: null },
      { id: 2, ragioneSociale: 'B', dipendenteId: 2, ruolo: 'Operatore', registraOre: true, logoVersione: null },
    ]));
    const az = TestBed.inject(AziendaCorrenteService);
    await az.imposta(1);
    const r = (await TestBed.runInInjectionContext(() =>
      aziendaDaLink({} as never, { url: '/oggi?azienda=2&data=2027-01-05' } as never))) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/oggi?data=2027-01-05');
    expect(az.aziendaId()).toBe(2);
  });

  it('la Pianificazione è riservata all\'Amministratore, anche se non registra ore', async () => {
    const rotta = routes.flatMap((r) => r.children ?? []).find((r) => r.path === 'pianificazione')!;
    expect(rotta.canActivate).toEqual([soloAmministratore]);
    config(true, profilo([{ id: 1, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Amministratore', registraOre: false, logoVersione: null }]));
    await TestBed.inject(AziendaCorrenteService).imposta(1);
    expect(esegui(soloAmministratore)).toBe(true);
  });

  it('operatore su pagina amministrativa torna a Oggi', async () => {
    config(true, profilo([{ id: 1, ragioneSociale: 'A', dipendenteId: 1, ruolo: 'Operatore', registraOre: true, logoVersione: null }]));
    const az = TestBed.inject(AziendaCorrenteService);
    await az.imposta(1);
    const r = esegui(soloAmministratore) as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(r)).toBe('/oggi');
  });
});
