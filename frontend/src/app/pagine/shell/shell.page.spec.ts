import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { IonTabBar, IonTabs, provideIonicAngular } from '@ionic/angular';
import { AuthService } from '../../core/auth.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { AziendaMe, Me } from '../../core/modelli';
import { SessioneService } from '../../core/sessione.service';
import { ShellPage } from './shell.page';

const azienda = (id: number, ruolo: AziendaMe['ruolo'], registraOre = true): AziendaMe =>
  ({ id, ragioneSociale: `Azienda ${id}`, dipendenteId: id * 10, ruolo, registraOre });
const me = (aziende: AziendaMe[], gestore = false): Me =>
  ({ id: 1, email: 'x@test.it', nomeVisualizzato: null, gestorePiattaforma: gestore, aziende });

async function monta(profilo: Me) {
  await TestBed.configureTestingModule({
    imports: [ShellPage],
    providers: [
      provideRouter([]), provideIonicAngular(),
      { provide: AuthService, useValue: { utente: signal(null), pronto: Promise.resolve() } },
    ],
  }).compileComponents();
  TestBed.inject(SessioneService).me.set(profilo);
  await TestBed.inject(AziendaCorrenteService).inizializza(profilo);
  const fixture = TestBed.createComponent(ShellPage);
  fixture.detectChanges();
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const schede = Array.from(el.querySelectorAll('[data-testid^="scheda-"]'))
    .map((e) => e.getAttribute('data-testid')!.replace('scheda-', ''));
  return { fixture, el, schede };
}

describe('ShellPage', () => {
  beforeEach(() => localStorage.clear());

  it('Operatore: solo Oggi e Storico', async () => {
    const { schede } = await monta(me([azienda(1, 'Operatore')]));
    expect(schede).toEqual(['oggi', 'storico']);
  });

  it('Amministratore che registra ore: Oggi, Pianificazione, Gestione e Impostazioni', async () => {
    const { schede } = await monta(me([azienda(1, 'Amministratore')]));
    expect(schede).toEqual(['oggi', 'pianificazione', 'gestione', 'impostazioni']);
  });

  /** Simula `ion-tabs` che attiva la pila di un segmento e restituisce la scheda che la barra evidenzia. */
  async function attiva(ruolo: AziendaMe['ruolo'], segmento: string) {
    const { fixture } = await monta(me([azienda(1, ruolo)]));
    const barra = fixture.debugElement.query(By.directive(IonTabBar)).componentInstance as IonTabBar;
    barra.selectedTab = segmento;
    fixture.debugElement.query(By.directive(IonTabs)).injector.get(IonTabs).ionTabsDidChange.emit({ tab: segmento });
    return barra.selectedTab;
  }

  for (const segmento of ['storico', 'mese', 'dashboard', 'anagrafiche'])
    it(`Amministratore in "${segmento}": evidenziata Gestione`, async () => {
      expect(await attiva('Amministratore', segmento)).toBe('gestione');
    });

  it('Amministratore in "pianificazione": resta evidenziata la sua scheda', async () => {
    expect(await attiva('Amministratore', 'pianificazione')).toBe('pianificazione');
  });

  it('Operatore in "storico": resta evidenziata Storico', async () => {
    expect(await attiva('Operatore', 'storico')).toBe('storico');
  });

  it('Amministratore che non lavora sul campo: niente Oggi, parte da Mese', async () => {
    const { schede, el } = await monta(me([azienda(1, 'Amministratore', false)]));
    expect(schede).toEqual(['pianificazione', 'gestione', 'impostazioni']);
    expect(el.querySelector('[data-testid="menu-calendario"]')).toBeNull();
    expect(TestBed.inject(AziendaCorrenteService).tabIniziale()).toBe('mese');
  });

  it('chi registra ore può collegare il calendario', async () => {
    const { el } = await monta(me([azienda(1, 'Operatore')]));
    expect(el.querySelector('[data-testid="menu-calendario"]')).not.toBeNull();
  });

  it('un\'azienda sola: nessun selettore', async () => {
    const { el } = await monta(me([azienda(1, 'Operatore')]));
    expect(el.querySelector('[data-testid="selettore-azienda"]')).toBeNull();
  });

  it('più aziende: selettore visibile e schede secondo il ruolo di ciascuna', async () => {
    const { fixture, el } = await monta(me([azienda(1, 'Amministratore'), azienda(2, 'Operatore')]));
    expect(el.querySelector('[data-testid="selettore-azienda"]')).not.toBeNull();

    await TestBed.inject(AziendaCorrenteService).imposta(2);
    fixture.detectChanges();
    const schede = Array.from(el.querySelectorAll('[data-testid^="scheda-"]')).map((e) => e.getAttribute('data-testid'));
    expect(schede).toEqual(['scheda-oggi', 'scheda-storico']);
  });

  it('voce Piattaforma solo per il gestore', async () => {
    const senza = await monta(me([azienda(1, 'Operatore')]));
    expect(senza.el.querySelector('[data-testid="menu-piattaforma"]')).toBeNull();
  });

  it('gestore: voce Piattaforma nel menu', async () => {
    const { el } = await monta(me([azienda(1, 'Operatore')], true));
    expect(el.querySelector('[data-testid="menu-piattaforma"]')).not.toBeNull();
  });
});
