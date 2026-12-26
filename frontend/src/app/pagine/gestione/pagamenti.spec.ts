import { CUSTOM_ELEMENTS_SCHEMA, signal, type Type } from '@angular/core';
import { TestBed, type ComponentFixture } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { provideRouter, RouterLink } from '@angular/router';
import { IonInput, IonSelect, IonTextarea, IonToggle, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { ArticoliService } from '../../core/articoli.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CommesseService } from '../../core/commesse.service';
import { FattureService, type Fattura } from '../../core/fatture.service';
import { ListiniService } from '../../core/listini.service';
import { LogoAziendaService } from '../../core/logo-azienda.service';
import { PagamentiService, proposto } from '../../core/pagamenti.service';
import { PreventiviService } from '../../core/preventivi.service';
import { ScadenzarioService } from '../../core/scadenzario.service';
import { SessioneService } from '../../core/sessione.service';
import { SoggettiService } from '../../core/soggetti.service';
import { VeicoliService } from '../../core/veicoli.service';
import { SceltaPagamentoComponent } from '../../shared/scelta-pagamento.component';
import { ImpostazioniPage } from '../impostazioni/impostazioni.page';

import { CondizionePagamentoPage } from './condizione-pagamento.page';
import { FatturaPage } from './fattura.page';
import { ImportaFattureComponent } from './importa-fatture.component';
import { PreventivoNuovoPage } from './preventivo-nuovo.page';
import { ScadenzaPannelloComponent } from './scadenza-pannello.component';
import { ScadenzarioPage } from './scadenzario.page';
import { SchedaModalitaPage } from './scheda-modalita.page';
import { SoggettoPage } from './soggetto.page';

const condizione = (id: number, attivo = true, predefinita = false) => ({
  id,
  nome: `Condizione ${id}`,
  descrizione: null,
  predefinita,
  attivo,
  rate: [{ percentuale: 100, giorni: 30, fineMese: false, giorniDopo: 0 }],
  xmin: 1,
});
const modalita = (id: number, attivo = true, predefinita = false) => ({
  id,
  nome: `Modalità ${id}`,
  codice: 'MP05',
  predefinita,
  attivo,
  xmin: 1,
});

const pagamenti = {
  versione: signal(0),
  tutteLeCondizioni: vi.fn(async () => [condizione(1, true, true), condizione(2, false), condizione(3)]),
  tutteLeModalita: vi.fn(async () => [modalita(1, true, true), modalita(2, false), modalita(3)]),
  salvaCondizione: vi.fn(async () => condizione(9)),
};

function configura(...providers: unknown[]): void {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideIonicAngular(),
      { provide: PagamentiService, useValue: pagamenti },
      ...(providers as []),
    ],
  });
}

/** Solo il modello: i componenti figli, che qui non interessano, restano elementi sconosciuti. */
function soloModello(pagina: Type<unknown>, ...imports: Type<unknown>[]): void {
  TestBed.overrideComponent(pagina, {
    set: { imports: [FormsModule, RouterLink, ...imports], schemas: [CUSTOM_ELEMENTS_SCHEMA] },
  });
}

async function disegna(fixture: ComponentFixture<unknown>): Promise<HTMLElement> {
  for (let i = 0; i < 3; i++) {
    fixture.detectChanges();
    await fixture.whenStable();
  }
  return fixture.nativeElement as HTMLElement;
}

const voci = (e: HTMLElement, selettore: string) =>
  [...e.querySelectorAll(`${selettore} option`)].map((o) => o.textContent!.trim());
const perTestid = (e: HTMLElement, id: string) => e.querySelector<HTMLElement>(`[data-testid="${id}"]`);

beforeEach(() => vi.clearAllMocks());

describe('Proposta di pagamento', () => {
  it('vale quella del cliente se attiva, altrimenti la predefinita', () => {
    const elenco = [condizione(1, true, true), condizione(2, false), condizione(3)];
    expect(proposto(elenco, 3)).toBe(3);
    expect(proposto(elenco, 2)).toBe(1);
    expect(proposto(elenco, null)).toBe(1);
  });
});

