import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';
import { IonButton, IonContent } from '@ionic/angular';
import { AuthService } from '../../core/auth.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { SessioneService } from '../../core/sessione.service';

@Component({
  selector: 'app-non-abilitato',
  imports: [IonContent, IonButton],
  template: `
    <ion-content class="ion-padding">
      <div class="contenitore">
        <h1>Account non abilitato</h1>
        <p data-testid="messaggio">Il tuo account non è abilitato: chiedi all'amministratore.</p>
        <p data-testid="suggerimento-invito">Se hai ricevuto un link o un QR code di invito, aprilo o inquadralo con la fotocamera.</p>
        <ion-button expand="block" (click)="esci()" data-testid="esci">Esci</ion-button>
      </div>
    </ion-content>`,
  styles: `.contenitore { max-width: 420px; margin: 0 auto; }`,
})
export class NonAbilitatoPage {
  private readonly auth = inject(AuthService);
  private readonly sessione = inject(SessioneService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly router = inject(Router);

  async esci() {
    await this.auth.esci();
    this.sessione.svuota();
    await this.azienda.imposta(null);
    await this.router.navigateByUrl('/login', { replaceUrl: true });
  }
}
