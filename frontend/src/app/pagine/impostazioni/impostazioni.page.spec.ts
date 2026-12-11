import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AlertController, ToastController, provideIonicAngular } from '@ionic/angular';
import { vi } from 'vitest';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { LogoAziendaService } from '../../core/logo-azienda.service';
import { Me } from '../../core/modelli';
import { SessioneService } from '../../core/sessione.service';
import { ImpostazioniPage } from './impostazioni.page';

const me = (logoVersione: string | null): Me => ({
  id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: false,
  aziende: [{ id: 5, ragioneSociale: 'Verde srl', dipendenteId: 10, ruolo: 'Amministratore', registraOre: true, logoVersione }],
});

async function monta(logoVersione: string | null, conferma = 'destructive') {
  const api = { caricaLogo: vi.fn().mockResolvedValue({ versione: 'v2' }), rimuoviLogo: vi.fn().mockResolvedValue(undefined) };
  const loghi = {
    logo: (_: number, v: string | null) => signal(v ? `data:image/png;base64,${v}` : null),
    invalida: vi.fn().mockResolvedValue(undefined),
  };
  const alert = { present: async () => undefined, onDidDismiss: async () => ({ role: conferma }) };
  await TestBed.configureTestingModule({
    imports: [ImpostazioniPage],
    providers: [
      provideIonicAngular(),
      { provide: AnagraficheService, useValue: api },
      { provide: LogoAziendaService, useValue: loghi },
      { provide: AlertController, useValue: { create: async () => alert } },
      { provide: ToastController, useValue: { create: async () => ({ present: async () => undefined }) } },
    ],
  }).compileComponents();
  const sessione = TestBed.inject(SessioneService);
  sessione.me.set(me(logoVersione));
  await TestBed.inject(AziendaCorrenteService).imposta(5);
  const fixture = TestBed.createComponent(ImpostazioniPage);
  const pagina = fixture.componentInstance;
  const ridotto = new Blob(['ridotto'], { type: 'image/png' });
  pagina.ridimensiona = vi.fn().mockResolvedValue(ridotto);
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;
  const trova = (id: string) => el.querySelector(`[data-testid="${id}"]`);
  /** /me riletto dopo la modifica. */
  const rilettura = (versione: string | null) =>
    vi.spyOn(sessione, 'carica').mockImplementation(async () => { sessione.me.set(me(versione)); return me(versione); });
  const scegli = async () => {
    const campo = { files: [new File(['originale'], 'logo.png')], value: 'logo.png' } as unknown as HTMLInputElement;
    await pagina.caricaLogo(campo);
    fixture.detectChanges();
  };
  return { fixture, pagina, api, loghi, ridotto, trova, rilettura, scegli };
}

describe('ImpostazioniPage: logo', () => {
  it("carica l'immagine ridimensionata, rilegge /me e aggiorna l'anteprima", async () => {
    const { api, loghi, ridotto, trova, rilettura, scegli } = await monta(null);
    expect(trova('logo-azienda')!.getAttribute('data-logo')).toBe('app');
    expect(trova('rimuovi-logo')).toBeNull();
    const carica = rilettura('v2');

    await scegli();

    expect(api.caricaLogo).toHaveBeenCalledWith(ridotto);
    expect(loghi.invalida).toHaveBeenCalledWith(5);
    expect(carica).toHaveBeenCalled();
    expect(trova('logo-azienda')!.getAttribute('data-logo')).toBe('azienda');
    expect(trova('rimuovi-logo')).not.toBeNull();
  });

  it("mostra il messaggio di errore dell'API", async () => {
    const { api, trova, rilettura, scegli } = await monta(null);
    const carica = rilettura(null);
    api.caricaLogo.mockRejectedValue(new HttpErrorResponse({
      status: 400, error: { errors: { file: ['Il logo può pesare al massimo 512 KB'] } },
    }));

    await scegli();

    expect(trova('errore-logo')!.textContent).toContain('Il logo può pesare al massimo 512 KB');
    expect(carica).not.toHaveBeenCalled();
  });

  it('file che il browser non decodifica: messaggio sui formati e nessun invio', async () => {
    const { pagina, api, trova, scegli } = await monta(null);
    pagina.ridimensiona = vi.fn().mockRejectedValue(new Error('non decodificabile'));

    await scegli();

    expect(trova('errore-logo')!.textContent).toContain('Formati ammessi: PNG, JPEG, WebP');
    expect(api.caricaLogo).not.toHaveBeenCalled();
  });

  it("rimozione confermata: torna il logo dell'app", async () => {
    const { fixture, pagina, api, loghi, trova, rilettura } = await monta('v1');
    rilettura(null);

    await pagina.rimuoviLogo();
    fixture.detectChanges();

    expect(api.rimuoviLogo).toHaveBeenCalled();
    expect(loghi.invalida).toHaveBeenCalledWith(5);
    expect(trova('logo-azienda')!.getAttribute('data-logo')).toBe('app');
  });

  it('rimozione annullata: non succede nulla', async () => {
    const { pagina, api, loghi, trova } = await monta('v1', 'cancel');

    await pagina.rimuoviLogo();

    expect(api.rimuoviLogo).not.toHaveBeenCalled();
    expect(loghi.invalida).not.toHaveBeenCalled();
    expect(trova('logo-azienda')!.getAttribute('data-logo')).toBe('azienda');
  });
});

