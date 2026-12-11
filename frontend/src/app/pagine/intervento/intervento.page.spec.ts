import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { NavController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AgendaService } from '../../core/agenda.service';
import { AssenzeService } from '../../core/assenze.service';
import { BozzaInterventoService } from '../../core/bozza-intervento.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { CodaService } from '../../core/coda.service';
import { ConnessioneService } from '../../core/connessione.service';
import { oggiIso } from '../../core/formati';
import { InterventiService } from '../../core/interventi.service';
import { NotificheService } from '../../core/notifiche.service';
import { InterventoPage } from './intervento.page';

const oggi = oggiIso();
const indirizzo = { id: 41, etichetta: null, indirizzoCompleto: 'Via Roma 1', latitudine: null, longitudine: null, noteAccesso: null, predefinito: true };
const lavoro = {
  lavoroId: 7, data: oggi, oraInizio: null, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41,
  indirizzo: 'Via Roma 1', indirizzoEtichetta: null, indirizzoCompleto: 'Via Roma 1', note: null, colleghi: [],
  stato: 'DaFare', interventoId: null,
  attivita: [
    { tipoAttivitaId: 1, nome: 'Potatura', minuti: 180, descrizione: null },
    { tipoAttivitaId: 2, nome: 'Sfalcio', minuti: null, descrizione: null },
  ],
};

