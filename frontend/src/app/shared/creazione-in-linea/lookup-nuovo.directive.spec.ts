import { Component, inject, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { IonSelect, IonSelectOption, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';

import { CreazioneInLineaService } from './creazione-in-linea.service';
import { LookupNuovoDirective, NUOVO } from './lookup-nuovo.directive';

@Component({
  imports: [IonSelect, IonSelectOption, LookupNuovoDirective],
  template: `
    <ion-select id="singolo" appLookupNuovo="mezzo" [value]="scelta()" (scelto)="imposta($event)">
      <ion-select-option [value]="1">Uno</ion-select-option>
      @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
    </ion-select>
    <ion-select id="multiplo" appLookupNuovo="attivita" [multiple]="true" [value]="molte()" (scelto)="molte.set($any($event))">
      <ion-select-option [value]="1">Uno</ion-select-option>
      @if (azienda.amministratore()) { <ion-select-option [value]="NUOVO">+ Nuovo…</ion-select-option> }
    </ion-select>`,
})
class OspiteComponent {
  readonly azienda = inject(AziendaCorrenteService);
  readonly NUOVO = NUOVO;
  readonly scelta = signal<number | null>(1);
  readonly molte = signal<number[]>([1]);
  readonly ricevuti: unknown[] = [];
  imposta(v: unknown) {
    this.ricevuti.push(v);
    this.scelta.set(v as number);
  }
}

describe('LookupNuovoDirective', () => {
  const crea = vi.fn(async (): Promise<{ id: number } | null> => null);
  const amministratore = signal(true);

  async function monta() {
    await TestBed.configureTestingModule({
      imports: [OspiteComponent],
      providers: [
        provideIonicAngular(),
        { provide: CreazioneInLineaService, useValue: { crea } },
        { provide: AziendaCorrenteService, useValue: { amministratore } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(OspiteComponent);
    fixture.detectChanges();
    const el = (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`#${id}`) as HTMLElement & { value: unknown };
    /** Come l'ion-select: prima cambia il valore, poi emette `ionChange`. */
    const scegli = async (id: string, value: unknown) => {
      el(id).value = value;
      el(id).dispatchEvent(new CustomEvent('ionChange', { detail: { value } }));
      await fixture.whenStable();
      fixture.detectChanges();
    };
    return { ospite: fixture.componentInstance, el, scegli };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    amministratore.set(true);
  });

  it('inoltra una scelta normale', async () => {
    const { ospite, scegli } = await monta();
    await scegli('singolo', 2);
    expect(ospite.ricevuti).toEqual([2]);
    expect(crea).not.toHaveBeenCalled();
  });

  it('annullando ripristina il valore visualizzato e non inoltra nulla', async () => {
    const { ospite, el, scegli } = await monta();
    await scegli('singolo', NUOVO);
    expect(crea).toHaveBeenCalledWith('mezzo', {});
    expect(el('singolo').value).toBe(1);
    expect(ospite.ricevuti).toEqual([]);
  });

  it('salvando inoltra l\'id della nuova voce, mai la sentinella', async () => {
    crea.mockResolvedValueOnce({ id: 9 });
    const { ospite, scegli } = await monta();
    await scegli('singolo', NUOVO);
    expect(ospite.ricevuti).toEqual([9]);
  });

  it('nel multiplo aggiunge l\'id alla selezione', async () => {
    crea.mockResolvedValueOnce({ id: 9 });
    const { ospite, el, scegli } = await monta();
    await scegli('multiplo', [1, NUOVO]);
    expect(ospite.molte()).toEqual([1, 9]);
    expect(el('multiplo').value).toEqual([1, 9]);

    await scegli('multiplo', [1, 9, NUOVO]);
    expect(ospite.molte()).toEqual([1, 9]);
  });

  it('per l\'Operatore l\'opzione non c\'è', async () => {
    amministratore.set(false);
    const { el } = await monta();
    expect([...el('singolo').querySelectorAll('ion-select-option')].map((o) => o.textContent)).toEqual(['Uno']);
  });
});