describe('ImpostazioniPage: chiusura delle voci della lista lavori', () => {
  const impostazioni = {
    ragioneSociale: 'Verde srl', partitaIva: null, costoKmPredefinito: 0.4, aliquotaIva: 22, arrotondamentoMinuti: 15,
    contaAndataRitorno: true, oreGiornata: 8, modalitaChiusuraLavori: 'Parziale',
  };
  const sede = { via: null, cap: null, comune: null, provincia: null, latitudine: null, longitudine: null, daRicalcolare: 0 };

  async function apri(modalita: 'Totale' | 'Parziale') {
    const api = {
      impostazioni: vi.fn().mockResolvedValue({ ...impostazioni, modalitaChiusuraLavori: modalita }),
      sede: vi.fn().mockResolvedValue(sede),
      salvaImpostazioni: vi.fn().mockImplementation(async (x) => x),
    };
    await TestBed.configureTestingModule({
      imports: [ImpostazioniPage],
      providers: [
        provideIonicAngular(),
        { provide: AnagraficheService, useValue: api },
        { provide: LogoAziendaService, useValue: { logo: () => signal(null), invalida: vi.fn() } },
        { provide: AlertController, useValue: { create: vi.fn() } },
        { provide: ToastController, useValue: { create: async () => ({ present: async () => undefined }) } },
      ],
    }).compileComponents();
    TestBed.inject(SessioneService).me.set(me(null));
    await TestBed.inject(AziendaCorrenteService).imposta(5);
    const fixture = TestBed.createComponent(ImpostazioniPage);
    fixture.detectChanges();
    await fixture.componentInstance.carica();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, pagina: fixture.componentInstance, api, el: fixture.nativeElement as HTMLElement };
  }

  it('carica la modalità salvata e la invia nel PUT dopo la scelta', async () => {
    const { fixture, pagina, api, el } = await apri('Parziale');
    expect(pagina.form()!.modalitaChiusuraLavori).toBe('Parziale');
    expect(el.textContent).toContain("Basta un'ora registrata per chiudere la voce");
    expect(el.textContent).toContain('prima è Parziale');

    const gruppo = el.querySelector('[data-testid="campo-modalita-chiusura"]') as HTMLElement & { value: string };
    gruppo.value = 'Totale';
    gruppo.dispatchEvent(new CustomEvent('ionChange', { detail: { value: 'Totale' } }));
    fixture.detectChanges();
    expect(pagina.form()!.modalitaChiusuraLavori).toBe('Totale');

    await pagina.salva(pagina.form()!);
    expect(api.salvaImpostazioni).toHaveBeenCalledWith(expect.objectContaining({ modalitaChiusuraLavori: 'Totale' }));
  });

  it('con la modalità Totale salvata la invia invariata', async () => {
    const { pagina, api } = await apri('Totale');
    await pagina.salva(pagina.form()!);
    expect(api.salvaImpostazioni).toHaveBeenCalledWith(expect.objectContaining({ modalitaChiusuraLavori: 'Totale' }));
  });
});
