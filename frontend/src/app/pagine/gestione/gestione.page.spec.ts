import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';
import { GestionePage } from './gestione.page';

describe('GestionePage', () => {
  it('voci Storico, Mese, Dashboard e Anagrafiche, ognuna con il suo link', async () => {
    await TestBed.configureTestingModule({
      imports: [GestionePage],
      providers: [provideRouter([]), provideIonicAngular()],
    }).compileComponents();
    const fixture = TestBed.createComponent(GestionePage);
    fixture.detectChanges();
    await fixture.whenStable();

    const voci = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="gestione-"]'));
    expect(voci.map((v) => v.textContent!.trim())).toEqual(['Storico', 'Mese', 'Dashboard', 'Anagrafiche']);
    expect(voci.map((v) => v.getAttribute('href'))).toEqual(['/storico', '/mese', '/dashboard', '/anagrafiche']);
  });
});
