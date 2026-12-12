import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { AnagraficheService } from './anagrafiche.service';
import { AziendaCorrenteService } from './azienda-corrente.service';
import { Dipendente } from './modelli';
import { PersoneService } from './persone.service';

const dip = (id: number, nome: string, extra: Partial<Dipendente> = {}) =>
  ({ id, nome, cognome: 'Rossi', registraOre: true, attivo: true, ...extra }) as Dipendente;

describe('PersoneService', () => {
  const dipendenti = vi.fn(async () => [
    dip(3, 'Zeno'), dip(1, 'Anna'), dip(2, 'Luca'), dip(4, 'Ex', { attivo: false }), dip(5, 'Paola', { registraOre: false }),
  ]);
  let amministratore = true;

  function crea() {
    TestBed.configureTestingModule({
      providers: [
        { provide: AnagraficheService, useValue: { dipendenti } },
        { provide: AziendaCorrenteService, useValue: {
          aziendaId: () => 7, amministratore: () => amministratore, corrente: () => ({ dipendenteId: 2 }),
        } },
      ],
    });
    return TestBed.inject(PersoneService);
  }

  beforeEach(() => { vi.clearAllMocks(); amministratore = true; });

  it('sé stesso per primo, poi gli attivi che registrano ore; una sola lettura per azienda', async () => {
    const s = crea();
    expect((await s.elenco()).map((p) => p.id)).toEqual([2, 1, 3]);
    expect((await s.elenco())[0].nome).toBe('Luca Rossi (io)');
    expect(dipendenti).toHaveBeenCalledTimes(1);
  });

  it('per l\'Operatore l\'elenco è vuoto e non legge nulla', async () => {
    amministratore = false;
    expect(await crea().elenco()).toEqual([]);
    expect(dipendenti).not.toHaveBeenCalled();
  });
});
