import { BreakpointObserver } from '@angular/cdk/layout';
import { Location } from '@angular/common';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideIonicAngular } from '@ionic/angular';
import { of } from 'rxjs';
import { vi } from 'vitest';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import type { QueryElenco } from '../../core/modelli';
import { Colonna, ElencoComponent } from './elenco.component';

interface Riga {
  id: number;
  nome: string;
  email: string;
  attivo: boolean;
}

const RIGHE: Riga[] = [
  { id: 1, nome: 'Anna', email: 'anna@test.it', attivo: true },
  { id: 2, nome: 'Bruno', email: 'bruno@test.it', attivo: false },
];

const carica = vi.fn(async (_q: QueryElenco) => ({ elementi: RIGHE, totale: 120 }));
const riattivati: Riga[] = [];

@Component({
  imports: [ElencoComponent],
  template: `<app-elenco
    [colonne]="colonne"
    [carica]="carica"
    [collegamento]="collegamento"
    (riattiva)="riattiva($event)"
  />`,
})
class Ospite {
  readonly colonne: Colonna<Riga>[] = [
    { chiave: 'nome', titolo: 'Nome', valore: (r) => r.nome, ordinabile: true },
    { chiave: 'email', titolo: 'Email', valore: (r) => r.email },
  ];
  readonly carica = carica;
  readonly collegamento = (r: Riga) => ['/righe', r.id];
  riattiva(r: Riga) {
    riattivati.push(r);
  }
}

@Component({ template: 'scheda' })
class Scheda {}

describe('ElencoComponent', () => {
  let harness: RouterTestingHarness;

  async function monta(url = '/righe', stretto = false) {
    TestBed.configureTestingModule({
      providers: [
        provideIonicAngular(),
        provideRouter([
          { path: 'righe', component: Ospite },
          { path: 'righe/:id', component: Scheda },
        ]),
        { provide: AziendaCorrenteService, useValue: { aziendaId: signal(1) } },
        { provide: BreakpointObserver, useValue: { observe: () => of({ matches: stretto, breakpoints: {} }) } },
      ],
    });
    harness = await RouterTestingHarness.create(url);
    // Senza il bootstrap dell'app, il tasto Indietro non sarebbe ascoltato dal router.
    TestBed.inject(Router).setUpLocationChangeListener();
    await aggiorna();
  }

  async function aggiorna() {
    harness.detectChanges();
    await harness.fixture.whenStable();
    await new Promise((r) => setTimeout(r));
    harness.detectChanges();
  }

  const el = () => harness.routeNativeElement!;
  const trova = <T extends Element = HTMLElement>(selettore: string) => el().querySelector(selettore) as unknown as T;
  const url = () => TestBed.inject(Location).path();
  const ultima = () => carica.mock.lastCall![0];

  beforeEach(() => {
    carica.mockClear();
    riattivati.length = 0;
  });

  it('carica la prima pagina con i soli attivi', async () => {
    await monta();
    expect(carica).toHaveBeenCalledTimes(1);
    expect(ultima()).toEqual({ q: '', ordina: '', pagina: 1, disattivati: false });
    expect(el().querySelectorAll('[data-testid="riga"]')).toHaveLength(2);
    expect(trova('[data-testid="intervallo"]').textContent).toBe('1–2 di 120');
  });

  it('riprende ricerca, ordine, pagina e filtro dall’indirizzo', async () => {
    await monta('/righe?q=an&ordina=-nome&pagina=2&disattivati=1');
    expect(ultima()).toEqual({ q: 'an', ordina: '-nome', pagina: 2, disattivati: true });
    expect(trova('th').getAttribute('aria-sort')).toBe('descending');
  });

  it('tornando indietro dalla scheda ritrova lo stesso stato', async () => {
    await monta('/righe?q=an&pagina=2');
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/righe/1');
    await aggiorna();

    TestBed.inject(Location).back();
    await aggiorna();

    // La pagina dell'elenco si ricrea e richiede di nuovo i dati.
    await vi.waitFor(() => expect(carica).toHaveBeenCalledTimes(2));
    expect(url()).toBe('/righe?q=an&pagina=2');
    await aggiorna();
    expect(ultima()).toEqual({ q: 'an', ordina: '', pagina: 2, disattivati: false });
  });

  it('da tastiera: intestazioni e pagine sono pulsanti, ogni riga ha un collegamento', async () => {
    await monta();
    const intestazione = trova<HTMLButtonElement>('[data-testid="ordina-nome"]');
    expect(intestazione.tagName).toBe('BUTTON');
    intestazione.focus();
    expect(document.activeElement).toBe(intestazione);

    // Invio o spazio su un pulsante nativo generano il click.
    intestazione.click();
    await aggiorna();
    expect(url()).toBe('/righe?ordina=nome');
    trova<HTMLButtonElement>('[data-testid="ordina-nome"]').click();
    await aggiorna();
    expect(url()).toBe('/righe?ordina=-nome');

    const collegamento = trova<HTMLAnchorElement>('[data-testid="riga"] a');
    expect(collegamento.getAttribute('href')).toBe('/righe/1');
    collegamento.focus();
    expect(document.activeElement).toBe(collegamento);
  });

  it('cambiando ricerca o filtro si torna alla prima pagina', async () => {
    await monta('/righe?pagina=3');
    const elenco = harness.fixture.debugElement.query((d) => d.componentInstance instanceof ElencoComponent)
      .componentInstance as ElencoComponent<Riga>;
    elenco.cercato('brù');
    await aggiorna();
    expect(ultima()).toEqual({ q: 'brù', ordina: '', pagina: 1, disattivati: false });

    elenco.mostraDisattivati(true);
    await aggiorna();
    expect(ultima()).toEqual({ q: 'brù', ordina: '', pagina: 1, disattivati: true });
  });

  it('i disattivati sono riconoscibili e si riattivano', async () => {
    await monta();
    const riga = el().querySelectorAll('[data-testid="riga"]')[1];
    expect(riga.textContent).toContain('Disattivato');
    riga.querySelector<HTMLElement>('[data-testid="riattiva"]')!.click();
    expect(riattivati).toEqual([RIGHE[1]]);
  });

  it('sullo schermo stretto mostra schede al posto della tabella', async () => {
    await monta('/righe', true);
    expect(el().querySelector('table')).toBeNull();
    const schede = el().querySelectorAll('li[data-testid="riga"]');
    expect(schede).toHaveLength(2);
    expect(schede[0].textContent).toContain('anna@test.it');
  });
});
