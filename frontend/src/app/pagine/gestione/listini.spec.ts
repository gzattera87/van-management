import { CUSTOM_ELEMENTS_SCHEMA, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { provideRouter, RouterLink } from '@angular/router';
import { AlertController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { ArticoliService } from '../../core/articoli.service';
import { CommesseService } from '../../core/commesse.service';
import { ListiniService, type ListinoElenco, type PrezzoListino } from '../../core/listini.service';
import { PreventiviService } from '../../core/preventivi.service';
import { SoggettiService } from '../../core/soggetti.service';
import { VeicoliService } from '../../core/veicoli.service';
import { SceltaListinoComponent } from '../../shared/scelta-listino.component';

import { CommessaNuovaPage } from './commessa-nuova.page';
import { CommessaPage } from './commessa.page';
import { FatturaPage } from './fattura.page';
import { ListinoVenditaPage } from './listino-vendita.page';
import { PreventivoPage } from './preventivo.page';

const listino = (id: number, attivo = true): ListinoElenco => ({
  id,
  nome: `Listino ${id}`,
  descrizione: null,
  attivo,
  numeroPrezzi: 0,
});
const prezzo: PrezzoListino = {
  articoloId: 5,
  codice: 'POMPA',
  descrizione: 'Pompa acqua',
  unita: 'pz',
  prezzoBase: 80,
  prezzo: null,
  costo: 50,
  margine: 60,
};

/** L'avviso risponde subito con il ruolo scelto. */
const avviso = (ruolo: 'confirm' | 'cancel') => ({
  create: vi.fn(async () => ({ present: async () => undefined, onDidDismiss: async () => ({ role: ruolo }) })),
});

const listini = {
  versione: signal(0),
  tutti: vi.fn(async () => [listino(1), listino(2, false), listino(3)]),
  proposto: vi.fn(async (id: number | null) => (id === 2 ? null : id)),
  listino: vi.fn(async () => ({ id: 1, nome: 'Rivenditori', descrizione: null, attivo: true, xmin: 7 })),
  prezzi: vi.fn(async () => ({ elementi: [prezzo], totale: 1 })),
  impostaPrezzo: vi.fn(async (_l: number, _a: number, p: number) => ({ ...prezzo, prezzo: p, margine: 40 })),
  togliPrezzo: vi.fn(async () => undefined),
};

function configura(...providers: unknown[]): void {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideIonicAngular(),
      { provide: ListiniService, useValue: listini },
      ...(providers as []),
    ],
  });
}

beforeEach(() => vi.clearAllMocks());

describe('SceltaListinoComponent', () => {
  it('mostra il prezzo base, i listini attivi e quello già scelto anche se disattivato', async () => {
    configura();
    const fixture = TestBed.createComponent(SceltaListinoComponent);
    fixture.componentRef.setInput('valore', 2);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const voci = () =>
      [...(fixture.nativeElement as HTMLElement).querySelectorAll('option')].map((o) => o.textContent!.trim());
    expect(voci()).toEqual(['Prezzo base', 'Listino 1', 'Listino 2 (disattivato)', 'Listino 3']);

    fixture.componentRef.setInput('valore', null);
    fixture.detectChanges();
    expect(voci()).toEqual(['Prezzo base', 'Listino 1', 'Listino 3']);
  });
});

describe('SceltaListinoComponent: elenco aggiornato', () => {
  it('rilegge i listini quando ne cambia uno o il documento ne ha uno che non conosce', async () => {
    configura();
    const fixture = TestBed.createComponent(SceltaListinoComponent);
    const aggiorna = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
    };
    fixture.componentRef.setInput('valore', null);
    await aggiorna();
    expect(listini.tutti).toHaveBeenCalledTimes(1);

    listini.versione.update((v) => v + 1);
    await aggiorna();
    expect(listini.tutti).toHaveBeenCalledTimes(2);

    fixture.componentRef.setInput('valore', 99);
    await aggiorna();
    expect(listini.tutti).toHaveBeenCalledTimes(3);
  });
});

