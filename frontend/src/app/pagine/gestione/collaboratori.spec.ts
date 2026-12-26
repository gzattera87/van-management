import { signal } from '@angular/core';
import type { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AlertController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CollaboratoriService, type RiepilogoCollaboratori } from '../../core/collaboratori.service';
import { ConnessioneService } from '../../core/connessione.service';
import { ConsuntivoService } from '../../core/consuntivo.service';
import { FascicoloService } from '../../core/fascicolo.service';
import type { Dipendente } from '../../core/modelli';
import { OreService } from '../../core/ore.service';
import { PeriodiService } from '../../core/periodi.service';
import { SincronizzazioneService } from '../../core/sincronizzazione.service';
import { SoggettiService } from '../../core/soggetti.service';
import { StipendiService } from '../../core/stipendi.service';
import { StoricoOfficinaPage } from '../officina/storico-officina.page';

import { CollaboratoriPage } from './collaboratori.page';
import { CommessaConsuntivoComponent } from './commessa-consuntivo.component';
import { CommessaCostiComponent } from './commessa-costi.component';
import { DipendentePage } from './dipendente.page';
import { OreMesePage } from './ore-mese.page';

const toast = { create: vi.fn(async () => ({ present: async () => undefined })) };

async function monta<T>(tipo: Type<T>, providers: unknown[], ingressi: Record<string, unknown> = {}) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideIonicAngular(),
      { provide: ToastController, useValue: toast },
      { provide: AlertController, useValue: {} },
      ...(providers as []),
    ],
  });
  const fixture = TestBed.createComponent(tipo);
  for (const [nome, valore] of Object.entries(ingressi)) fixture.componentRef.setInput(nome, valore);
  const el = fixture.nativeElement as HTMLElement;
  const aggiorna = async () => {
    fixture.detectChanges();
    await fixture.whenStable();
    await new Promise((r) => setTimeout(r, 20));
    fixture.detectChanges();
  };
  await aggiorna();
  const trova = <E extends HTMLElement = HTMLElement>(id: string) => el.querySelector<E>(`[data-testid="${id}"]`);
  return { c: fixture.componentInstance, el, trova, aggiorna };
}

beforeEach(() => vi.clearAllMocks());