describe('InterventoPage: registrazione da un lavoro pianificato', () => {
  const api = {
    crea: vi.fn(async () => ({ data: oggi, avvisi: [] })), suggerimenti: vi.fn(async () => { throw new Error('offline'); }),
    ultimoMezzo: () => null, ultimaVisita: async () => null, ricordaMezzoUsato: vi.fn(),
  };
  const bozza = { leggi: vi.fn(async () => null), salva: vi.fn(), scarta: vi.fn(async () => undefined) };
  const coda = { accoda: vi.fn(async () => undefined), modifica: vi.fn(async () => undefined), leggi: vi.fn() };
  const online = signal(true);
  let fixture: ComponentFixture<InterventoPage>;

  async function monta(query: Record<string, string>, data: Record<string, unknown> = {}) {
    await TestBed.configureTestingModule({
      imports: [InterventoPage],
      providers: [
        provideRouter([]), provideIonicAngular(),
        { provide: ActivatedRoute, useValue: { snapshot: { data, paramMap: convertToParamMap({}), queryParamMap: convertToParamMap(query) } } },
        { provide: AssenzeService, useValue: {} },
        { provide: AgendaService, useValue: { elenco: async () => ({ voci: [lavoro], datiDel: new Date() }) } },
        { provide: InterventiService, useValue: api },
        { provide: BozzaInterventoService, useValue: bozza },
        { provide: CodaService, useValue: coda },
        { provide: ConnessioneService, useValue: { online } },
        { provide: NotificheService, useValue: { proponiDopoIntervento: async () => undefined } },
        { provide: NavController, useValue: { navigateBack: vi.fn(async () => true), back: vi.fn() } },
        { provide: ToastController, useValue: { create: async () => ({ present: async () => undefined }) } },
        {
          provide: CataloghiService, useValue: {
            cataloghi: signal({ attivita: [{ id: 1, nome: 'Potatura' }, { id: 2, nome: 'Sfalcio' }], attrezzature: [], mezzi: [], passoMinuti: 15 }),
            carica: async () => undefined,
          },
        },
        { provide: ClientiService, useValue: { clienti: signal([{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo] }]), carica: async () => undefined } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(InterventoPage);
    const pagina = fixture.componentInstance;
    await pagina.ionViewWillEnter();
    return pagina;
  }

  beforeEach(() => {
    // jsdom non ha scrollTo, che ion-segment usa per mostrare la scelta attiva.
    HTMLElement.prototype.scrollTo = () => undefined;
    vi.clearAllMocks();
    online.set(true);
  });

  it('precompila cliente, indirizzo, attività e durate; senza durata resta da inserire', async () => {
    const p = await monta({ lavoro: '7', data: oggi });
    expect([p.data(), p.clienteId(), p.indirizzoId()]).toEqual([oggi, 12, 41]);
    expect(p.righe().map((r) => [r.tipoAttivitaId, r.minuti])).toEqual([[1, 180], [2, 0]]);
    p.mezzo.set('nessuno');
    expect(p.valido()).toBe(false);
    p.righe.update((r) => r.map((x) => ({ ...x, minuti: x.minuti || 60 })));
    expect(p.valido()).toBe(true);
    expect(api.crea).not.toHaveBeenCalled();
    expect(bozza.leggi).not.toHaveBeenCalled();
  });

  it('salvando invia il collegamento al lavoro e non tocca la bozza', async () => {
    const p = await monta({ lavoro: '7', data: oggi });
    p.mezzo.set('nessuno');
    p.righe.update((r) => r.map((x) => ({ ...x, minuti: 60 })));
    await p.salva();
    expect(api.crea).toHaveBeenCalledWith(expect.objectContaining({ lavoroPianificatoId: 7 }));
    expect(bozza.salva).not.toHaveBeenCalled();
    expect(bozza.scarta).not.toHaveBeenCalled();
  });

  it('senza rete l\'intervento va in coda con il collegamento', async () => {
    online.set(false);
    const p = await monta({ lavoro: '7', data: oggi });
    p.mezzo.set('nessuno');
    p.righe.update((r) => r.map((x) => ({ ...x, minuti: 60 })));
    await p.salva();
    expect(coda.accoda).toHaveBeenCalledWith(expect.objectContaining({ lavoroPianificatoId: 7 }), expect.any(String));
  });

  it('modificando un elemento in coda il collegamento resta', async () => {
    coda.leggi.mockResolvedValue({
      chiave: 'k', stato: 'DaInviare', errore: null,
      payload: {
        data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: null, kmManuali: null, note: null, attrezzature: [],
        attivita: [{ tipoAttivitaId: 1, minuti: 60, descrizione: null }], lavoroPianificatoId: 7, chiaveClient: 'k',
      },
    });
    const p = await monta({ coda: 'k' });
    await p.salva();
    expect(coda.modifica).toHaveBeenCalledWith('k', expect.objectContaining({ lavoroPianificatoId: 7 }));
  });

  it('cambiando cliente il collegamento non si invia', async () => {
    const p = await monta({ lavoro: '7', data: oggi });
    p.mezzo.set('nessuno');
    p.righe.update((r) => r.map((x) => ({ ...x, minuti: 60 })));
    p.clienteId.set(99);
    p.indirizzoId.set(1);
    await p.salva();
    expect(api.crea).toHaveBeenCalledWith(expect.not.objectContaining({ lavoroPianificatoId: expect.anything() }));
  });

  it('di un elemento in coda rifiutato si può togliere il collegamento', async () => {
    coda.leggi.mockResolvedValue({
      chiave: 'k', stato: 'DaCorreggere', errore: 'Lavoro non assegnato a questo dipendente',
      payload: {
        data: oggi, clienteId: 12, indirizzoClienteId: 41, mezzoId: null, kmManuali: null, note: null, attrezzature: [],
        attivita: [{ tipoAttivitaId: 1, minuti: 60, descrizione: null }], lavoroPianificatoId: 7, chiaveClient: 'k',
      },
    });
    const p = await monta({ coda: 'k' });
    p.togliCollegamento();
    await p.salva();
    expect(coda.modifica).toHaveBeenCalledWith('k', expect.not.objectContaining({ lavoroPianificatoId: expect.anything() }));
  });

  it('un lavoro non più disponibile non fa perdere la bozza salvata', async () => {
    const p = await monta({ lavoro: '999', data: oggi });
    p.clienteId.set(12);
    p.indirizzoId.set(41);
    p.mezzo.set('nessuno');
    p.righe.set([{ tipoAttivitaId: 1, minuti: 60, descrizione: '' }]);
    await p.salva();
    expect(bozza.scarta).not.toHaveBeenCalled();
  });

  const elemento = (testid: string) => {
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${testid}"]`);
  };

  it('senza la rotta del "+" le schede non compaiono', async () => {
    await monta({ data: oggi });
    expect(elemento('campo-data')).not.toBeNull();
    expect(elemento('scheda-attivita')).toBeNull();
    expect(elemento('scheda-assenza')).toBeNull();
  });

  it('dal "+" si apre su "Attività" e il titolo segue la scheda', async () => {
    const p = await monta({ data: oggi }, { schede: true });
    expect(elemento('scheda-attivita')).not.toBeNull();
    expect([p.scheda(), p.titolo()]).toEqual(['attivita', 'Nuovo intervento']);
    expect(elemento('salva')).not.toBeNull();

    p.scheda.set('assenza');
    expect(elemento('giorno-assenza')).not.toBeNull();
    expect(elemento('salva-assenza')).not.toBeNull();
    expect(elemento('campo-data')).toBeNull();
    expect(elemento('salva')).toBeNull();
    expect(p.titolo()).toBe('Nuova assenza');
  });

  it('cambiando scheda il cliente scelto resta', async () => {
    const p = await monta({ data: oggi }, { schede: true });
    p.scegliCliente({ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo] });
    p.scheda.set('assenza');
    expect(elemento('cliente-scelto')).toBeNull();
    p.scheda.set('attivita');
    expect(elemento('cliente-scelto')?.textContent).toContain('Giulia Verdi');
  });

  it('l\'assenza è del giorno di partenza e, salvata, si torna a quella giornata', async () => {
    const p = await monta({ data: '2026-01-07' }, { schede: true });
    p.data.set(oggi);
    expect(p.giornoAssenza()).toBe('2026-01-07');
    await p.assenzaSalvata({ ruolo: 'salvato', dato: [] });
    expect(TestBed.inject(NavController).navigateBack).toHaveBeenCalledWith(['/oggi'], { queryParams: { data: '2026-01-07' } });
  });

  it('un intervento qualunque non invia il collegamento', async () => {
    const p = await monta({});
    p.clienteId.set(12);
    p.indirizzoId.set(41);
    p.mezzo.set('nessuno');
    p.righe.set([{ tipoAttivitaId: 1, minuti: 60, descrizione: '' }]);
    await p.salva();
    expect(api.crea).toHaveBeenCalledWith(expect.not.objectContaining({ lavoroPianificatoId: expect.anything() }));
  });
});