describe('ListinoVenditaPage', () => {
  async function monta() {
    configura({ provide: ArticoliService, useValue: { categorie: async () => [] } });
    const fixture = TestBed.createComponent(ListinoVenditaPage);
    fixture.componentRef.setInput('id', '1');
    await fixture.componentInstance.ngOnInit();
    return fixture.componentInstance;
  }
  const scritto = (valore: string) => ({ target: { value: valore } }) as unknown as Event;

  it('imposta il prezzo scritto in riga e mostra il margine calcolato dal server', async () => {
    const pagina = await monta();
    await pagina.imposta(prezzo, scritto('70,50'));
    expect(listini.impostaPrezzo).toHaveBeenCalledWith(1, 5, 70.5);
    expect(pagina.prezzi()[0].margine).toBe(40);
  });

  it.each(['abc', '-5'])('il prezzo rifiutato "%s" non resta nella casella', async (testo) => {
    const pagina = await monta();
    listini.impostaPrezzo.mockRejectedValueOnce(new Error('rifiutato'));
    const evento = scritto(testo);
    await pagina.imposta({ ...prezzo, prezzo: 70 }, evento);
    expect((evento.target as HTMLInputElement).value).toBe('70');
    expect(pagina.errore()).not.toBe('');
  });

  it('svuotando il campo toglie il prezzo dal listino', async () => {
    const pagina = await monta();
    await pagina.imposta(prezzo, scritto(''));
    expect(listini.togliPrezzo).toHaveBeenCalledWith(1, 5);
    expect(listini.impostaPrezzo).not.toHaveBeenCalled();
  });
});

describe('PreventivoPage: cambio di listino', () => {
  async function monta(ruolo: 'confirm' | 'cancel') {
    configura(
      { provide: AlertController, useValue: avviso(ruolo) },
      { provide: PreventiviService, useValue: {} },
      { provide: VeicoliService, useValue: {} },
      { provide: SoggettiService, useValue: {} },
    );
    const pagina = TestBed.createComponent(PreventivoPage).componentInstance;
    pagina.testata.set({ listinoId: null } as never);
    pagina.sezioni.set([{ chiave: 1, righe: [{ tipo: 'Articolo' }] }] as never);
    const modificato = vi.spyOn(pagina.salvataggio, 'modificato').mockImplementation(() => undefined);
    await pagina.cambiaListino(1);
    expect(modificato).toHaveBeenCalled();
    return pagina as unknown as { ricalcola: boolean; testata: PreventivoPage['testata'] };
  }

  it('confermato: chiede il ricalcolo al server', async () => {
    const pagina = await monta('confirm');
    expect(pagina.testata()!.listinoId).toBe(1);
    expect(pagina.ricalcola).toBe(true);
  });

  it('rifiutato: cambia il listino e tiene i prezzi', async () => {
    const pagina = await monta('cancel');
    expect(pagina.testata()!.listinoId).toBe(1);
    expect(pagina.ricalcola).toBe(false);
  });
});

describe('CommessaNuovaPage', () => {
  it('la proposta in ritardo non sostituisce il listino scelto a mano', async () => {
    configura(
      { provide: SoggettiService, useValue: { soggetto: async () => ({ listinoId: 3 }) } },
      { provide: VeicoliService, useValue: { delSoggetto: async () => [] } },
      { provide: PreventiviService, useValue: {} },
    );
    const pagina = TestBed.createComponent(CommessaNuovaPage).componentInstance;
    const inCorso = pagina.scegliCliente({ id: 9, etichetta: 'Camper Sud' });
    pagina.scegliListino(null);
    await inCorso;
    expect(pagina.listinoId()).toBeNull();
  });

  it('propone il listino del cliente, e il prezzo base se è disattivato', async () => {
    let listinoId = 3;
    configura(
      { provide: SoggettiService, useValue: { soggetto: async () => ({ listinoId }) } },
      { provide: VeicoliService, useValue: { delSoggetto: async () => [] } },
      { provide: PreventiviService, useValue: {} },
    );
    const pagina = TestBed.createComponent(CommessaNuovaPage).componentInstance;
    await pagina.scegliCliente({ id: 9, etichetta: 'Camper Sud' });
    expect(pagina.listinoId()).toBe(3);

    listinoId = 2;
    await pagina.scegliCliente({ id: 10, etichetta: 'Altro' });
    expect(pagina.listinoId()).toBeNull();
  });
});