describe('Scheda della persona', () => {
  const paolo: Dipendente = {
    id: 9,
    nome: 'Paolo',
    cognome: 'Neri',
    email: 'p@test.it',
    ruolo: 'Operatore',
    registraOre: true,
    attivo: true,
    collegato: true,
    oreGiornata: 8,
    rapporto: 'Collaboratore',
    soggettoId: 41,
    soggetto: 'Neri Impianti',
  };
  const api = {
    dipendente: vi.fn(),
    costi: vi.fn(async () => []),
    salvaDipendente: vi.fn(),
  };
  const stipendi = { costoEffettivo: vi.fn(async () => Promise.reject(new Error('non previsto'))) };
  const apri = (id?: string) =>
    monta(
      DipendentePage,
      [
        { provide: AnagraficheService, useValue: api },
        { provide: SoggettiService, useValue: { cercaFornitori: vi.fn(async () => []) } },
        { provide: StipendiService, useValue: stipendi },
      ],
      { id },
    );

  it('passando a Collaboratore chiede il fornitore e fissa il ruolo; tornando a Dipendente lo toglie', async () => {
    const { c, trova, aggiorna } = await apri();
    expect(c.form()).toMatchObject({ rapporto: 'Dipendente', soggettoId: null });
    expect(trova('campo-fornitore')).toBeNull();

    c.form.update((f) => f && { ...f, nome: 'Paolo', ruolo: 'Ufficio' });
    c.cambiaRapporto('Collaboratore');
    await aggiorna();
    expect(trova('campo-fornitore')).not.toBeNull();
    expect(c.form()).toMatchObject({ nome: 'Paolo', ruolo: 'Operatore', rapporto: 'Collaboratore' });
    expect(trova<HTMLElement & { disabled: boolean }>('campo-ruolo')!.disabled).toBe(true);

    await c.salva(c.form()!);
    expect(c.errore()).toContain('Scegli il fornitore');
    expect(api.salvaDipendente).not.toHaveBeenCalled();

    c.scegliFornitore({ id: 41, etichetta: 'Neri Impianti' });
    expect(c.form()!.soggettoId).toBe(41);
    c.cambiaRapporto('Dipendente');
    await aggiorna();
    expect(c.form()).toMatchObject({ rapporto: 'Dipendente', soggettoId: null });
    expect(trova('campo-fornitore')).toBeNull();
  });

  it('salva il collaboratore con il fornitore scelto', async () => {
    api.dipendente.mockResolvedValue({ ...paolo, rapporto: 'Dipendente', soggettoId: null, soggetto: null });
    api.salvaDipendente.mockResolvedValue(paolo);
    stipendi.costoEffettivo.mockResolvedValue(null as never);
    const { c, trova, aggiorna } = await apri('9');

    c.cambiaRapporto('Collaboratore');
    c.scegliFornitore({ id: 41, etichetta: 'Neri Impianti' });
    await c.salva(c.form()!);
    await aggiorna();

    expect(api.salvaDipendente).toHaveBeenCalledWith(
      expect.objectContaining({ rapporto: 'Collaboratore', soggettoId: 41, ruolo: 'Operatore' }),
      9,
    );
    expect(trova('titolo-costi')!.textContent).toContain('Tariffa oraria concordata');
  });

  it('per un collaboratore mostra la tariffa concordata e non chiede il costo effettivo', async () => {
    api.dipendente.mockResolvedValue(paolo);
    const { trova } = await apri('9');

    expect(trova('campo-fornitore')!.textContent).toContain('Neri Impianti');
    expect(trova('titolo-costi')!.textContent).toContain('Tariffa oraria concordata');
    expect(stipendi.costoEffettivo).not.toHaveBeenCalled();
  });
});

describe('Costi della commessa', () => {
  const api = { costi: vi.fn(async () => [] as unknown[]), salvaCosto: vi.fn(async () => undefined) };
  const nomi = vi.fn(async () => [
    { id: 9, nome: 'Paolo', cognome: 'Neri', rapporto: 'Collaboratore' },
    { id: 2, nome: 'Luca', cognome: 'Verdi', rapporto: 'Dipendente' },
  ]);
  const apri = () =>
    monta(
      CommessaCostiComponent,
      [
        { provide: ConsuntivoService, useValue: api },
        { provide: SoggettiService, useValue: {} },
        { provide: FascicoloService, useValue: { dipendenti: nomi } },
      ],
      { commessaId: 5 },
    );
  const scegli = (campo: HTMLSelectElement, testo: string) => {
    campo.selectedIndex = Array.from(campo.options).findIndex((o) => o.textContent!.includes(testo));
    campo.dispatchEvent(new Event('change'));
  };

  it('offre i soli collaboratori, avvisa sulle ore e invia la persona', async () => {
    const { c, trova, aggiorna } = await apri();
    c.nuovo();
    await aggiorna();
    const campo = trova<HTMLSelectElement>('costo-collaboratore')!;
    expect(Array.from(campo.options).map((o) => o.textContent!.trim())).toEqual(['Nessuno', 'Paolo Neri']);
    expect(trova('avviso-a-corpo')).toBeNull();

    scegli(campo, 'Paolo');
    await aggiorna();
    expect(trova('avviso-a-corpo')!.textContent).toContain('non genereranno altro costo');

    c.form.update((f) => f && { ...f, descrizione: 'Impianto' });
    c.importo = '600';
    await c.salva();
    expect(api.salvaCosto).toHaveBeenCalledWith(5, expect.objectContaining({ collaboratoreId: 9, importo: 600 }), null);
  });

  it('su un acquisto diretto il collaboratore non si sceglie e non si invia', async () => {
    const { c, trova, aggiorna } = await apri();
    c.nuovo();
    await aggiorna();
    scegli(trova<HTMLSelectElement>('costo-collaboratore')!, 'Paolo');
    scegli(trova<HTMLSelectElement>('costo-tipo')!, 'Acquisto diretto');
    await aggiorna();
    expect(trova('costo-collaboratore')).toBeNull();
    expect(trova('avviso-a-corpo')).toBeNull();

    c.form.update((f) => f && { ...f, descrizione: 'Viti' });
    c.importo = '5';
    await c.salva();
    expect(api.salvaCosto).toHaveBeenCalledWith(5, expect.objectContaining({ collaboratoreId: null }), null);
  });

  it('in modifica conserva un collaboratore disattivato', async () => {
    const costo = {
      id: 3,
      tipo: 'LavorazioneEsterna' as const,
      descrizione: 'Impianto',
      data: '2027-03-10',
      importo: 600,
      fornitoreId: 42,
      fornitore: 'Sala',
      riferimento: null,
      collaboratoreId: 12,
      collaboratore: 'Sara Sala',
    };
    api.costi.mockResolvedValueOnce([costo]);
    const { c, el, trova, aggiorna } = await apri();
    expect(el.textContent).toContain('a corpo di Sara Sala');
    c.modifica(costo);
    await aggiorna();
    const campo = trova<HTMLSelectElement>('costo-collaboratore')!;
    expect(campo.options[campo.selectedIndex].textContent).toContain('Sara Sala');
  });
});

