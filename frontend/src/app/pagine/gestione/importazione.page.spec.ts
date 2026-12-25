import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import type { ComponentFixture } from '@angular/core/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { ConnessioneService } from '../../core/connessione.service';
import type { AnteprimaImportazione, ElementoAnteprima } from '../../core/importazioni.service';
import { ImportazioniService } from '../../core/importazioni.service';

import { ImportazionePage } from './importazione.page';

const valido = (riga: number): ElementoAnteprima => ({
  righe: [riga],
  stato: 'Valido',
  errori: [],
  descrizione: `Riga ${riga}`,
  dati: { riga, nome: `Riga ${riga}` },
});
const inErrore = (riga: number): ElementoAnteprima => ({
  righe: [riga],
  stato: 'Errore',
  errori: [`Riga ${riga}: Ripetuto alla riga 2`],
  descrizione: `Riga ${riga}`,
  dati: null,
});
const giaPresente = (riga: number): ElementoAnteprima => ({ ...valido(riga), stato: 'GiaPresente' });

const anteprima = (elementi: ElementoAnteprima[]): AnteprimaImportazione => ({
  elementi,
  valide: elementi.filter((e) => e.stato === 'Valido').length,
  errori: elementi.filter((e) => e.stato === 'Errore').length,
  giaPresenti: elementi.filter((e) => e.stato === 'GiaPresente').length,
});

describe('ImportazionePage', () => {
  let fixture: ComponentFixture<ImportazionePage>;
  let pagina: ImportazionePage;
  const online = signal(true);
  const servizio = { scaricaModello: vi.fn(), anteprima: vi.fn(), conferma: vi.fn() };

  async function monta(anagrafica = 'dipendenti') {
    await TestBed.configureTestingModule({
      imports: [ImportazionePage],
      providers: [
        provideRouter([]),
        provideIonicAngular(),
        { provide: ImportazioniService, useValue: servizio },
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
    await pagina.carica(new File(['x'], 'dipendenti.xlsx'));
    fixture.detectChanges();
  }

  beforeEach(() => {
    online.set(true);
    vi.clearAllMocks();
  });

  it("titolo dall'anagrafica della rotta", async () => {
    await monta('dipendenti');
    expect(el().textContent).toContain('Importa dipendenti');
  });

  it('importa le unità di misura', async () => {
    await monta('unita-misura');
    expect(el().textContent).toContain('Importa unità di misura');
    await caricaAnteprima(anteprima([valido(2)]));
    servizio.conferma.mockResolvedValue({ creati: 1 });
    await pagina.importa();
    expect(servizio.conferma).toHaveBeenCalledWith('unita-misura', [{ riga: 2, nome: 'Riga 2' }]);
    fixture.detectChanges();
    expect(el().querySelector('[data-testid="esito"]')?.textContent).toContain('1 unità di misura importata');
  });

  it('avvisa che il codice degli articoli è assegnato alla conferma', async () => {
    await monta('articoli');
    const nota = el().querySelector('[data-testid="nota"]')?.textContent;
    expect(nota).toContain('assegnato alla conferma');
    expect(nota).toContain('importa prima le categorie');
  });

  it('importa le categorie di articolo e torna alle categorie', async () => {
    await monta('categorie');
    expect(el().textContent).toContain('Importa categorie di articolo');
    expect(el().querySelector('[data-testid="nota"]')?.textContent).toContain('prefisso');
    expect(pagina.elenco()).toBe('/gestione/categorie-articolo');
    await caricaAnteprima(anteprima([valido(2)]));
    servizio.conferma.mockResolvedValue({ creati: 1 });
    await pagina.importa();
    expect(servizio.conferma).toHaveBeenCalledWith('categorie', [{ riga: 2, nome: 'Riga 2' }]);
    fixture.detectChanges();
    expect(el().querySelector('[data-testid="esito"]')?.textContent).toContain('1 categoria importata');
  });

  it.each([
    ['tipi-lavorazione', 'Importa tipi di lavorazione', '/gestione/tipi-lavorazione'],
    ['aliquote-iva', 'Importa aliquote IVA', '/gestione/aliquote-iva'],
  ])('titolo ed elenco di %s', async (anagrafica, titolo, elenco) => {
    await monta(anagrafica);
    expect(el().textContent).toContain(titolo);
    expect(pagina.elenco()).toBe(elenco);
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
    expect(servizio.conferma).toHaveBeenCalledWith('dipendenti', [{ riga: 3, nome: 'Riga 3' }]);
    fixture.detectChanges();
    expect(el().querySelector('[data-testid="esito"]')?.textContent).toContain('1 dipendente importato');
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
});