describe('SceltaPagamentoComponent', () => {
  it('mostra le attive e la scelta disattivata', async () => {
    configura();
    const fixture = TestBed.createComponent(SceltaPagamentoComponent);
    fixture.componentRef.setInput('condizioneId', 2);
    fixture.componentRef.setInput('modalitaId', 1);
    const e = await disegna(fixture);
    expect(voci(e, '[data-testid="condizione"]')).toEqual([
      'Condizione 1',
      'Condizione 2 (disattivata)',
      'Condizione 3',
    ]);
    expect(voci(e, '[data-testid="modalita"]')).toEqual(['Modalità 1', 'Modalità 3']);
  });
});

describe('CondizionePagamentoPage', () => {
  async function monta(amministratore: boolean) {
    configura({ provide: AziendaCorrenteService, useValue: { amministratore: signal(amministratore) } });
    const fixture = TestBed.createComponent(CondizionePagamentoPage);
    const e = await disegna(fixture);
    return { fixture, e, pagina: fixture.componentInstance };
  }

  it('con percentuali che non sommano a 100 non si salva', async () => {
    const { fixture, e, pagina } = await monta(true);
    const campo = e.querySelector<HTMLInputElement>('[data-testid="rata-percentuale"]')!;
    campo.value = '90';
    campo.dispatchEvent(new Event('input'));
    await disegna(fixture);
    expect(perTestid(e, 'totale-percentuali')!.textContent).toContain('90%');
    expect(perTestid(e, 'totale-percentuali')!.textContent).toContain('deve essere 100%');

    await pagina.salva(pagina.form()!);
    expect(pagamenti.salvaCondizione).not.toHaveBeenCalled();
  });

  it('una rata aggiunta prende il resto, 30 giorni dopo', async () => {
    const { pagina } = await monta(true);
    const f = pagina.form()!;
    f.rate[0].percentuale = 50;
    pagina.aggiungiRata(f);
    expect(f.rate[1]).toEqual({ percentuale: 50, giorni: 60, fineMese: false, giorniDopo: 0 });
    expect(pagina.totale(f)).toBe(100);
  });

  it('per l’Ufficio è in sola lettura', async () => {
    const { e } = await monta(false);
    expect(perTestid(e, 'sola-lettura')).not.toBeNull();
    expect(perTestid(e, 'salva')).toBeNull();
    expect(perTestid(e, 'aggiungi-rata')).toBeNull();
    expect(e.querySelector<HTMLInputElement>('[data-testid="rata-percentuale"]')!.disabled).toBe(true);
  });
});

describe('SchedaModalitaPage', () => {
  it('il codice si sceglie da un elenco con la descrizione', async () => {
    configura({ provide: AziendaCorrenteService, useValue: { amministratore: signal(true) } });
    const fixture = TestBed.createComponent(SchedaModalitaPage);
    const e = await disegna(fixture);
    const scelte = [...e.querySelectorAll('ion-select-option')].map((o) => o.textContent!.trim());
    expect(scelte).toHaveLength(23);
    expect(scelte).toContain('MP12 Ri.Ba.');
  });
});

describe('SoggettoPage: pagamento abituale', () => {
  it.each([
    ['cliente', true, false],
    ['fornitore', false, true],
  ])('%s: mostra il gruppo del suo ruolo', async (_ruolo, cliente, fornitore) => {
    configura({ provide: SoggettiService, useValue: {} });
    soloModello(SoggettoPage, IonInput, IonSelect, IonTextarea, IonToggle);
    const fixture = TestBed.createComponent(SoggettoPage);
    await disegna(fixture);
    fixture.componentInstance.form.update((f) => ({
      ...f!,
      statoCliente: cliente ? 'Cliente' : null,
      fornitore,
    }));
    const e = await disegna(fixture);
    expect(perTestid(e, 'pagamento-vendita') !== null).toBe(cliente);
    expect(perTestid(e, 'pagamento-acquisto') !== null).toBe(fornitore);
  });
});

