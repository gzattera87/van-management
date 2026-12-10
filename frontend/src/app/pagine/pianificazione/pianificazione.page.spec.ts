import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AnagraficheService } from '../../core/anagrafiche.service';
import { ClientiService } from '../../core/clienti.service';
import { LavoroPianificato } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { PianificazionePage } from './pianificazione.page';

describe('PianificazionePage', () => {
  it('le risposte e gli errori di un filtro superato si ignorano', async () => {
    const richieste: { risolvi: (l: LavoroPianificato[]) => void; rifiuta: (e: unknown) => void }[] = [];
    const elenco = vi.fn(() => new Promise<LavoroPianificato[]>((risolvi, rifiuta) => richieste.push({ risolvi, rifiuta })));
    const toast = vi.fn(async () => ({ present: async () => undefined }));
    await TestBed.configureTestingModule({
      imports: [PianificazionePage],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: { elenco } },
        { provide: AnagraficheService, useValue: { dipendenti: async () => [] } },
        { provide: ClientiService, useValue: { clienti: signal([]), carica: async () => undefined } },
        { provide: ModalController, useValue: {} },
        { provide: ToastController, useValue: { create: toast } },
      ],
    }).compileComponents();
    const pagina = TestBed.createComponent(PianificazionePage).componentInstance;

    const diA = pagina.filtraDipendente(10);
    const diTutti = pagina.filtraDipendente(null);
    richieste[1].risolvi([{ id: 2 } as LavoroPianificato]);
    richieste[0].risolvi([{ id: 1 } as LavoroPianificato]);
    await Promise.all([diA, diTutti]);
    expect(pagina.lavori().map((l) => l.id)).toEqual([2]);

    const lenta = pagina.filtraCliente(1);
    const ultima = pagina.filtraCliente(2);
    richieste[3].risolvi([{ id: 3 } as LavoroPianificato]);
    richieste[2].rifiuta(new Error('rete'));
    await Promise.all([lenta, ultima]);
    expect(pagina.lavori().map((l) => l.id)).toEqual([3]);
    expect(toast).not.toHaveBeenCalled();
  });
});
