import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AssenzeService, COLORI_ASSENZA } from '../../core/assenze.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { isoData } from '../../core/formati';
import { InterventiService } from '../../core/interventi.service';
import { Assenza } from '../../core/modelli';
import { StatoMeseService } from '../../core/periodi.service';
import { StoricoPage } from './storico.page';

describe('StoricoPage: mesi e giorni futuri', () => {
  // Due mesi avanti, il 10 e l'11 (le celle dipendono dal mese mostrato).
  const futuro = new Date(new Date().getFullYear(), new Date().getMonth() + 2, 1);
  const iso = (g: number) => isoData(new Date(futuro.getFullYear(), futuro.getMonth(), g));
  const ferie = (id: number, g: number): Assenza =>
    ({ id, data: iso(g), tipo: 'Ferie', giornataIntera: true, minuti: null, note: null }) as Assenza;
  const elencoAssenze = vi.fn(async (_dal: string, _al: string) => [ferie(1, 10), ferie(2, 11)]);

  async function monta() {
    await TestBed.configureTestingModule({
      imports: [StoricoPage],
      providers: [
        provideRouter([]), provideIonicAngular(),
        { provide: InterventiService, useValue: { riepilogoMese: async (anno: number, mese: number) => ({ anno, mese, minutiTotali: 0, giorni: [] }) } },
        { provide: AssenzeService, useValue: { elenco: elencoAssenze } },
        { provide: StatoMeseService, useValue: { leggi: async () => ({ modificabile: true }) } },
        { provide: AziendaCorrenteService, useValue: { registraOre: signal(true) } },
        { provide: ToastController, useValue: { create: async () => ({ present: async () => undefined }) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(StoricoPage);
    const pagina = fixture.componentInstance;
    const aggiorna = async () => { await new Promise((r) => setTimeout(r)); fixture.detectChanges(); };
    pagina.ionViewWillEnter();
    await aggiorna();
    const el = fixture.nativeElement as HTMLElement;
    return { pagina, el, aggiorna };
  }

  it('"mese successivo" resta abilitato e si può andare avanti di due mesi, con le assenze colorate', async () => {
    const { pagina, el, aggiorna } = await monta();
    const avanti = el.querySelector('[data-testid="mese-successivo"]') as HTMLIonButtonElement;
    expect(avanti.disabled).toBeFalsy();
    await pagina.sposta(1);
    await pagina.sposta(1);
    await aggiorna();
    expect([pagina.anno(), pagina.mese()]).toEqual([futuro.getFullYear(), futuro.getMonth() + 1]);
    expect(elencoAssenze).toHaveBeenLastCalledWith(iso(1), iso(new Date(futuro.getFullYear(), futuro.getMonth() + 1, 0).getDate()));
    const cella = el.querySelector('[data-testid="giorno-10"]') as HTMLButtonElement;
    expect(cella.getAttribute('data-assenza')).toBe('Ferie');
    expect(cella.style.background).not.toBe('');
    expect(COLORI_ASSENZA['Ferie']).toBeTruthy();
    expect(cella.classList.contains('futuro')).toBe(true);
  });

  it('il tocco su un giorno futuro apre la scheda Oggi con quella data', async () => {
    const { pagina, el, aggiorna } = await monta();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await pagina.sposta(2);
    await aggiorna();
    const cella = el.querySelector('[data-testid="giorno-11"]') as HTMLButtonElement;
    expect(cella.disabled).toBe(false);
    cella.click();
    expect(naviga).toHaveBeenCalledWith(['/oggi'], { queryParams: { data: iso(11) } });
  });
});