describe('CommessaPage: listino', () => {
  it.each([
    [true, false],
    [false, true],
  ])('modificabile %s: il campo è disabilitato %s', async (listinoModificabile, disabilitato) => {
    const commessa = {
      id: 5,
      stato: 'DaIniziare',
      voci: [],
      varianti: [],
      fasi: [],
      listinoId: 1,
      listinoModificabile,
    };
    configura(
      { provide: CommesseService, useValue: { commessa: async () => commessa } },
      { provide: VeicoliService, useValue: { delSoggetto: async () => [] } },
    );
    // Le altre sezioni della scheda non interessano: restano elementi sconosciuti.
    TestBed.overrideComponent(CommessaPage, {
      set: { imports: [FormsModule, RouterLink, SceltaListinoComponent], schemas: [CUSTOM_ELEMENTS_SCHEMA] },
    });
    const fixture = TestBed.createComponent(CommessaPage);
    fixture.componentRef.setInput('id', '5');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    await fixture.whenStable();
    const campo = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>(
      '[data-testid="campo-listino"]',
    )!;
    expect(campo.disabled).toBe(disabilitato);
  });
});

describe('FatturaPage: ricalcolo dopo un salvataggio fallito', () => {
  it('"Tieni i prezzi" annulla la richiesta rimasta in sospeso', async () => {
    const risposte = ['confirm', 'cancel'];
    configura(
      {
        provide: AlertController,
        useValue: {
          create: async () => {
            const role = risposte.shift();
            return { present: async () => undefined, onDidDismiss: async () => ({ role }) };
          },
        },
      },
      { provide: PreventiviService, useValue: {} },
      { provide: SoggettiService, useValue: {} },
      { provide: ArticoliService, useValue: {} },
    );
    const fixture = TestBed.createComponent(FatturaPage);
    fixture.componentRef.setInput('id', '3');
    const pagina = fixture.componentInstance;
    pagina.righe.set([{ articoloId: 5, prezzo: '80' }] as never);
    const salva = vi.spyOn(pagina, 'salva').mockResolvedValue(); // fallito: la richiesta resta in sospeso
    const stato = pagina as unknown as { ricalcola: boolean };

    await pagina.cambiaListino(1);
    expect(stato.ricalcola).toBe(true);
    await pagina.cambiaListino(3);
    expect(stato.ricalcola).toBe(false);
    expect(salva).toHaveBeenCalledTimes(1);
  });
});

describe('FatturaPage: listino di una fattura nuova', () => {
  function monta(ruolo: 'confirm' | 'cancel') {
    const api = {
      proposta: vi.fn(async () => ({
        descrizione: 'Pompa acqua',
        unitaMisura: 'pz',
        prezzoUnitario: 70,
        aliquotaIvaId: 7,
      })),
    };
    configura(
      { provide: AlertController, useValue: avviso(ruolo) },
      { provide: PreventiviService, useValue: api },
      { provide: SoggettiService, useValue: {} },
      { provide: ArticoliService, useValue: {} },
    );
    const pagina = TestBed.createComponent(FatturaPage).componentInstance;
    return { pagina, api };
  }

  it('aggiunge l’articolo con il prezzo del listino al posto della riga vuota', async () => {
    const { pagina, api } = monta('confirm');
    await pagina.scegliArticolo({ id: 5, etichetta: 'POMPA' });
    expect(api.proposta).toHaveBeenCalledWith({ articoloId: 5 }, null);
    expect(pagina.righe()).toEqual([
      expect.objectContaining({ articoloId: 5, descrizione: 'Pompa acqua', prezzo: '70' }),
    ]);
  });

  it.each([
    ['confirm' as const, '70'],
    ['cancel' as const, '80'],
  ])('cambiando listino con risposta %s il prezzo diventa %s', async (ruolo, atteso) => {
    const { pagina } = monta(ruolo);
    pagina.righe.set([{ articoloId: 5, prezzo: '80' }] as never);
    await pagina.cambiaListino(1);
    expect(pagina.listinoId()).toBe(1);
    expect(pagina.righe()[0].prezzo).toBe(atteso);
  });
});
