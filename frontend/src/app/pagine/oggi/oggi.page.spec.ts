import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';
import { AgendaService } from '../../core/agenda.service';
import { AssenzeService } from '../../core/assenze.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { CataloghiService } from '../../core/cataloghi.service';
import { ClientiService } from '../../core/clienti.service';
import { CodaService } from '../../core/coda.service';
import { oggiIso, spostaGiorni } from '../../core/formati';
import { InterventiService, ProposteService } from '../../core/interventi.service';
import { AgendaVoce } from '../../core/modelli';
import { StatoMeseService } from '../../core/periodi.service';
import { OggiPage } from './oggi.page';

const oggi = oggiIso();
const domani = spostaGiorni(oggi, 1);
const voce = (lavoroId: number, data: string, extra: Partial<AgendaVoce> = {}): AgendaVoce => ({
  lavoroId, data, oraInizio: '08:00:00', clienteId: 12, clienteNome: 'Giulia Verdi', indirizzoClienteId: 41,
  indirizzo: 'Via Roma 1', indirizzoEtichetta: 'Villa', indirizzoCompleto: 'Via Roma 1, Torino',
  attivita: [{ tipoAttivitaId: 1, nome: 'Potatura siepi', minuti: 180, descrizione: null }], note: null, colleghi: ['Marco'],
  stato: 'DaFare', interventoId: null, ...extra,
});

describe('OggiPage: lavori pianificati', () => {
  let risposta: { voci: AgendaVoce[]; datiDel: Date | null };
  const agenda = {
    elenco: vi.fn(async (dal: string, al = dal) => ({ ...risposta, voci: risposta.voci.filter((v) => v.data >= dal && v.data <= al) })),
    ics: vi.fn(async () => ({ blob: new Blob(['x']), nome: 'lavoro-1.ics' })),
  };
  const coda = { elementi: signal<unknown[]>([]), inviati: signal(0) };
  let modificabile = true;

  async function monta(dataLink: string | null = null) {
    await TestBed.configureTestingModule({
      imports: [OggiPage],
      providers: [
        provideRouter([]), provideIonicAngular(),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(dataLink ? { data: dataLink } : {}) } } },
        { provide: AgendaService, useValue: agenda },
        { provide: CodaService, useValue: coda },
        { provide: AziendaCorrenteService, useValue: { registraOre: signal(true), aziendaId: signal(1) } },
        { provide: InterventiService, useValue: { elenco: async () => [] } },
        { provide: ProposteService, useValue: { elenco: async () => [] } },
        { provide: AssenzeService, useValue: { elenco: async () => [] } },
        { provide: StatoMeseService, useValue: { leggi: async () => ({ modificabile }) } },
        { provide: CataloghiService, useValue: { cataloghi: signal(null), carica: async () => undefined } },
        { provide: ClientiService, useValue: { clienti: signal(null), carica: async () => undefined } },
        { provide: ToastController, useValue: { create: async () => ({ present: async () => undefined }) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(OggiPage);
    const pagina = fixture.componentInstance;
    const aggiorna = async () => {
      await new Promise((r) => setTimeout(r));
      fixture.detectChanges();
    };
    pagina.ionViewWillEnter();
    await aggiorna();
    const el = fixture.nativeElement as HTMLElement;
    const tutti = (id: string) => Array.from(el.querySelectorAll(`[data-testid="${id}"]`));
    return { pagina, el, tutti, aggiorna };
  }

  beforeEach(() => {
    vi.clearAllMocks();
    coda.elementi.set([]);
    modificabile = true;
    risposta = { voci: [voce(1, oggi), voce(2, domani)], datiDel: null };
  });

  it('oggi mostra i lavori del giorno con "Registra" e i prossimi', async () => {
    const { tutti } = await monta();
    expect(agenda.elenco).toHaveBeenCalledWith(oggi, spostaGiorni(oggi, 14));
    expect(tutti('card-lavoro').length).toBe(1);
    expect(tutti('card-lavoro')[0].textContent).toContain('8:00 · Giulia Verdi · Villa');
    expect(tutti('card-lavoro')[0].textContent).toContain('Potatura siepi 3 h · con Marco');
    expect(tutti('registra-lavoro').length).toBe(1);
    expect(tutti('card-prossimo').length).toBe(1);
    expect(tutti('agenda-offline').length).toBe(0);
  });

  it('"Registra" apre il modulo del lavoro; "Aggiungi al calendario" scarica il file', async () => {
    const { pagina } = await monta();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await pagina.registra(pagina.lavori()[0]);
    expect(naviga).toHaveBeenCalledWith(['/oggi', 'nuovo'], { queryParams: { lavoro: 1, data: oggi } });

    // jsdom non ha gli URL temporanei: si controlla il nome del file "scaricato".
    URL.createObjectURL = () => 'blob:finto';
    URL.revokeObjectURL = () => undefined;
    const scaricati: string[] = [];
    const clic = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      scaricati.push(this.download);
    });
    await pagina.aggiungiAlCalendario(pagina.lavori()[0]);
    expect(agenda.ics).toHaveBeenCalledWith(1);
    expect(scaricati).toEqual(['lavoro-1.ics']);
    clic.mockRestore();
  });

  it('niente "Registra" su un lavoro svolto o già in coda', async () => {
    risposta.voci = [voce(1, oggi, { stato: 'Svolto', interventoId: 9 }), voce(3, oggi)];
    coda.elementi.set([{ chiave: 'k', stato: 'DaInviare', payload: { data: oggi, lavoroPianificatoId: 3, attivita: [], attrezzature: [] } }]);
    const { pagina } = await monta();
    expect(pagina.lavori().map((v) => pagina.registrabile(v))).toEqual([false, false]);
  });

  it('il "+" apre subito la schermata di aggiunta per la giornata mostrata', async () => {
    const { tutti } = await monta();
    const naviga = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    expect(tutti('nuovo').length).toBe(1);
    (tutti('nuovo')[0] as HTMLElement).click();
    expect(naviga).toHaveBeenCalledWith(['/oggi', 'aggiungi'], { queryParams: { data: oggi } });
  });

  it('in un mese non modificabile il "+" non c\'è', async () => {
    modificabile = false;
    const { tutti } = await monta();
    expect(tutti('mese-chiuso').length).toBe(1);
    expect(tutti('nuovo').length).toBe(0);
  });

  it('senza rete indica l\'ora dei dati', async () => {
    risposta.datiDel = new Date(2026, 11, 10, 7, 30);
    const { tutti } = await monta();
    expect(tutti('agenda-offline')[0].textContent).toContain('dati del');
  });

  it('il link di una notifica apre il giorno futuro del lavoro, senza registrazione', async () => {
    const { pagina, tutti, aggiorna } = await monta(domani);
    expect(pagina.data()).toBe(domani);
    expect(agenda.elenco).toHaveBeenCalledWith(domani, domani);
    expect(tutti('card-lavoro').length).toBe(1);
    expect(tutti('registra-lavoro').length).toBe(0);
    expect(tutti('card-prossimo').length).toBe(0);

    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await pagina.tornaAOggi();
    await aggiorna();
    expect(pagina.data()).toBe(oggi);
  });
});
