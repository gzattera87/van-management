import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { AuthService } from './auth.service';
import { CHIAVE_SBLOCCO, SbloccoService } from './sblocco.service';

const ID = new Uint8Array([1, 2, 3, 250]);
const ID_BASE64 = 'AQID-g';

/** Risposta di `navigator.credentials.get` con i flag indicati (0x05 = presente e verificato). */
function asserzione(flag = 0x05, id = ID) {
  const dati = new Uint8Array(37);
  dati[32] = flag;
  return { rawId: id.buffer, response: { authenticatorData: dati.buffer } };
}

const annullata = () => Promise.reject(new DOMException('annullato', 'NotAllowedError'));

describe('SbloccoService', () => {
  const credentials = { create: vi.fn(), get: vi.fn() };
  const utente = signal<{ uid: string; email: string; displayName: string | null } | null>(null);
  let visibilita: DocumentVisibilityState = 'visible';

  const luca = { uid: 'luca', email: 'luca@test.it', displayName: 'Luca' };
  const salva = (uid = 'luca') =>
    localStorage.setItem(CHIAVE_SBLOCCO, JSON.stringify({ uid, credentialId: ID_BASE64 }));

  async function crea() {
    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: { utente, pronto: Promise.resolve() } }],
    });
    const s = TestBed.inject(SbloccoService);
    await Promise.resolve();
    return s;
  }

  function cambia(stato: DocumentVisibilityState) {
    visibilita = stato;
    document.dispatchEvent(new Event('visibilitychange'));
  }

  beforeEach(() => {
    localStorage.clear();
    utente.set(luca);
    visibilita = 'visible';
    credentials.create.mockReset();
    credentials.get.mockReset();
    Object.defineProperty(navigator, 'credentials', { value: credentials, configurable: true });
    Object.defineProperty(document, 'visibilityState', { get: () => visibilita, configurable: true });
  });

  afterEach(() => vi.useRealTimers());

  it('attivazione riuscita: salva la chiave senza bloccare l’app', async () => {
    credentials.create.mockResolvedValue({ rawId: ID.buffer });
    const s = await crea();
    expect(s.attivo()).toBe(false);
    expect(await s.attiva()).toBe(true);
    expect(JSON.parse(localStorage.getItem(CHIAVE_SBLOCCO)!)).toEqual({ uid: 'luca', credentialId: ID_BASE64 });
    expect(s.attivo()).toBe(true);
    expect(s.bloccato()).toBe(false);
    const opzioni = credentials.create.mock.calls[0][0].publicKey;
    expect(opzioni.authenticatorSelection.userVerification).toBe('required');
    expect(opzioni.authenticatorSelection.authenticatorAttachment).toBe('platform');
  });

  it('attivazione annullata: non salva nulla', async () => {
    credentials.create.mockImplementation(annullata);
    const s = await crea();
    expect(await s.attiva()).toBe(false);
    expect(localStorage.getItem(CHIAVE_SBLOCCO)).toBeNull();
    expect(s.attivo()).toBe(false);
  });

  it('un altro account sullo stesso dispositivo non è bloccato', async () => {
    salva('marco');
    const s = await crea();
    expect(s.attivo()).toBe(false);
    expect(s.bloccato()).toBe(false);
  });

  it('disattivazione: toglie la chiave', async () => {
    salva();
    const s = await crea();
    s.disattiva();
    expect(localStorage.getItem(CHIAVE_SBLOCCO)).toBeNull();
    expect(s.attivo()).toBe(false);
    expect(s.bloccato()).toBe(false);
  });

  it('con la chiave è bloccata già prima di conoscere l’utente', () => {
    salva();
    utente.set(null);
    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: { utente, pronto: new Promise<void>(() => undefined) } }],
    });
    expect(TestBed.inject(SbloccoService).bloccato()).toBe(true);
  });

  it('senza sessione rimuove la chiave e non blocca', async () => {
    salva();
    utente.set(null);
    const s = await crea();
    expect(localStorage.getItem(CHIAVE_SBLOCCO)).toBeNull();
    expect(s.bloccato()).toBe(false);
  });

  it('sblocca con la credenziale salvata e l’utente verificato', async () => {
    salva();
    credentials.get.mockResolvedValue(asserzione());
    const s = await crea();
    expect(s.bloccato()).toBe(true);
    expect(await s.sblocca(false)).toBe(true);
    expect(s.bloccato()).toBe(false);
    const opzioni = credentials.get.mock.calls[0][0].publicKey;
    expect(opzioni.userVerification).toBe('required');
    expect(Array.from(opzioni.allowCredentials[0].id)).toEqual(Array.from(ID));
  });

  it('un rifiuto del tentativo automatico è silenzioso, di quello manuale si segnala', async () => {
    salva();
    credentials.get.mockImplementation(annullata);
    const s = await crea();
    await s.sblocca(false);
    expect(s.bloccato()).toBe(true);
    expect(s.errore()).toBe(false);
    await s.sblocca(true);
    expect(s.errore()).toBe(true);
  });

  it.each([
    ['senza verifica dell’utente', asserzione(0x01)],
    ['con un’altra credenziale', asserzione(0x05, new Uint8Array([9]))],
  ])('resta bloccata %s', async (_caso, risposta) => {
    salva();
    credentials.get.mockResolvedValue(risposta);
    const s = await crea();
    expect(await s.sblocca(true)).toBe(false);
    expect(s.bloccato()).toBe(true);
    expect(s.errore()).toBe(true);
  });

  it('fa una sola richiesta alla volta', async () => {
    salva();
    let risolvi!: (v: unknown) => void;
    credentials.get.mockReturnValue(new Promise((r) => (risolvi = r)));
    const s = await crea();
    const prima = s.sblocca(false);
    expect(await s.sblocca(true)).toBe(false);
    risolvi(asserzione());
    expect(await prima).toBe(true);
    expect(credentials.get).toHaveBeenCalledTimes(1);
  });

  it.each([
    [2, false],
    [10, true],
  ])('dopo %i minuti in background bloccata = %s', async (minuti, bloccata) => {
    vi.useFakeTimers();
    salva();
    credentials.get.mockResolvedValue(asserzione());
    const s = await crea();
    await s.sblocca(false);
    cambia('hidden');
    vi.advanceTimersByTime(minuti * 60_000);
    cambia('visible');
    expect(s.bloccato()).toBe(bloccata);
  });

  it('senza sblocco attivo il background non blocca', async () => {
    vi.useFakeTimers();
    const s = await crea();
    cambia('hidden');
    vi.advanceTimersByTime(60 * 60_000);
    cambia('visible');
    expect(s.bloccato()).toBe(false);
  });
});
