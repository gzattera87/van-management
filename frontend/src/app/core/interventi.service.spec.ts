import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { durata, oggiIso, spostaGiorni } from './formati';
import { AdminInterventiService, daAdmin, GIORNI_CACHE, InterventiService, ProposteService } from './interventi.service';
import { Intervento, InterventoAdmin, InterventoInput } from './modelli';

const base = `${environment.apiBase}/api/v1/aziende/5`;
const input: InterventoInput = {
  data: '2026-12-09', clienteId: 12, indirizzoClienteId: 41, mezzoId: 2, kmManuali: null, note: null,
  attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }], attrezzature: [],
};
const salvato = (mezzoId: number | null): Intervento => ({
  id: 3, data: '2026-12-09', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 12',
  indirizzoEtichetta: null, mezzoId, mezzoNome: null, kmManuali: null, note: null, minutiTotali: 120,
  attivita: [], attrezzature: [], avvisi: [],
});

describe('InterventiService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('legge il giorno e il riepilogo del mese dell\'azienda corrente', async () => {
    const s = TestBed.inject(InterventiService);
    const giorno = s.elenco('2026-12-09');
    http.expectOne(`${base}/interventi?dal=2026-12-09&al=2026-12-09`).flush([]);
    expect(await giorno).toEqual([]);

    const mese = s.riepilogoMese(2026, 11);
    http.expectOne(`${base}/interventi/riepilogo-mese?anno=2026&mese=11`).flush({ giorni: [], minutiTotali: 0 });
    expect((await mese).minutiTotali).toBe(0);
  });

  it('ricorda l\'ultimo mezzo usato, anche "nessuno"', async () => {
    const s = TestBed.inject(InterventiService);
    expect(s.ultimoMezzo()).toBeUndefined();

    const c = s.crea(input);
    http.expectOne((r) => r.method === 'POST' && r.url === `${base}/interventi`).flush(salvato(2));
    await c;
    expect(s.ultimoMezzo()).toBe(2);

    const m = s.modifica(3, { ...input, mezzoId: null });
    http.expectOne((r) => r.method === 'PUT' && r.url === `${base}/interventi/3`).flush(salvato(null));
    await m;
    expect(s.ultimoMezzo()).toBeNull();
  });

  it('suggerimenti in cache per la sessione, riletti dopo un salvataggio', async () => {
    const s = TestBed.inject(InterventiService);
    const vuoti = { indirizziRecenti: [], attivitaFrequenti: [1], attrezzatureFrequenti: [], ultimoMezzoId: 2 };
    const primo = s.suggerimenti();
    http.expectOne(`${base}/interventi/suggerimenti`).flush(vuoti);
    expect((await primo).attivitaFrequenti).toEqual([1]);
    expect(await s.suggerimenti()).toEqual(vuoti);
    http.expectNone(`${base}/interventi/suggerimenti`);

    const c = s.crea(input);
    http.expectOne((r) => r.method === 'POST' && r.url === `${base}/interventi`).flush(salvato(2));
    await c;
    const dopo = s.suggerimenti();
    http.expectOne(`${base}/interventi/suggerimenti`).flush({ ...vuoti, attivitaFrequenti: [1, 2] });
    expect((await dopo).attivitaFrequenti).toEqual([1, 2]);
  });

  it('ultima visita: null se il server risponde 204', async () => {
    const s = TestBed.inject(InterventiService);
    const nessuna = s.ultimaVisita(41);
    http.expectOne(`${base}/interventi/ultima-visita?indirizzoClienteId=41`).flush(null, { status: 204, statusText: 'No Content' });
    expect(await nessuna).toBeNull();

    const una = s.ultimaVisita(41);
    http.expectOne(`${base}/interventi/ultima-visita?indirizzoClienteId=41`).flush(salvato(2));
    expect((await una)!.id).toBe(3);
  });

  it('copia giornata e proposte', async () => {
    const s = TestBed.inject(InterventiService);
    const copia = s.copiaGiornata('2026-12-08', '2026-12-09');
    const req = http.expectOne(`${base}/interventi/copia-giornata`);
    expect(req.request.body).toEqual({ daData: '2026-12-08', aData: '2026-12-09' });
    req.flush({ creati: 3 });
    expect(await copia).toBe(3);

    const p = TestBed.inject(ProposteService);
    const elenco = p.elenco('2026-12-09');
    http.expectOne(`${base}/proposte?data=2026-12-09`).flush([]);
    await elenco;
    const conferma = p.conferma(7);
    const c = http.expectOne(`${base}/proposte/7/conferma`);
    expect(c.request.body).toEqual({});
    c.flush(salvato(null));
    await conferma;
    const modificata = p.conferma(8, [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }]);
    const m = http.expectOne(`${base}/proposte/8/conferma`);
    expect(m.request.body).toEqual({ attivita: [{ tipoAttivitaId: 1, minuti: 120, descrizione: null }] });
    m.flush(salvato(null));
    await modificata;
    const ignora = p.ignora(9);
    http.expectOne((r) => r.method === 'POST' && r.url === `${base}/proposte/9/ignora`).flush(null, { status: 204, statusText: 'No Content' });
    await ignora;
  });

  it('senza rete legge le giornate delle ultime 4 settimane dalla copia locale', async () => {
    const s = TestBed.inject(InterventiService);
    const oggi = oggiIso();
    const ieri = spostaGiorni(oggi, -1);
    const dal = spostaGiorni(oggi, -(GIORNI_CACHE - 1));

    // Sincronizzazione: 28 giorni, anche quelli vuoti.
    const sync = s.aggiornaCache();
    http.expectOne(`${base}/interventi?dal=${dal}&al=${oggi}`).flush([{ ...salvato(2), data: ieri }]);
    await sync;

    const offline = s.elenco(ieri);
    (await vi.waitFor(() => http.expectOne(`${base}/interventi?dal=${ieri}&al=${ieri}`))).error(new ProgressEvent('error'), { status: 0 });
    expect((await offline).map((i) => i.id)).toEqual([3]);

    const vuoto = s.elenco(oggi);
    http.expectOne(`${base}/interventi?dal=${oggi}&al=${oggi}`).error(new ProgressEvent('error'), { status: 0 });
    expect(await vuoto).toEqual([]);

    const dettaglio = s.leggi(3);
    http.expectOne(`${base}/interventi/3`).error(new ProgressEvent('error'), { status: 0 });
    expect((await dettaglio).clienteNome).toBe('Giulia Verdi');

    // Giornata più vecchia di 4 settimane: non c'è copia locale, l'errore resta.
    const vecchio = spostaGiorni(dal, -1);
    const fuori = s.elenco(vecchio);
    http.expectOne(`${base}/interventi?dal=${vecchio}&al=${vecchio}`).error(new ProgressEvent('error'), { status: 0 });
    await expect(fuori).rejects.toMatchObject({ status: 0 });
  });

  it('filtri amministrativi solo se valorizzati', async () => {
    const s = TestBed.inject(AdminInterventiService);
    const p = s.elenco({ anno: 2026, mese: 11, clienteId: 7, dipendenteId: null, anomalie: false });
    http.expectOne(`${base}/admin/interventi?anno=2026&mese=11&clienteId=7`).flush({ elementi: [] });
    await p;
  });
});

