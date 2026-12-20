import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { vi } from 'vitest';

import { CampoRicercaComponent, Voce } from './campo-ricerca.component';

const VOCI: Voce[] = [
  { id: 1, etichetta: 'Pompa acqua' },
  { id: 2, etichetta: 'Pompa gasolio' },
];

const cerca = vi.fn(async (q: string) => VOCI.filter((v) => v.etichetta.toLowerCase().includes(q.toLowerCase())));
const nuovi: string[] = [];

@Component({
  imports: [CampoRicercaComponent, ReactiveFormsModule],
  template: `
    <form>
      <app-campo-ricerca
        etichetta="Articolo"
        [cerca]="cerca"
        [ritardo]="0"
        nuovo="+ Nuovo…"
        [formControl]="controllo"
        (nuovoRichiesto)="nuovo($event)"
      />
      <input id="quantita" />
    </form>
  `,
})
class Ospite {
  readonly controllo = new FormControl<Voce | null>(null);
  readonly cerca = cerca;
  nuovo(testo: string) {
    nuovi.push(testo);
  }
}

describe('CampoRicercaComponent (tastiera)', () => {
  let fixture: ComponentFixture<Ospite>;

  beforeEach(async () => {
    cerca.mockClear();
    nuovi.length = 0;
    fixture = TestBed.createComponent(Ospite);
    await aggiorna();
    campo().focus();
  });

  async function aggiorna() {
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 5));
    fixture.detectChanges();
  }

  const campo = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('[role="combobox"]')!;
  const voci = () => Array.from(document.querySelectorAll('[role="option"]'));
  const scelta = () => fixture.componentInstance.controllo.value;

  async function scrivi(testo: string) {
    campo().value = testo;
    campo().dispatchEvent(new Event('input'));
    await aggiorna();
  }

  async function premi(key: string) {
    const evento = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
    campo().dispatchEvent(evento);
    await aggiorna();
    return evento;
  }

  it('scrive, scende con la freccia, preme Invio: sceglie e passa al campo successivo', async () => {
    await scrivi('pompa');
    expect(cerca).toHaveBeenLastCalledWith('pompa');
    expect(campo().getAttribute('aria-expanded')).toBe('true');

    await premi('ArrowDown');
    await premi('ArrowDown');
    expect(campo().getAttribute('aria-activedescendant')).toBe(voci()[1].id);
    const invio = await premi('Enter');

    expect(invio.defaultPrevented).toBe(true); // il form non viene inviato
    expect(scelta()).toEqual(VOCI[1]);
    expect(campo().value).toBe('Pompa gasolio');
    expect(voci()).toHaveLength(0);
    expect(document.activeElement?.id).toBe('quantita');
  });

  it('le frecce girano in tondo, comprese le voci "+ Nuovo…"', async () => {
    await scrivi('pompa');
    await premi('ArrowUp');
    expect(campo().getAttribute('aria-activedescendant')).toBe(voci()[2].id);
    await premi('ArrowDown');
    expect(campo().getAttribute('aria-activedescendant')).toBe(voci()[0].id);
  });

  it('Esc chiude e ripristina la scelta di prima', async () => {
    fixture.componentInstance.controllo.setValue(VOCI[0]);
    await aggiorna();
    await scrivi('gas');

    const esc = await premi('Escape');

    expect(esc.defaultPrevented).toBe(true);
    expect(voci()).toHaveLength(0);
    expect(campo().value).toBe('Pompa acqua');
    expect(scelta()).toEqual(VOCI[0]);
  });

  it('la freccia apre l’elenco completo', async () => {
    await premi('ArrowDown');
    expect(cerca).toHaveBeenLastCalledWith('');
    expect(voci()).toHaveLength(3);
  });

  it('"+ Nuovo…" si sceglie da tastiera e riporta il testo scritto', async () => {
    await scrivi('boiler');
    expect(document.body.textContent).toContain('Nessun risultato');
    await premi('ArrowDown');
    await premi('Enter');
    expect(nuovi).toEqual(['boiler']);
    expect(scelta()).toBeNull();
  });

  it('cancellando il testo e uscendo la scelta si annulla', async () => {
    fixture.componentInstance.controllo.setValue(VOCI[0]);
    await aggiorna();
    await scrivi('');
    await premi('Tab');
    campo().blur();
    await aggiorna();
    expect(scelta()).toBeNull();
  });
});
