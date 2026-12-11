import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LogoAziendaService } from '../../core/logo-azienda.service';
import { LogoAziendaComponent } from './logo-azienda.component';

const DATI = 'data:image/png;base64,dW5v';

async function monta(versione: string | null) {
  await TestBed.configureTestingModule({
    imports: [LogoAziendaComponent],
    providers: [{ provide: LogoAziendaService, useValue: { logo: (_: number, v: string | null) => signal(v ? DATI : null) } }],
  }).compileComponents();
  const fixture = TestBed.createComponent(LogoAziendaComponent);
  fixture.componentRef.setInput('aziendaId', 5);
  fixture.componentRef.setInput('versione', versione);
  fixture.componentRef.setInput('nome', 'Verde srl');
  fixture.detectChanges();
  const img = (fixture.nativeElement as HTMLElement).querySelector<HTMLImageElement>('[data-testid="logo-azienda"]')!;
  return { fixture, img };
}

describe('LogoAziendaComponent', () => {
  it("mostra il logo dell'azienda con la ragione sociale come testo alternativo", async () => {
    const { img } = await monta('v1');
    expect(img.getAttribute('src')).toBe(DATI);
    expect(img.getAttribute('data-logo')).toBe('azienda');
    expect(img.getAttribute('alt')).toBe('Verde srl');
  });

  it("senza logo mostra quello dell'app", async () => {
    const { img } = await monta(null);
    expect(img.getAttribute('src')).toBe('icons/icon.svg');
    expect(img.getAttribute('data-logo')).toBe('app');
  });

  it("se l'immagine non si può mostrare passa al logo dell'app", async () => {
    const { fixture, img } = await monta('v1');
    img.dispatchEvent(new Event('error'));
    fixture.detectChanges();
    expect(img.getAttribute('src')).toBe('icons/icon.svg');
    expect(img.getAttribute('data-logo')).toBe('app');
  });
});