describe('giornata di un altro dipendente', () => {
  it('legge dall\'area amministrativa', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
    const p = TestBed.inject(AdminInterventiService).giornata(9, '2026-12-11');
    const r = http.expectOne((x) => x.url === `${base}/admin/interventi/giornata`);
    expect(r.request.params.get('dipendenteId')).toBe('9');
    expect(r.request.params.get('data')).toBe('2026-12-11');
    r.flush([{ id: 1 }]);
    expect(await p).toEqual([{ id: 1 }] as InterventoAdmin[]);
    http.verify();
  });

  it('daAdmin tiene i campi dell\'intervento e scarta tariffe, costi e importi', () => {
    const admin = {
      id: 3, data: '2026-12-11', dipendenteId: 9, dipendenteNome: 'Luca Bianchi', clienteId: 1, clienteNome: 'Giulia Verdi',
      indirizzoClienteId: 2, indirizzo: 'Via Roma 12', indirizzoEtichetta: 'Villa', mezzoId: 4, mezzoNome: 'Furgone', kmManuali: null,
      note: 'Siepe', minutiTotali: 210, kmTrasferta: 12.4, costoKmApplicato: 0.45, distanzaMancante: false, importoManodopera: 112,
      importoAttrezzature: 20, importoTrasferta: 5.58, importoTotale: 137.58, creatoDaId: 1, modificatoDaId: 1, modificatoIl: 'x',
      attivita: [{ tipoAttivitaId: 6, nome: 'Tosatura', minuti: 120, descrizione: null, tariffaApplicata: 32, importo: 64 }],
      attrezzature: [{ attrezzaturaId: 7, nome: 'Decespugliatore', unitaMisura: 'h', quantita: 2, tipoCostoApplicato: 'Orario', costoApplicato: 5, importo: 10 }],
      avvisi: ['oltre-10-ore'],
    } as unknown as InterventoAdmin;
    const i = daAdmin(admin);
    expect(i).toMatchObject({ id: 3, clienteNome: 'Giulia Verdi', minutiTotali: 210, avvisi: ['oltre-10-ore'] });
    expect(i.attivita).toEqual([{ tipoAttivitaId: 6, nome: 'Tosatura', minuti: 120, descrizione: null }]);
    expect(i.attrezzature).toEqual([{ attrezzaturaId: 7, nome: 'Decespugliatore', unitaMisura: 'h', quantita: 2 }]);
    const testo = JSON.stringify(i).toLowerCase();
    for (const vietata of ['tariffa', 'costo', 'importo', 'dipendente']) expect(testo).not.toContain(vietata);
  });
});

describe('formati', () => {
  it('durate come "2 h 30"', () => {
    expect(durata(150)).toBe('2 h 30');
    expect(durata(120)).toBe('2 h');
    expect(durata(45)).toBe('45 min');
    expect(durata(65)).toBe('1 h 05');
  });

  it('sposta i giorni attraverso i mesi', () => {
    expect(spostaGiorni('2026-12-01', -1)).toBe('2026-11-30');
    expect(spostaGiorni('2026-12-31', 1)).toBe('2027-01-01');
  });
});
