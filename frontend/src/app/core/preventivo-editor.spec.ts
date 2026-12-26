import { HttpErrorResponse } from '@angular/common/http';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import type { Preventivo } from './preventivi.service';
import {
  fotografa,
  richiesta,
  rigaVuota,
  righeSenzaCosto,
  riportaSalvato,
  sezioneVuota,
  sposta,
  type Testata,
} from './preventivo-editor';
import { ATTESA_RIPROVA, ATTESA_SALVATAGGIO, SalvataggioAutomatico } from './salvataggio-automatico';

const testata: Testata = {
  condizionePagamentoId: null,
  modalitaPagamentoId: null,
  listinoId: null,
  soggettoId: 1,
  veicoloId: null,
  oggetto: 'Pompa',
  data: '2027-01-01',
  validoFino: '2027-01-31',
  rapido: true,
  scontoPercento: '',
  condizioniPagamento: '  ',
  note: '',
  noteInterne: '',
};

describe('editor del preventivo', () => {
  it('manda numeri e non importi, e non salva la sezione vuota in cui si scrive', () => {
    const s = sezioneVuota();
    s.righe.push({ ...rigaVuota('Libera', 'Lavoro'), quantita: '1,5', prezzoUnitario: '10' });

    const r = richiesta(testata, [s, sezioneVuota()], 7);

    expect(r).toMatchObject({ scontoPercento: 0, condizioniPagamento: null, xmin: 7 });
    expect(r.sezioni).toHaveLength(1);
    expect(r.sezioni[0].righe[0]).toMatchObject({ quantita: 1.5, prezzoUnitario: 10, costoUnitario: null });
    expect(r.sezioni[0].righe[0]).not.toHaveProperty('importo');
  });

  it('dal server prende id, importi e valori mancanti senza toccare ciò che si sta scrivendo', () => {
    const s = sezioneVuota();
    s.righe.push(rigaVuota('Libera', 'Lavoro'), rigaVuota('Libera', 'Altro'));
    const inviato = fotografa(testata, [s], 1);
    // Mentre il salvataggio è in viaggio: si scrive il prezzo della prima riga e si toglie la seconda.
    s.righe[0].prezzoUnitario = '25';
    s.righe.splice(1, 1);

    const riga = { tipo: 'Libera', quantita: 1, prezzoUnitario: 0, costoUnitario: 4, aliquotaIvaId: 9 };
    riportaSalvato([s], inviato, {
      sezioni: [
        {
          id: 3,
          importo: 0,
          righe: [
            { ...riga, id: 11, importo: 0, descrizione: 'Lavoro', unitaMisura: null },
            { ...riga, id: 12, importo: 0, descrizione: 'Altro', unitaMisura: null },
          ],
        },
      ],
    } as unknown as Preventivo);

    expect(s.id).toBe(3);
    expect(s.righe).toHaveLength(1);
    expect(s.righe[0]).toMatchObject({ id: 11, prezzoUnitario: '25', costoUnitario: 4, aliquotaIvaId: 9 });
  });

  it('segnala senza costo solo le righe che contano', () => {
    const base = sezioneVuota();
    base.righe.push(rigaVuota('Libera', 'a'), rigaVuota('Nota', 'n'), {
      ...rigaVuota('Libera', 'b'),
      costoUnitario: 0,
    });
    const opzione = { ...sezioneVuota(), facoltativa: true, righe: [rigaVuota('Libera', 'c')] };

    expect(righeSenzaCosto([base, opzione]).map((r) => r.descrizione)).toEqual(['a']);
  });

  it('sposta di un posto, fino agli estremi', () => {
    const elenco = [1, 2];
    expect(sposta(elenco, 0, -1)).toBe(false);
    expect(sposta(elenco, 0, 1)).toBe(true);
    expect(elenco).toEqual([2, 1]);
  });
});

describe('salvataggio automatico', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('salva due secondi dopo l’ultima modifica', async () => {
    const salva = vi.fn(() => Promise.resolve());
    const s = new SalvataggioAutomatico(salva);

    s.modificato();
    await vi.advanceTimersByTimeAsync(ATTESA_SALVATAGGIO - 1);
    s.modificato();
    await vi.advanceTimersByTimeAsync(ATTESA_SALVATAGGIO - 1);
    expect(salva).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(1);

    expect(salva).toHaveBeenCalledTimes(1);
    expect(s.stato()).toBe('salvato');
  });

  it('salva di nuovo ciò che cambia mentre sta salvando', async () => {
    let finisci!: () => void;
    const salva = vi.fn(() => new Promise<void>((r) => (finisci = r)));
    const s = new SalvataggioAutomatico(salva);
    s.modificato();
    await vi.advanceTimersByTimeAsync(ATTESA_SALVATAGGIO);
    s.modificato();
    finisci();
    await vi.advanceTimersByTimeAsync(0);
    expect(s.stato()).toBe('modificato');

    await vi.advanceTimersByTimeAsync(ATTESA_SALVATAGGIO);
    expect(salva).toHaveBeenCalledTimes(2);
  });

  it('su errore del server riprova senza perdere le modifiche', async () => {
    const salva = vi.fn(() => Promise.resolve());
    salva.mockRejectedValueOnce(new HttpErrorResponse({ status: 503 }));
    const s = new SalvataggioAutomatico(salva);

    s.modificato();
    await vi.advanceTimersByTimeAsync(ATTESA_SALVATAGGIO);
    expect(s.stato()).toBe('errore');
    expect(s.daSalvare).toBe(true);
    await vi.advanceTimersByTimeAsync(ATTESA_RIPROVA);

    expect(s.stato()).toBe('salvato');
  });

  it('su conflitto si ferma finché non si ricarica', async () => {
    const salva = vi.fn(() => Promise.reject(new HttpErrorResponse({ status: 409 })));
    const s = new SalvataggioAutomatico(salva);
    s.modificato();
    expect(await s.subito()).toBe(false);

    s.modificato();
    await vi.advanceTimersByTimeAsync(ATTESA_RIPROVA);
    expect(salva).toHaveBeenCalledTimes(1);
    expect(s.stato()).toBe('conflitto');

    s.azzera();
    expect(s.daSalvare).toBe(false);
  });
});