describe('PreventivoNuovoPage: proposta dal cliente', () => {
  function monta() {
    configura(
      {
        provide: SoggettiService,
        useValue: { soggetto: async () => ({ listinoId: null, condizioneVenditaId: 3, modalitaVenditaId: 2 }) },
      },
      { provide: ListiniService, useValue: { proposto: async () => null } },
      { provide: VeicoliService, useValue: { delSoggetto: async () => [] } },
      { provide: PreventiviService, useValue: {} },
    );
    return TestBed.createComponent(PreventivoNuovoPage).componentInstance;
  }

  it('propone condizione e modalità, saltando quella disattivata', async () => {
    const pagina = monta();
    await pagina.scegliCliente({ id: 9, etichetta: 'Camper Sud' });
    expect(pagina.condizioneId()).toBe(3);
    expect(pagina.modalitaId()).toBe(1);
  });

  it('non sostituisce quella scelta a mano', async () => {
    const pagina = monta();
    const inCorso = pagina.scegliCliente({ id: 9, etichetta: 'Camper Sud' });
    pagina.scegliCondizione(1);
    await inCorso;
    expect(pagina.condizioneId()).toBe(1);
  });
});

const bozza = (modifiche: Partial<Fattura> = {}): Fattura =>
  ({
    id: 7,
    tipo: 'Fattura',
    stato: 'Bozza',
    data: '2027-03-15',
    soggettoId: 1,
    totale: 957.6,
    condizionePagamentoId: 1,
    modalitaPagamentoId: 1,
    causale: null,
    note: null,
    bolloVirtuale: false,
    listinoId: null,
    righeModificabili: false,
    righe: [],
    riepilogo: [],
    scadenze: [],
    scadenzeProposte: [
      { data: '2027-04-30', importo: 478.8 },
      { data: '2027-05-31', importo: 478.8 },
    ],
    noteCredito: [],
    acconti: [],
    xmin: 1,
    ...modifiche,
  }) as Fattura;

describe('FatturaPage: scadenze', () => {
  const api = {
    fattura: vi.fn(async () => bozza()),
    salva: vi.fn(async () => bozza()),
    emetti: vi.fn(async () => bozza({ stato: 'Emessa', scadenzeProposte: [] })),
  };

  async function monta() {
    configura(
      { provide: FattureService, useValue: api },
      { provide: ArticoliService, useValue: { tutteLeAliquote: async () => [] } },
      { provide: PreventiviService, useValue: {} },
      { provide: SoggettiService, useValue: {} },
      { provide: ListiniService, useValue: {} },
    );
    soloModello(FatturaPage);
    const fixture = TestBed.createComponent(FatturaPage);
    fixture.componentRef.setInput('id', '7');
    const e = await disegna(fixture);
    return { fixture, e, pagina: fixture.componentInstance };
  }

  it('senza modifiche si emette senza scadenze: le calcola il server', async () => {
    const { e, pagina } = await monta();
    expect(e.querySelectorAll('[data-testid="scadenza-proposta"]')).toHaveLength(2);
    await pagina.emetti();
    expect(api.emetti).toHaveBeenCalledWith(7, 1, undefined);
  });

  it('quelle modificate devono sommare al totale e vengono inviate', async () => {
    const { pagina } = await monta();
    pagina.modificaScadenze();
    pagina.scadenzeAMano()![0].importo = '400';
    expect(pagina.scarto()).toBe(78.8);
    await pagina.emetti();
    expect(api.emetti).not.toHaveBeenCalled();
    expect(pagina.errore()).toContain('sommare al totale');

    pagina.scadenzeAMano()![1].importo = '557,60';
    expect(pagina.scarto()).toBe(0);
    await pagina.emetti();
    expect(api.emetti).toHaveBeenCalledWith(7, 1, [
      { data: '2027-04-30', importo: 400 },
      { data: '2027-05-31', importo: 557.6 },
    ]);
  });

  it('se cambia il totale la modifica si scarta, lo si dice e non si emette', async () => {
    const { fixture, e, pagina } = await monta();
    pagina.modificaScadenze();
    pagina.dati.condizionePagamentoId = 3;
    api.salva.mockResolvedValueOnce(bozza({ totale: 1000, condizionePagamentoId: 3, xmin: 2 }));
    await pagina.emetti();
    await disegna(fixture);
    expect(api.emetti).not.toHaveBeenCalled();
    expect(pagina.scadenzeAMano()).toBeNull();
    expect(perTestid(e, 'scadenze-scartate')!.textContent).toContain('scartate');
  });
});

