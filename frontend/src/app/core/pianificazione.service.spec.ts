import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { AssegnazioneLavoro, LavoroPianificato, LavoroPianificatoInput } from './modelli';
import { giorniSettimana, lunediDi, perDipendente, perGiorno, PianificazioneService } from './pianificazione.service';

const base = `${environment.apiBase}/api/v1/aziende/5`;
const url = `${base}/admin/lavori-pianificati`;
const input: LavoroPianificatoInput = {
  data: '2026-12-14', oraInizio: '08:00:00', clienteId: 12, indirizzoClienteId: 41, dipendentiIds: [10], attivita: [], note: null,
};

describe('PianificazioneService', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    await TestBed.inject(AziendaCorrenteService).imposta(5);
  });

  afterEach(() => http.verify());

  it('elenca l\'intervallo con i soli filtri scelti', async () => {
    const s = TestBed.inject(PianificazioneService);
    const senza = s.elenco('2026-12-14', '2026-12-20', { dipendenteId: null, clienteId: null });
    const a = http.expectOne((r) => r.url === url);
    expect(a.request.params.keys().sort()).toEqual(['al', 'dal']);
    a.flush([]);
    await senza;

    const con = s.elenco('2026-12-14', '2026-12-20', { dipendenteId: 10, clienteId: 12 });
    const b = http.expectOne((r) => r.url === url);
    expect([b.request.params.get('dipendenteId'), b.request.params.get('clienteId')]).toEqual(['10', '12']);
    b.flush([]);
    await con;
  });

  it('crea, modifica, duplica, annulla, elimina e revoca il link', async () => {
    const s = TestBed.inject(PianificazioneService);
    const passi: [() => Promise<unknown>, string, string, unknown][] = [
      [() => s.crea(input), 'POST', url, input],
      [() => s.modifica(3, input), 'PUT', `${url}/3`, input],
      [() => s.duplica(3, '2026-12-21'), 'POST', `${url}/3/duplica`, { data: '2026-12-21' }],
      [() => s.annulla(3), 'POST', `${url}/3/annulla`, {}],
      [() => s.elimina(3), 'DELETE', `${url}/3`, null],
      [() => s.revocaCalendario(10), 'DELETE', `${base}/admin/dipendenti/10/calendario`, null],
    ];
    for (const [azione, metodo, indirizzo, corpo] of passi) {
      const fatto = azione();
      const r = http.expectOne(indirizzo);
      expect(r.request.method).toBe(metodo);
      expect(r.request.body).toEqual(corpo);
      r.flush(null);
      await fatto;
    }
  });
});

const assegnato = (dipendenteId: number, nome: string, cognome: string, stato: AssegnazioneLavoro['stato'] = 'DaFare'): AssegnazioneLavoro =>
  ({ dipendenteId, nome, cognome, stato, assente: false, interventoId: null });
const lavoro = (id: number, data: string, dipendenti: AssegnazioneLavoro[]): LavoroPianificato => ({
  id, data, oraInizio: null, clienteId: 1, clienteNome: 'Verdi', indirizzoClienteId: 2, indirizzo: 'Via Roma 1',
  indirizzoEtichetta: null, note: null, stato: 'Pianificato', minutiPrevisti: null, attivita: [], dipendenti,
});

describe('raggruppamento della settimana', () => {
  const giorni = giorniSettimana('2026-12-14');
  const luca = assegnato(10, 'Luca', 'Bianchi', 'Svolto');
  const marco = assegnato(11, 'Marco', 'Neri', 'NonSvolto');
  const lavori = [lavoro(1, '2026-12-14', [luca, marco]), lavoro(2, '2026-12-17', [marco])];

  it('la settimana va dal lunedì alla domenica', () => {
    expect([lunediDi('2026-12-14'), lunediDi('2026-12-17'), lunediDi('2026-12-20')]).toEqual(['2026-12-14', '2026-12-14', '2026-12-14']);
    expect([giorni.length, giorni[0], giorni[6]]).toEqual([7, '2026-12-14', '2026-12-20']);
  });

  it('per giorno: tutti i giorni, anche vuoti', () => {
    expect(perGiorno(lavori, giorni).map((g) => g.lavori.map((l) => l.id))).toEqual([[1], [], [], [2], [], [], []]);
  });

  it('per dipendente: una riga per persona in ordine di cognome, anche senza lavori, con il proprio stato', () => {
    const righe = perDipendente(lavori, [{ dipendenteId: 12, nome: 'Anna', cognome: 'Rossi' }], giorni);
    expect(righe.map((r) => r.persona.cognome)).toEqual(['Bianchi', 'Neri', 'Rossi']);
    expect(righe[0].celle.map((c) => c.voci.length)).toEqual([1, 0, 0, 0, 0, 0, 0]);
    expect(righe[1].celle[3].voci.map((v) => [v.lavoro.id, v.assegnazione.stato])).toEqual([[2, 'NonSvolto']]);
    expect(righe[0].celle[0].voci[0].assegnazione.stato).toBe('Svolto');
    expect(righe[2].celle.every((c) => !c.voci.length)).toBe(true);
  });

  it('con il filtro resta la sola riga del dipendente scelto', () => {
    expect(perDipendente(lavori, [], giorni, 11).map((r) => r.persona.dipendenteId)).toEqual([11]);
  });
});