it('Il consuntivo spiega le ore a corpo', async () => {
  const costi = { manodopera: 0, materiali: 0, altro: 600, totale: 600 };
  const consuntivo = {
    conPreventivo: false,
    ricavo: 0,
    origineRicavo: 'DaFatturare',
    previsto: costi,
    effettivo: costi,
    margine: -600,
    minuti: 600,
    minutiACorpo: 600,
    mancanze: [],
    articoli: [],
    lavorazioni: [],
  };
  const { trova } = await monta(
    CommessaConsuntivoComponent,
    [
      { provide: ConsuntivoService, useValue: { consuntivo: async () => consuntivo } },
      { provide: AziendaCorrenteService, useValue: { amministratore: signal(false) } },
    ],
    { commessaId: 5 },
  );
  expect(trova('ore-a-corpo')!.textContent).toContain('10 h a corpo');
});

describe('Ore del mese', () => {
  const riga = (id: number, nome: string, assenza: number) => ({
    id,
    nome,
    oreGiornata: 8,
    totali: { minutiLavorati: 2400, assenze: [{ tipo: 'Altro', minuti: assenza }], minutiTotali: 2400 + assenza },
  });
  const apri = (collaboratori: unknown[]) =>
    monta(OreMesePage, [
      {
        provide: PeriodiService,
        useValue: {
          periodo: async () => ({
            stato: 'Aperto',
            registro: [],
            anomalie: [],
            kpi: { registrazioni: 1, minuti: 60, minutiAttivitaInterne: 0, dipendenti: 1 },
          }),
          prospetto: async () => ({
            provvisorio: true,
            dipendenti: [riga(2, 'Luca Verdi', 0)],
            collaboratori,
            totali: riga(0, '', 0).totali,
          }),
        },
      },
    ]);

  it('tiene i collaboratori in un blocco a parte, con le sole indisponibilità', async () => {
    const { trova } = await apri([riga(9, 'Paolo Neri', 480)]);
    expect(trova('prospetto')!.textContent).not.toContain('Paolo');
    expect(trova('collaboratore-riga')!.textContent).toContain('Paolo Neri');
    expect(trova('collaboratore-riga')!.textContent).toContain('Indisponibile 8,00');
  });

  it('senza collaboratori il blocco non compare', async () => {
    expect((await apri([])).trova('prospetto-collaboratori')).toBeNull();
  });
});

