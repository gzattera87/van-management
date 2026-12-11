import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideIonicAngular } from '@ionic/angular';

import { AuthService } from '../../core/auth.service';

import { NonAbilitatoPage } from './non-abilitato.page';

describe('NonAbilitatoPage', () => {
  it('spiega come usare il link o il QR code di invito', async () => {
    await TestBed.configureTestingModule({
      imports: [NonAbilitatoPage],
      providers: [provideIonicAngular(), provideRouter([]), { provide: AuthService, useValue: {} }],
    }).compileComponents();
    const fixture = TestBed.createComponent(NonAbilitatoPage);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      'Se hai ricevuto un link o un QR code di invito, aprilo o inquadralo con la fotocamera',
    );
  });
});
