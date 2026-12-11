import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ModalController, ToastController } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { ConnessioneService } from '../../core/connessione.service';
import { ModaleAttrezzatura, ModaleMezzo } from '../../pagine/anagrafiche/modali';

import { CreazioneInLineaService } from './creazione-in-linea.service';

const mezzo = { id: 5, nome: 'Furgone 3', targa: null, costoKm: null, attivo: true };

describe('CreazioneInLineaService', () => {
  const online = signal(true);
  let esito: { data?: unknown; role: string };
  const modali = { create: vi.fn(async () => ({ present: async () => undefined, onWillDismiss: async () => esito })) };
  const toast = { create: vi.fn(async () => ({ present: async () => undefined })) };
  const cataloghi = { aggiungiMezzo: vi.fn(async () => undefined) };
  const clienti = { aggiungiIndirizzo: vi.fn(async () => undefined) };

  function servizio() {
    TestBed.configureTestingModule({
      providers: [
        { provide: ModalController, useValue: modali },
        { provide: ToastController, useValue: toast },
        { provide: ConnessioneService, useValue: { online } },
        { provide: AnagraficheService, useValue: { unitaMisura: async () => [] } },
        { provide: CataloghiService, useValue: cataloghi },
        { provide: ClientiService, useValue: clienti },
      ],
    });
    return TestBed.inject(CreazioneInLineaService);
  }

  beforeEach(() => {
    vi.clearAllMocks();
    online.set(true);
    esito = { data: mezzo, role: 'salvato' };
  });

  it('salvata: aggiorna la copia locale e restituisce la voce', async () => {
    expect(await servizio().crea('mezzo')).toEqual(mezzo);
    expect(modali.create).toHaveBeenCalledWith({ component: ModaleMezzo, componentProps: {} });
    expect(cataloghi.aggiungiMezzo).toHaveBeenCalledWith(mezzo);
  });

  it('passa le props: unità di misura all\'attrezzatura, cliente all\'indirizzo', async () => {
    esito = { role: 'annulla' };
    const s = servizio();
    await s.crea('attrezzatura');
    expect(modali.create).toHaveBeenCalledWith({ component: ModaleAttrezzatura, componentProps: { elencoUnita: [] } });

    esito = { data: { id: 8 }, role: 'salvato' };
    await s.crea('indirizzo', { clienteId: 12 });
    expect(clienti.aggiungiIndirizzo).toHaveBeenCalledWith(12, { id: 8 });
  });

  it('annullata: null e copie locali invariate', async () => {
    esito = { role: 'annulla' };
    expect(await servizio().crea('mezzo')).toBeNull();
    expect(cataloghi.aggiungiMezzo).not.toHaveBeenCalled();
  });

  it('offline: avvisa e non apre nulla', async () => {
    online.set(false);
    expect(await servizio().crea('mezzo')).toBeNull();
    expect(toast.create).toHaveBeenCalledWith(expect.objectContaining({ message: 'Serve la connessione' }));
    expect(modali.create).not.toHaveBeenCalled();
  });
});
