import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AlertController, ModalController, NavController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AgendaService } from '../../core/agenda.service';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { AssenzeService } from '../../core/assenze.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { BozzaInterventoService } from '../../core/bozza-intervento.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { CodaService } from '../../core/coda.service';
import { ConnessioneService } from '../../core/connessione.service';
import { oggiIso } from '../../core/formati';
import { AdminInterventiService, InterventiService } from '../../core/interventi.service';
import { NotificheService } from '../../core/notifiche.service';
import { PersoneService } from '../../core/persone.service';
import { CreazioneInLineaService } from '../../shared/creazione-in-linea/creazione-in-linea.service';
import { NUOVO } from '../../shared/creazione-in-linea/lookup-nuovo.directive';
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
  const amministratore = signal(false);
  const persone = [{ id: 1, nome: 'Anna Neri (io)' }, { id: 2, nome: 'Luca Bianchi' }, { id: 3, nome: 'Marco Verdi' }];
  const adminApi = {
    crea: vi.fn(async () => ({ id: 70, data: oggi, avvisi: [], dipendenteId: 2, attivita: [], attrezzature: [] })),
    modifica: vi.fn(async () => ({ id: 70, data: oggi, avvisi: [], dipendenteId: 2, attivita: [], attrezzature: [] })),
    leggi: vi.fn(async () => ({
      id: 70, data: oggi, clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41, indirizzo: 'Via Roma 1', indirizzoEtichetta: null,
      mezzoId: null, mezzoNome: null, kmManuali: null, note: null, minutiTotali: 60, avvisi: [], dipendenteId: 2, dipendenteNome: 'Luca Bianchi',
      attivita: [{ tipoAttivitaId: 1, nome: 'Potatura', minuti: 60, descrizione: null, tariffaApplicata: 30, importo: 30 }], attrezzature: [],
    })),
    elimina: vi.fn(async () => undefined),
  };
  const elencoDi = vi.fn(async () => [lavoro]);
  const crea = vi.fn();
  const toast = { create: vi.fn(async () => ({ present: async () => undefined })) };
  const modali = { create: vi.fn() };
  const cataloghi = signal({
    attivita: [{ id: 1, nome: 'Potatura' }, { id: 2, nome: 'Sfalcio' }],
    attrezzature: [] as { id: number; nome: string; tipoCosto: 'Orario'; unitaMisura: string }[],
    mezzi: [] as { id: number; nome: string; targa: null }[],
    passoMinuti: 15,
  });
  const clienti = signal([{ id: 12, nome: 'Giulia Verdi', indirizzi: [indirizzo] }]);
  const catalogoIniziale = cataloghi();
  const clientiIniziali = clienti();
  let fixture: ComponentFixture<InterventoPage>;

  async function monta(query: Record<string, string>, data: Record<string, unknown> = {}, creazioneVera = false, id?: string) {
    await TestBed.configureTestingModule({
      imports: [InterventoPage],
      providers: [
        provideRouter([]), provideIonicAngular(),
        { provide: ActivatedRoute, useValue: { snapshot: { data, paramMap: convertToParamMap(id ? { id } : {}), queryParamMap: convertToParamMap(query) } } },
        { provide: AssenzeService, useValue: {} },
        { provide: AgendaService, useValue: { elenco: async () => ({ voci: [lavoro], datiDel: new Date() }), elencoDi } },
        { provide: AdminInterventiService, useValue: adminApi },
        { provide: PersoneService, useValue: { elenco: async () => persone } },
        { provide: InterventiService, useValue: api },
        { provide: BozzaInterventoService, useValue: bozza },
        { provide: CodaService, useValue: coda },
        { provide: ConnessioneService, useValue: { online } },
        { provide: NotificheService, useValue: { proponiDopoIntervento: async () => undefined } },
        { provide: NavController, useValue: { navigateBack: vi.fn(async () => true), back: vi.fn() } },
        { provide: ToastController, useValue: toast },
        { provide: ModalController, useValue: modali },
        { provide: AziendaCorrenteService, useValue: { amministratore, corrente: signal({ dipendenteId: 1 }) } },
        { provide: AnagraficheService, useValue: {} },
        { provide: CataloghiService, useValue: { cataloghi, carica: async () => undefined } },
        { provide: ClientiService, useValue: { clienti, carica: async () => undefined } },
        ...(creazioneVera ? [] : [{ provide: CreazioneInLineaService, useValue: { crea } }]),
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(InterventoPage);
    const pagina = fixture.componentInstance;
    await pagina.ionViewWillEnter();
    return pagina;
  }

  beforeEach(() => {
    // jsdom non ha scrollTo, che ion-segment usa per mostrare la scelta attiva, né scrollIntoView (chip attività).
    HTMLElement.prototype.scrollTo = () => undefined;
    // Su Element, non su HTMLElement: coprirebbe il mock che la pianificazione mette lì (i file condividono l'ambiente).
    Element.prototype.scrollIntoView = () => undefined;
    vi.clearAllMocks();
    online.set(true);
    amministratore.set(false);
    cataloghi.set(catalogoIniziale);
    clienti.set(clientiIniziali);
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


  describe('per conto di un\'altra persona (Amministratore)', () => {
    const compila = (p: InterventoPage) => {
      p.clienteId.set(12);
      p.indirizzoId.set(41);
      p.mezzo.set('nessuno');
      p.righe.set([{ tipoAttivitaId: 1, minuti: 60, descrizione: '' }]);
    };
    const indietro = () => TestBed.inject(NavController).navigateBack as ReturnType<typeof vi.fn>;

    it('il campo "Persona" è preimpostato dal param e l\'Operatore non lo vede', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi, dipendente: '2' }, { schede: true });
      expect(p.perConto()).toBe(2);
      expect(p.personaSelezionata()).toBe(2);
      expect(elemento('campo-persona')).not.toBeNull();

      TestBed.resetTestingModule();
      amministratore.set(false);
      const o = await monta({ data: oggi, dipendente: '2' }, { schede: true });
      expect(o.perConto()).toBeNull();
      expect(elemento('campo-persona')).toBeNull();
      expect(elemento('chip-colleghi')).toBeNull();
    });

    it('dalla rotta del Mese (admin) il modulo resta invariato: niente campo "Persona" né persona nel ritorno', async () => {
      amministratore.set(true);
      const p = await monta({ dipendente: '2' }, { admin: true }, false, '70');
      expect(p.perConto()).toBeNull();
      expect(elemento('campo-persona')).toBeNull();
      expect(elemento('persona-intervento')).toBeNull();
      await p.salva();
      expect(adminApi.modifica).toHaveBeenCalledWith(70, expect.anything());
      expect(indietro()).toHaveBeenCalledWith(['/mese', 'interventi'], { queryParams: { anno: Number(oggi.slice(0, 4)), mese: Number(oggi.slice(5, 7)), intervento: 70 } });
    });

    it('senza param è su sé stesso e salva con le API personali, come prima', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi });
      expect(p.perConto()).toBeNull();
      expect(p.personaSelezionata()).toBe(1);
      compila(p);
      await p.salva();
      expect(api.crea).toHaveBeenCalled();
      expect(adminApi.crea).not.toHaveBeenCalled();
      expect(indietro()).toHaveBeenCalledWith(['/oggi'], { queryParams: { data: oggi } });
    });

    it('un param non valido o uguale a sé stesso si ignora', async () => {
      amministratore.set(true);
      expect((await monta({ dipendente: '99' })).perConto()).toBeNull();
      TestBed.resetTestingModule();
      expect((await monta({ dipendente: '1' })).perConto()).toBeNull();
    });

    it('cambiare persona nel campo salva per quella persona e torna su Oggi con il suo filtro', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi });
      p.scegliPersona(3);
      compila(p);
      p.colleghiIds.set([5]);
      await p.salva();
      expect(adminApi.crea).toHaveBeenCalledWith(expect.objectContaining({ dipendenteId: 3, clienteId: 12 }));
      expect(adminApi.crea).toHaveBeenCalledWith(expect.not.objectContaining({ colleghiIds: expect.anything(), chiaveClient: expect.anything() }));
      expect(api.crea).not.toHaveBeenCalled();
      expect(coda.accoda).not.toHaveBeenCalled();
      expect(indietro()).toHaveBeenCalledWith(['/oggi'], { queryParams: { data: oggi, dipendente: 3 } });
      p.scegliPersona(1);
      expect(p.perConto()).toBeNull();
    });

    it('la scheda "Ferie o permessi" condivide la persona e i colleghi presenti non compaiono', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi, dipendente: '2' }, { schede: true });
      p.scheda.set('assenza');
      expect(elemento('giorno-assenza')).not.toBeNull();
      expect(p.moduloAssenza()?.dipendenteId()).toBe(2);
      expect(elemento('campo-persona')).not.toBeNull();
      p.scheda.set('attivita');
      expect(elemento('chip-colleghi')).toBeNull();
      await p.assenzaSalvata({ ruolo: 'salvato', dato: [] });
      expect(indietro()).toHaveBeenLastCalledWith(['/oggi'], { queryParams: { data: oggi, dipendente: 2 } });
    });

    it('in modifica legge e salva con le API admin senza cambiare persona, che si mostra come testo', async () => {
      amministratore.set(true);
      const p = await monta({ dipendente: '2' }, { schede: true }, false, '70');
      expect(adminApi.leggi).toHaveBeenCalledWith(70);
      expect(p.clienteId()).toBe(12);
      expect(elemento('campo-persona')).toBeNull();
      expect(elemento('persona-intervento')?.textContent).toBe('Luca Bianchi');
      await p.salva();
      expect(adminApi.modifica).toHaveBeenCalledWith(70, expect.not.objectContaining({ dipendenteId: expect.anything() }));
      expect(indietro()).toHaveBeenCalledWith(['/oggi'], { queryParams: { data: oggi, dipendente: 2 } });
    });

    it('elimina con le API admin', async () => {
      amministratore.set(true);
      const p = await monta({ dipendente: '2' }, {}, false, '70');
      const alert = TestBed.inject(AlertController);
      vi.spyOn(alert, 'create').mockResolvedValue({ present: async () => undefined, onDidDismiss: async () => ({ role: 'destructive' }) } as never);
      await p.elimina();
      expect(adminApi.elimina).toHaveBeenCalledWith(70);
    });

    it('registra il lavoro pianificato della persona, collegato e con la persona indicata', async () => {
      amministratore.set(true);
      const p = await monta({ lavoro: '7', data: oggi, dipendente: '2' });
      expect(elencoDi).toHaveBeenCalledWith(2, oggi, oggi);
      expect(p.collegamento()).toEqual({ lavoroId: 7, clienteId: 12 });
      p.mezzo.set('nessuno');
      p.righe.update((r) => r.map((x) => ({ ...x, minuti: 60 })));
      await p.salva();
      expect(adminApi.crea).toHaveBeenCalledWith(expect.objectContaining({ dipendenteId: 2, lavoroPianificatoId: 7 }));
      expect(bozza.scarta).not.toHaveBeenCalled();
    });

    it('la bozza memorizza la persona e la ripristina', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi });
      p.scegliPersona(2);
      TestBed.tick();
      expect(bozza.salva).toHaveBeenLastCalledWith(expect.objectContaining({ dipendenteId: 2 }));
      const chiamate = bozza.salva.mock.calls.length;
      p.scegliPersona(1);
      TestBed.tick();
      // Di nuovo sé stesso: lo stato torna quello iniziale e non c'è nulla da salvare.
      expect(bozza.salva).toHaveBeenCalledTimes(chiamate);

      const ripresa = (p as unknown as { applicaBozza: (b: unknown) => void }).applicaBozza;
      ripresa.call(p, { data: oggi, clienteId: 12, indirizzoId: 41, righe: [], utilizzi: [], mezzo: '', note: '', kmManuali: '', colleghiIds: [], dipendenteId: 3 });
      expect(p.perConto()).toBe(3);
    });

    it('senza rete non accoda e spiega che serve la connessione', async () => {
      amministratore.set(true);
      const p = await monta({ data: oggi, dipendente: '2' });
      compila(p);
      online.set(false);
      await p.salva();
      expect(p.errore()).toBe('Per registrare per un\'altra persona serve la connessione');
      expect(coda.accoda).not.toHaveBeenCalled();
      expect(adminApi.crea).not.toHaveBeenCalled();

      // Rete che cade durante l'invio: stesso messaggio, niente coda.
      online.set(true);
      adminApi.crea.mockRejectedValueOnce(new HttpErrorResponse({ status: 0 }));
      await p.salva();
      expect(p.errore()).toBe('Per registrare per un\'altra persona serve la connessione');
      expect(coda.accoda).not.toHaveBeenCalled();
    });
  });

  const OPZIONI = ['nuovo-cliente', 'nuova-attivita', 'nuova-attrezzatura', 'nuovo-mezzo'];
  const opzioniNuovo = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('ion-select-option')]
    .filter((o) => o.textContent?.includes('Nuovo'));

  /** Come l'ion-select o l'ion-segment: prima cambia il valore, poi emette `ionChange`. */
  async function scegli(el: Element, value: unknown) {
    (el as HTMLElement & { value: unknown }).value = value;
    el.dispatchEvent(new CustomEvent('ionChange', { detail: { value } }));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  /** Il vero servizio aggiorna la copia locale prima di restituire la voce. */
  const creata = <T>(voce: T, aggiorna: () => void) => crea.mockImplementationOnce(async () => {
    aggiorna();
    return voce;
  });

  it('una nuova attività è selezionata nella riga, compare nelle altre e il resto resta', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    p.scegliCliente(clienti()[0]);
    p.mezzo.set('nessuno');
    p.aggiungiRiga();
    p.aggiornaRiga(0, { minuti: 120 });
    fixture.detectChanges();
    creata({ id: 3, nome: 'Potatura siepi' }, () =>
      cataloghi.update((c) => ({ ...c, attivita: [...c.attivita, { id: 3, nome: 'Potatura siepi' }] })));

    await scegli(elemento('campo-attivita')!, NUOVO);

    expect(crea).toHaveBeenCalledWith('attivita', {});
    expect(p.righe().map((r) => [r.tipoAttivitaId, r.minuti])).toEqual([[3, 120], [null, 60]]);
    const righe = (fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="campo-attivita"]');
    expect(righe[1].textContent).toContain('Potatura siepi');
    expect([p.clienteId(), p.indirizzoId(), p.mezzo()]).toEqual([12, 41, 'nessuno']);
  });

  it('senza attrezzature l\'Amministratore ha comunque il campo "Aggiungi" e può crearne una', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    const concime = { id: 8, nome: 'Concime', tipoCosto: 'Orario' as const, unitaMisura: 'h' };
    creata(concime, () => cataloghi.update((c) => ({ ...c, attrezzature: [concime] })));
    const campo = elemento('aggiungi-attrezzatura') as HTMLElement & { value: unknown };

    await scegli(campo, NUOVO);

    expect(p.utilizzi().map((u) => u.attrezzaturaId)).toEqual([8]);
    expect(campo.value).toBeNull();
  });

  it('il nuovo cliente parte dal testo cercato ed è scelto con il suo indirizzo', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    const bar = { id: 30, nome: 'Bar Centrale', indirizzi: [{ ...indirizzo, id: 70 }] };
    creata(bar, () => clienti.update((c) => [bar, ...c]));
    p.cerca.set(' Bar Centrale ');
    expect(elemento('opzione-cliente')).toBeNull();

    elemento('nuovo-cliente')!.dispatchEvent(new Event('click'));
    await fixture.whenStable();

    expect(crea).toHaveBeenCalledWith('cliente', { nomeIniziale: 'Bar Centrale' });
    expect([p.clienteId(), p.indirizzoId()]).toEqual([30, 70]);
    expect(elemento('cliente-scelto')?.textContent).toContain('Bar Centrale');
  });

  it('l\'Amministratore può aggiungere un indirizzo anche se il cliente ne ha uno solo', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    p.scegliCliente(clienti()[0]);
    const secondo = { ...indirizzo, id: 42, predefinito: false };
    creata(secondo, () => clienti.update((c) => [{ ...c[0], indirizzi: [indirizzo, secondo] }]));

    await scegli(elemento('campo-indirizzo')!, NUOVO);

    expect(crea).toHaveBeenCalledWith('indirizzo', { clienteId: 12 });
    expect(p.indirizzoId()).toBe(42);
  });

  it('il "+" del mezzo seleziona quello creato; annullando resta la scelta di prima', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    const segment = elemento('campo-mezzo') as HTMLElement & { value: unknown };

    /** Come Ionic, che dopo `ionChange` riscrive `value` con il pulsante toccato. */
    const tocca = async () => {
      segment.value = 'nuovo';
      segment.dispatchEvent(new CustomEvent('ionChange', { detail: { value: 'nuovo' } }));
      segment.value = 'nuovo';
    };

    crea.mockResolvedValueOnce(null);
    await tocca();
    await vi.waitFor(() => expect(crea).toHaveBeenCalledTimes(1));
    expect([p.mezzo(), segment.value]).toEqual(['nessuno', 'nessuno']);

    creata({ id: 5 }, () => cataloghi.update((c) => ({ ...c, mezzi: [{ id: 5, nome: 'Furgone 3', targa: null }] })));
    await tocca();
    await vi.waitFor(() => expect(p.mezzo()).toBe('m5'));
    expect(elemento('mezzo-5')).not.toBeNull();
  });

  it('le chip "Nuova" aggiungono la riga di attività e l\'utilizzo', async () => {
    amministratore.set(true);
    const p = await monta({ data: oggi });
    creata({ id: 3 }, () => cataloghi.update((c) => ({ ...c, attivita: [...c.attivita, { id: 3, nome: 'Siepi' }] })));
    await p.nuovaAttivita();
    expect(p.righe().map((r) => r.tipoAttivitaId)).toEqual([3]);

    const concime = { id: 8, nome: 'Concime', tipoCosto: 'Orario' as const, unitaMisura: 'h' };
    creata(concime, () => cataloghi.update((c) => ({ ...c, attrezzature: [concime] })));
    await p.nuovaAttrezzatura();
    expect(p.utilizzi()).toEqual([{ attrezzaturaId: 8, quantita: null, auto: true }]);
  });

  it('l\'Operatore non ha alcuna opzione di creazione', async () => {
    const p = await monta({ data: oggi });
    for (const id of OPZIONI) expect(elemento(id)).toBeNull();
    expect(elemento('aggiungi-attrezzatura')).toBeNull();
    p.scegliCliente(clienti()[0]);
    expect(elemento('indirizzo-unico')).not.toBeNull();
    expect(elemento('campo-indirizzo')).toBeNull();
    expect(opzioniNuovo()).toEqual([]);
  });

  it('offline "+ Nuovo…" avvisa che serve la connessione e il modulo non cambia', async () => {
    amministratore.set(true);
    online.set(false);
    const p = await monta({ data: oggi }, {}, true);
    const prima = JSON.stringify(p.righe());
    const campo = elemento('campo-attivita') as HTMLElement & { value: unknown };

    await scegli(campo, NUOVO);

    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' }));
    expect(modali.create).not.toHaveBeenCalled();
    expect(JSON.stringify(p.righe())).toBe(prima);
    expect(campo.value).toBe(1);
  });
});
