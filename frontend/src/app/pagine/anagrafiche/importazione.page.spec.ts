import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { ConnessioneService } from '../../core/connessione.service';
import type { AnteprimaImportazione, ElementoAnteprima } from '../../core/importazioni.service';
import { ImportazioniService } from '../../core/importazioni.service';

import { ImportazionePage } from './importazione.page';

const valido = (riga: number): ElementoAnteprima => ({
  righe: [riga],
  stato: 'Valido',
  errori: [],
  descrizione: `Mezzo ${riga}`,
  dati: { riga, nome: `Mezzo ${riga}` },
});
const inErrore = (riga: number): ElementoAnteprima => ({
  righe: [riga],
  stato: 'Errore',
  errori: [`Riga ${riga}: Ripetuto alla riga 2`],
  descrizione: `Mezzo ${riga}`,
  dati: null,
});
const giaPresente = (riga: number): ElementoAnteprima => ({ ...valido(riga), stato: 'GiaPresente' });

const anteprima = (elementi: ElementoAnteprima[]): AnteprimaImportazione => ({
  elementi,
  valide: elementi.filter((e) => e.stato === 'Valido').length,
  errori: elementi.filter((e) => e.stato === 'Errore').length,
  giaPresenti: elementi.filter((e) => e.stato === 'GiaPresente').length,
});

const errore = (status: number) => new HttpErrorResponse({ status, error: { title: 'x' } });

