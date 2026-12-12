import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { environment } from '../../environments/environment';
import { AgendaService } from './agenda.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { oggiIso, spostaGiorni } from './formati';
import { AgendaVoce } from './modelli';

const base = (azienda: number) => `${environment.apiBase}/api/v1/aziende/${azienda}`;
const voce = (lavoroId: number, data: string) => ({ lavoroId, data, clienteNome: 'Giulia Verdi' }) as AgendaVoce;

describe('AgendaService', () => {
  let http: HttpTestingController;
  let agenda: AgendaService;

  beforeEach(async () => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
    agenda = TestBed.inject(AgendaService);
  });

  afterEach(() => http.verify());

  const richiesta = (azienda = 5) => vi.waitFor(() => http.expectOne((r) => r.url === `${base(azienda)}/agenda`));
  const senzaRete = async (azienda = 5) => (await richiesta(azienda)).error(new ProgressEvent('error'), { status: 0 });

  it('elencoDi legge l\'agenda di un altro dipendente dall\'area amministrativa, senza copia locale', async () => {
    const p = agenda.elencoDi(9, '2026-12-17', '2026-12-18');
    const r = http.expectOne((x) => x.url === `${base(5)}/admin/agenda`);
    expect(r.request.params.get('dipendenteId')).toBe('9');
    expect(r.request.params.get('dal')).toBe('2026-12-17');
    expect(r.request.params.get('al')).toBe('2026-12-18');
    r.flush([voce(1, '2026-12-17')]);
    expect((await p).map((v) => v.lavoroId)).toEqual([1]);

    // Senza rete l'errore resta: non c'è copia locale per conto di altri.
    const offline = agenda.elencoDi(9, '2026-12-17');
    const rifiuto = expect(offline).rejects.toMatchObject({ status: 0 });
    http.expectOne((x) => x.url === `${base(5)}/admin/agenda`).error(new ProgressEvent('error'), { status: 0 });
    await rifiuto;
  });

  it('senza rete restituisce l\'ultima copia dell\'azienda con l\'ora dei dati', async () => {
    const online = agenda.elenco('2026-12-17', '2026-12-18');
    (await richiesta()).flush([voce(1, '2026-12-17'), voce(2, '2026-12-18')]);
    expect((await online).datiDel).toBeNull();

    const offline = agenda.elenco('2026-12-17');
    await senzaRete();
    const letto = await offline;
    expect(letto.voci.map((v) => v.lavoroId)).toEqual([1]);
    expect(letto.datiDel).toBeInstanceOf(Date);

    // Un'altra azienda non vede la copia della prima.
    await TestBed.inject(AziendaCorrenteService).imposta(6);
    const altra = agenda.elenco('2026-12-17');
    const rifiuto = expect(altra).rejects.toBeTruthy();
    await senzaRete(6);
    await rifiuto;
  });

  it('una giornata letta senza lavori sostituisce quella vecchia', async () => {
    const prima = agenda.elenco('2026-12-17');
    (await richiesta()).flush([voce(1, '2026-12-17')]);
    await prima;
    const annullato = agenda.elenco('2026-12-17');
    (await richiesta()).flush([]);
    await annullato;

    const offline = agenda.elenco('2026-12-17');
    await senzaRete();
    expect((await offline).voci).toEqual([]);
  });

  it('un errore del server non si maschera con la copia locale', async () => {
    const prima = agenda.elenco('2026-12-17');
    (await richiesta()).flush([voce(1, '2026-12-17')]);
    await prima;

    const dopo = agenda.elenco('2026-12-17');
    const rifiuto = expect(dopo).rejects.toMatchObject({ status: 500 });
    (await richiesta()).flush(null, { status: 500, statusText: 'Errore' });
    await rifiuto;
  });

  it('la sincronizzazione copre oggi e i 14 giorni successivi', async () => {
    const fatto = agenda.aggiornaCache();
    const r = await richiesta();
    expect([r.request.params.get('dal'), r.request.params.get('al')]).toEqual([oggiIso(), spostaGiorni(oggiIso(), 14)]);
    r.flush([]);
    await fatto;
  });

  it('scarica il file .ics e usa le rotte del collegamento al calendario', async () => {
    const file = agenda.ics(7);
    const a = http.expectOne(`${base(5)}/agenda/7/ics`);
    expect(a.request.responseType).toBe('blob');
    a.flush(new Blob(['BEGIN:VCALENDAR']));
    expect((await file).nome).toBe('lavoro-7.ics');

    const leggi = agenda.linkCalendario();
    http.expectOne(`${base(5)}/calendario`).flush({});
    await leggi;
    const rigenera = agenda.rigeneraCalendario();
    const b = http.expectOne(`${base(5)}/calendario/rigenera`);
    expect(b.request.method).toBe('POST');
    b.flush({});
    await rigenera;
  });
});
