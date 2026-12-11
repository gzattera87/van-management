import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ModalController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { ClientiService } from '../../core/clienti.service';
import { LavoroDaFare } from '../../core/modelli';
import { PianificazioneService } from '../../core/pianificazione.service';
import { ListaLavoriComponent } from './lista-lavori.component';

const voce = (id: number, extra: Partial<LavoroDaFare>): LavoroDaFare => ({
  id, tipoAttivitaId: 1, tipoAttivitaNome: 'Potatura', descrizione: `Voce ${id}`, clienteId: 12, clienteNome: 'Giulia Verdi',
  indirizzoClienteId: 40, indirizzo: 'Via Roma 12', indirizzoEtichetta: null, dipendentePreferitoId: null,
  dipendentePreferitoNome: null, stimaMinuti: 1200, nonPrimaDel: null, entroIl: null, note: null, stato: 'DaPianificare',
  minutiPianificati: 0, minutiResidui: 1200, minutiOltre: 0, stima: false, scaduta: false, minutiRegistrati: 0,
  chiusuraAutomatica: false, riaperta: false, ...extra,
});

describe('ListaLavoriComponent: ore registrate', () => {
  async function monta(voci: LavoroDaFare[]) {
    const api = { voci: vi.fn(() => Promise.resolve(voci)) };
    await TestBed.configureTestingModule({
      imports: [ListaLavoriComponent],
      providers: [
        provideIonicAngular(),
        { provide: PianificazioneService, useValue: api },
        { provide: ClientiService, useValue: { clienti: signal([]) } },
        { provide: ModalController, useValue: {} },
        { provide: ToastController, useValue: {} },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ListaLavoriComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const righe = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="voce-lista"]'));
    return { fixture, api, righe };
  }
  const t = (riga: Element, id: string) => riga.querySelector(`[data-testid="${id}"]`);

  it('voce Parziale: badge Parziale, avanzamento "registrate + pianificate / stima" e ore da pianificare', async () => {
    const { righe } = await monta([voce(1, {
      stato: 'Parziale', minutiRegistrati: 360, minutiPianificati: 240, minutiResidui: 600,
    })]);
    expect(t(righe[0], 'voce-stato')!.textContent).toBe('Parziale');
    expect(t(righe[0], 'occupazione')!.getAttribute('aria-label')).toContain('6 ore registrate');
    expect(t(righe[0], 'occupazione')!.textContent).toContain('6 + 4/20 h');
    expect(t(righe[0], 'barra-registrate')).not.toBeNull();
    expect(t(righe[0], 'voce-residuo')!.textContent).toContain('10 h');
  });

  it('voce chiusa dalle ore registrate: "Chiusa · ore registrate" con le ore sulla stima, senza ore da pianificare', async () => {
    const { righe } = await monta([voce(2, {
      stato: 'Chiuso', chiusuraAutomatica: true, minutiRegistrati: 360, minutiResidui: 840,
    })]);
    expect(t(righe[0], 'voce-stato')!.textContent).toBe('Chiusa · ore registrate');
    expect(t(righe[0], 'occupazione')!.textContent).toContain('6 + 0/20 h');
    expect(t(righe[0], 'voce-residuo')).toBeNull();
  });

  it('voce con ore oltre la stima: segnala le ore in più', async () => {
    const { righe } = await monta([voce(3, {
      stato: 'Chiuso', chiusuraAutomatica: true, minutiRegistrati: 1440, minutiResidui: 0, minutiOltre: 240,
    })]);
    expect(t(righe[0], 'voce-oltre')!.textContent).toContain('4 h oltre la stima');
    expect(t(righe[0], 'occupazione')!.textContent).toContain('24 + 0/20 h');
  });

  it('chiusa a mano senza ore: nessun cambiamento di aspetto', async () => {
    const { righe } = await monta([voce(4, { stato: 'Chiuso', minutiResidui: 1200 })]);
    expect(t(righe[0], 'voce-stato')!.textContent).toBe('Chiuso');
    expect(t(righe[0], 'barra-registrate')).toBeNull();
    expect(t(righe[0], 'occupazione')!.textContent).toContain('0/20 h');
  });

  it('il filtro Parziali chiede stato=parziali', async () => {
    const { fixture, api } = await monta([]);
    await fixture.componentInstance.filtraStato('parziali');
    expect(api.voci).toHaveBeenLastCalledWith(expect.objectContaining({ stato: 'parziali' }));
  });
});