describe('Fatture dei fornitori e scadenzario', () => {
  it('l’anteprima segnala le scadenze calcolate', async () => {
    configura({ provide: ScadenzarioService, useValue: {} });
    soloModello(ImportaFattureComponent);
    const fixture = TestBed.createComponent(ImportaFattureComponent);
    fixture.componentInstance.righe.set([
      {
        chiave: 'a',
        stato: 'Valido',
        numero: '1',
        data: '2027-03-15',
        scadenze: [],
        ordini: [],
        scadenzeCalcolate: true,
      } as never,
    ]);
    const e = await disegna(fixture);
    expect(perTestid(e, 'scadenze-calcolate')).not.toBeNull();
  });

  it('il pagamento propone il metodo della modalità', async () => {
    const scadenza = {
      id: 4,
      verso: 'Incasso',
      residuo: 10,
      importo: 10,
      metodoProposto: 'Contanti',
      data: '2027-01-01',
    };
    configura({
      provide: ScadenzarioService,
      useValue: { scheda: async () => ({ scadenza, pagamenti: [] }) },
    });
    soloModello(ScadenzaPannelloComponent);
    const fixture = TestBed.createComponent(ScadenzaPannelloComponent);
    fixture.componentRef.setInput('scadenzaId', 4);
    await disegna(fixture);
    expect(fixture.componentInstance.metodo).toBe('Contanti');
  });

  it('lo scadenzario filtra per modalità', async () => {
    const elenco = vi.fn(async () => ({ elementi: [], totale: 0, totaleResiduo: 0, totaleScaduto: 0 }));
    configura(
      { provide: ScadenzarioService, useValue: { elenco } },
      { provide: SoggettiService, useValue: {} },
      { provide: PreventiviService, useValue: {} },
    );
    soloModello(ScadenzarioPage);
    const fixture = TestBed.createComponent(ScadenzarioPage);
    const e = await disegna(fixture);
    expect(voci(e, '[data-testid="filtro-modalita"]')).toEqual([
      'Tutte',
      'Modalità 1',
      'Modalità 2 (disattivata)',
      'Modalità 3',
    ]);
    fixture.componentInstance.modalitaId = 3;
    await fixture.componentInstance.carica();
    expect(elenco).toHaveBeenLastCalledWith(expect.objectContaining({ modalitaId: 3 }));
  });
});

describe('ImpostazioniPage', () => {
  it('al posto dei giorni di pagamento c’è il collegamento alle condizioni', async () => {
    configura(
      {
        provide: AnagraficheService,
        useValue: {
          impostazioni: async () => ({ ragioneSociale: 'Allestimenti' }),
          statoBackup: async () => ({ ultimaCopia: null, vecchia: false }),
        },
      },
      { provide: AziendaCorrenteService, useValue: { corrente: () => null, amministratore: signal(true) } },
      { provide: FattureService, useValue: { numerazione: async () => null } },
      { provide: CommesseService, useValue: { spazioFoto: async () => null } },
      { provide: LogoAziendaService, useValue: {} },
      { provide: SessioneService, useValue: {} },
    );
    soloModello(ImpostazioniPage, IonInput, IonSelect, IonTextarea);
    const fixture = TestBed.createComponent(ImpostazioniPage);
    await fixture.componentInstance.ionViewWillEnter();
    const e = await disegna(fixture);
    expect(perTestid(e, 'vai-condizioni-pagamento')).not.toBeNull();
    expect(perTestid(e, 'campo-giorni-pagamento')).toBeNull();
  });
});