describe('ImportazionePage', () => {
  let fixture: ComponentFixture<ImportazionePage>;
  let pagina: ImportazionePage;
  const online = signal(true);
  const servizio = { scaricaModello: vi.fn(), anteprima: vi.fn(), conferma: vi.fn() };
  const anagrafiche = { ricalcolaDistanze: vi.fn() };

  async function monta(anagrafica = 'mezzi') {
    await TestBed.configureTestingModule({
      imports: [ImportazionePage],
      providers: [
        provideRouter([]),
        provideIonicAngular(),
        { provide: ImportazioniService, useValue: servizio },
        { provide: AnagraficheService, useValue: anagrafiche },
        { provide: ConnessioneService, useValue: { online } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ anagrafica }) } } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(ImportazionePage);
    pagina = fixture.componentInstance;
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const pulsante = (id: string) => el().querySelector(`[data-testid="${id}"]`) as HTMLIonButtonElement | null;

  async function caricaAnteprima(a: AnteprimaImportazione) {
    servizio.anteprima.mockResolvedValue(a);
    await pagina.carica(new File(['x'], 'mezzi.xlsx'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    online.set(true);
    vi.clearAllMocks();
  });

  it("titolo dall'anagrafica della rotta", async () => {
    await monta('tipi-attivita');
    expect(el().textContent).toContain('Importa tipi di attività');
  });

  it('importa le unità di misura', async () => {
    await monta('unita-misura');
    expect(el().textContent).toContain('Importa unità di misura');
    await caricaAnteprima(anteprima([valido(2)]));
    servizio.conferma.mockResolvedValue({ creati: 1 });
    await pagina.importa();
    expect(servizio.conferma).toHaveBeenCalledWith('unita-misura', [{ riga: 2, nome: 'Mezzo 2' }]);
    fixture.detectChanges();
    expect(el().querySelector('[data-testid="esito"]')?.textContent).toContain('1 unità di misura importata');
  });

  it('elementi validi preselezionati: Importa abilitato e conferma solo dei dati scelti', async () => {
    await monta();
    await caricaAnteprima(anteprima([valido(2), valido(3), giaPresente(4)]));
    expect(pagina.selezionati().length).toBe(2);
    expect(pagina.puoImportare()).toBe(true);
    // Solo i Validi hanno la casella.
    expect(el().querySelectorAll('[data-testid="seleziona"]').length).toBe(2);
    expect(el().textContent).toContain('Già presente');

    pagina.alterna(pagina.anteprima()!.elementi[0], false);
    expect(pagina.selezionati().map((e) => e.righe[0])).toEqual([3]);

    servizio.conferma.mockResolvedValue({ creati: 1 });
    await pagina.importa();
    expect(servizio.conferma).toHaveBeenCalledWith('mezzi', [{ riga: 3, nome: 'Mezzo 3' }]);
    fixture.detectChanges();
    expect(el().querySelector('[data-testid="esito"]')?.textContent).toContain('1 mezzo importato');
    // Per i mezzi non c'è calcolo delle distanze.
    expect(anagrafiche.ricalcolaDistanze).not.toHaveBeenCalled();
  });

  it('Importa disabilitato con errori, senza selezione o durante la richiesta', async () => {
    await monta();
    await caricaAnteprima(anteprima([valido(2), inErrore(3)]));
    expect(pagina.puoImportare()).toBe(false);
    expect(pulsante('importa')?.disabled).toBe(true);
    expect(el().textContent).toContain('Riga 3: Ripetuto alla riga 2');

    await caricaAnteprima(anteprima([valido(2)]));
    expect(pagina.puoImportare()).toBe(true);
    pagina.alterna(pagina.anteprima()!.elementi[0], false);
    expect(pagina.puoImportare()).toBe(false);

    pagina.alterna(pagina.anteprima()!.elementi[0], true);
    let rispondi!: (v: unknown) => void;
    servizio.conferma.mockReturnValue(new Promise((r) => (rispondi = r)));
    const p = pagina.importa();
    expect(pagina.puoImportare()).toBe(false);
    rispondi({ creati: 1 });
    await p;
  });

  it('offline: avviso e azioni disabilitate', async () => {
    online.set(false);
    await monta();
    expect(el().querySelector('[data-testid="avviso-offline"]')?.textContent).toContain('richiede la connessione');
    expect(pulsante('scarica-modello')?.disabled).toBe(true);
    expect(pulsante('scegli-file')?.disabled).toBe(true);
    await pagina.scaricaModello();
    expect(servizio.scaricaModello).not.toHaveBeenCalled();
  });

  it('file rifiutato: messaggio del server, nessuna anteprima', async () => {
    await monta();
    servizio.anteprima.mockRejectedValue(
      new HttpErrorResponse({
        status: 400,
        error: { errors: { file: ['Colonne mancanti nella prima riga: Cognome, Email.'] } },
      }),
    );
    await pagina.carica(new File(['x'], 'x.xlsx'));
    fixture.detectChanges();
    expect(pagina.anteprima()).toBeNull();
    expect(el().querySelector('[data-testid="errore"]')?.textContent).toContain('Cognome, Email');
  });

  describe("clienti: distanze dopo l'importazione", () => {
    async function importaClienti() {
      await monta('clienti');
      await caricaAnteprima(anteprima([valido(2)]));
      servizio.conferma.mockResolvedValue({ creati: 30 });
      await pagina.importa();
      fixture.detectChanges();
    }

    it('a blocchi fino a rimanenti = 0, con avanzamento', async () => {
      const avanzamenti: unknown[] = [];
      anagrafiche.ricalcolaDistanze.mockImplementation(() => {
        avanzamenti.push(pagina.distanze());
        const rimanenti = [40, 20, 0][anagrafiche.ricalcolaDistanze.mock.calls.length - 1];
        return Promise.resolve({ elaborati: 20, rimanenti });
      });
      await importaClienti();
      expect(anagrafiche.ricalcolaDistanze).toHaveBeenCalledTimes(3);
      expect(avanzamenti[1]).toEqual({ stato: 'inCorso', fatte: 20, totale: 60 });
      expect(avanzamenti[2]).toEqual({ stato: 'inCorso', fatte: 40, totale: 60 });
      expect(pagina.distanze()).toEqual({ stato: 'fatto', fatte: 60 });
      expect(el().textContent).toContain('30 clienti importati');
    });

    it('409: invita a impostare la sede', async () => {
      anagrafiche.ricalcolaDistanze.mockRejectedValue(errore(409));
      await importaClienti();
      expect(pagina.distanze()).toEqual({ stato: 'sedeMancante' });
      const d = el().querySelector('[data-testid="distanze"]')!;
      expect(d.textContent).toContain('sede');
      expect(d.querySelector('a')?.getAttribute('href')).toBe('/impostazioni');
    });

    it('503: riprova dalle Impostazioni', async () => {
      anagrafiche.ricalcolaDistanze.mockRejectedValue(errore(503));
      await importaClienti();
      expect(pagina.distanze()).toEqual({ stato: 'nonDisponibile' });
      expect(el().querySelector('[data-testid="distanze"]')?.textContent).toContain('riprova');
    });
  });
});