describe('Storico in Officina', () => {
  const api = {
    ore: async () => [],
    creaAssenza: vi.fn(async () => []),
    assenze: async () => [
      { id: 1, dipendenteId: 9, data: '2027-03-12', tipo: 'Altro', giornataIntera: true, minuti: null, note: null },
    ],
  };
  const apri = async (collaboratore: boolean | undefined) => {
    const m = await monta(StoricoOfficinaPage, [
      { provide: OreService, useValue: api },
      { provide: SincronizzazioneService, useValue: { salvaOre: async () => undefined, oreLocali: async () => [] } },
      { provide: ConnessioneService, useValue: { online: signal(true) } },
      { provide: AziendaCorrenteService, useValue: { corrente: signal({ collaboratore }) } },
    ]);
    await m.c.ionViewWillEnter();
    await m.aggiorna();
    return m;
  };

  it('un collaboratore registra solo indisponibilità', async () => {
    const { c, trova } = await apri(true);
    expect(trova('titolo-assenze')!.textContent).toBe('Indisponibilità');
    expect(trova('assenza')!.textContent).toContain('Indisponibile');
    expect(trova('assenza-tipo')).toBeNull();
    await c.creaAssenza();
    expect(api.creaAssenza).toHaveBeenCalledWith(expect.objectContaining({ tipo: 'Altro' }));
  });

  it('un dipendente sceglie il tipo, come prima', async () => {
    const { c, trova } = await apri(undefined);
    expect(trova('titolo-assenze')!.textContent).toBe('Assenze');
    expect(trova('assenza-tipo')).not.toBeNull();
    await c.creaAssenza();
    expect(api.creaAssenza).toHaveBeenCalledWith(expect.objectContaining({ tipo: 'Ferie' }));
  });
});

describe('Riepilogo dei collaboratori', () => {
  const dati: RiepilogoCollaboratori = {
    dal: '2027-01',
    al: '2027-03',
    righe: [
      {
        soggettoId: 41,
        fornitore: 'Neri Impianti',
        persone: [
          { dipendenteId: 9, nome: 'Paolo Neri', minutiAOre: 600, minutiACorpo: 300, minutiSenzaTariffa: 60 },
          { dipendenteId: 11, nome: 'Sara Neri', minutiAOre: 0, minutiACorpo: 0, minutiSenzaTariffa: 0 },
        ],
        aOre: 280,
        aCorpo: 600,
        maturato: 880,
        fatturato: 500,
        differenza: 380,
        parziale: true,
      },
    ],
  };
  const riepilogo = vi.fn();
  const apri = () => monta(CollaboratoriPage, [{ provide: CollaboratoriService, useValue: { riepilogo } }]);

  it('mostra una riga per fornitore con persone, importi, parziale e collegamento alle fatture', async () => {
    riepilogo.mockResolvedValue(dati);
    const { el, trova } = await apri();
    const [dal, al] = riepilogo.mock.calls[0] as [string, string];
    expect(dal).toBe(`${al.slice(0, 4)}-01`);
    expect(el.querySelectorAll('[data-testid="riga-collaboratore"]').length).toBe(1);
    expect(el.querySelectorAll('[data-testid="persona"]').length).toBe(2);
    expect(trova('maturato')!.textContent).toContain('880,00');
    expect(trova('differenza')!.textContent).toContain('380,00');
    expect(trova('parziale')).not.toBeNull();
    expect(trova('persona')!.textContent).toContain('1 h senza tariffa');
    expect(el.textContent).toContain('contributi');
    expect(trova('fatture')!.getAttribute('href')).toBe('/gestione/fatture-fornitori?q=Neri%20Impianti');
  });

  it('senza collaboratori lo dice', async () => {
    riepilogo.mockResolvedValue({ ...dati, righe: [] });
    expect((await apri()).trova('nessuno')).not.toBeNull();
  });

  it('in caso di errore mostra il messaggio e nessun importo', async () => {
    riepilogo.mockResolvedValueOnce(dati).mockRejectedValueOnce(new Error('giù'));
    const { c, trova, aggiorna } = await apri();
    await c.carica();
    await aggiorna();
    expect(trova('errore')!.textContent).not.toBe('');
    expect(trova('riga-collaboratore')).toBeNull();
    expect(trova('nessuno')).toBeNull();
  });
});
