import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { ClientiService } from './clienti.service';
import { DbLocaleService } from './db-locale.service';
import { ClienteOperatore, IndirizzoCliente } from './modelli';

const url = `${environment.apiBase}/api/v1/aziende/5/clienti`;
const indirizzo = {
  id: 41, etichetta: 'Casa al mare', indirizzoCompleto: 'Via Lungomare 3, 16039 Sestri Levante (GE)',
  latitudine: 44.27, longitudine: 9.39, noteAccesso: 'Chiavi dal vicino', predefinito: true,
};
const dati: ClienteOperatore[] = [{ id: 7, nome: 'Giulia Verdi', indirizzi: [indirizzo] }];

describe('ClientiService', () => {
  let http: HttpTestingController;
  let s: ClientiService;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    s = TestBed.inject(ClientiService);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  /** Attende che la richiesta parta (il servizio legge prima la copia in IndexedDB). */
  function attendi() {
    return vi.waitFor(() => http.expectOne((r) => r.method === 'GET' && r.url === url));
  }

  const locale = async () => (await TestBed.inject(DbLocaleService).db(5)).get('clienti', 'ultimo');

  it('rivalida con l\'ETag e usa la copia locale con 304 o senza rete', async () => {
    const primo = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    expect(await primo).toEqual(dati);

    const secondo = s.carica();
    const r2 = await attendi();
    expect(r2.request.headers.get('If-None-Match')).toBe('"v1"');
    r2.flush(null, { status: 304, statusText: 'Not Modified' });
    expect(await secondo).toEqual(dati);

    const offline = s.carica();
    (await attendi()).error(new ProgressEvent('error'), { status: 0 });
    expect(await offline).toEqual(dati);
    expect((await locale())!.dati).toEqual(dati);
  });

  it('un cliente suggerito è subito nell\'elenco locale e il prossimo caricamento rilegge tutto', async () => {
    const p = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    await p;

    const nuovo: ClienteOperatore = { id: 9, nome: 'Bar Centrale', indirizzi: [{ ...indirizzo, id: 50, etichetta: null }] };
    const suggerito = s.suggerisci('Bar Centrale', {
      etichetta: null, via: 'Piazza Duomo 1', cap: '20900', comune: 'Monza', provincia: 'MB', noteAccesso: null,
    });
    const post = http.expectOne((r) => r.method === 'POST' && r.url === url);
    expect(post.request.body.nome).toBe('Bar Centrale');
    post.flush(nuovo, { status: 201, statusText: 'Created' });
    await suggerito;
    expect(s.clienti()!.map((c) => c.nome)).toEqual(['Bar Centrale', 'Giulia Verdi']);

    const q = s.carica();
    const r = await attendi();
    expect(r.request.headers.has('If-None-Match')).toBe(false);
    r.flush([...dati, nuovo], { headers: { ETag: '"v2"' } });
    await q;

    s.svuota();
    expect(s.clienti()).toBeNull();
    await TestBed.inject(DbLocaleService).eliminaTutto([5]);
    expect(await locale()).toBeUndefined();
  });


  it('cliente e indirizzo creati dall\'Amministratore entrano nella copia locale senza dati fiscali', async () => {
    const p = s.carica();
    (await attendi()).flush(dati, { headers: { ETag: '"v1"' } });
    await p;

    const completo: IndirizzoCliente = {
      ...indirizzo, id: 60, etichetta: null, via: 'Piazza Duomo 1', cap: '20900', comune: 'Monza', provincia: 'MB',
      distanzaKm: 12, statoDistanza: 'Calcolata', distanzaCalcolataIl: null, attivo: true,
    };
    await s.aggiungiCliente({
      id: 9, tipo: 'Azienda', nome: 'Bar Centrale', partitaIva: '01234567890', codiceFiscale: null, codiceSdi: null,
      pec: null, email: null, telefono: null, note: null, addebitaTrasferta: true, daVerificare: false, attivo: true,
      indirizzi: [completo, { ...completo, id: 61, attivo: false }],
    });
    expect(s.clienti()!.map((c) => c.nome)).toEqual(['Bar Centrale', 'Giulia Verdi']);
    expect(s.clienti()![0].indirizzi.map((i) => i.id)).toEqual([60]);
    expect(s.clienti()![0]).not.toHaveProperty('partitaIva');
    expect(s.clienti()![0].indirizzi[0]).not.toHaveProperty('distanzaKm');

    await s.aggiungiIndirizzo(7, { ...completo, id: 62, predefinito: true });
    expect(s.clienti()![1].indirizzi.map((i) => [i.id, i.predefinito])).toEqual([[41, false], [62, true]]);
    expect((await locale())!.etag).toBeNull();
    expect((await locale())!.dati).toEqual(s.clienti());
  });
});
