import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonInput, IonItem, IonList, IonText } from '@ionic/angular';
import { AuthService, messaggioErroreAuth } from '../../core/auth.service';

@Component({
  selector: 'app-password-dimenticata',
  imports: [FormsModule, RouterLink, IonContent, IonList, IonItem, IonInput, IonButton, IonText],
  template: `
    <ion-content class="ion-padding">
      <div class="contenitore">
        <h1>Password dimenticata</h1>
        @if (inviata()) {
          <p data-testid="conferma">Ti abbiamo inviato il link per reimpostare la password.</p>
        } @else {
          <form (ngSubmit)="invia()">
            <ion-list lines="full">
              <ion-item><ion-input label="Email" labelPlacement="floating" type="email" name="email" [(ngModel)]="email" required /></ion-item>
            </ion-list>
            @if (errore()) { <ion-text color="danger"><p data-testid="errore">{{ errore() }}</p></ion-text> }
            <ion-button expand="block" type="submit" [disabled]="inCorso() || !email">Invia link</ion-button>
          </form>
        }
        <p><a routerLink="/login">Torna al login</a></p>
      </div>
    </ion-content>`,
  styles: `.contenitore { max-width: 420px; margin: 0 auto; }`,
})
export class PasswordDimenticataPage {
  private readonly auth = inject(AuthService);
  email = '';
  readonly inCorso = signal(false);
  readonly inviata = signal(false);
  readonly errore = signal('');

  async invia() {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.auth.reimpostaPassword(this.email.trim());
      this.inviata.set(true);
    } catch (e) {
      this.errore.set(messaggioErroreAuth(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
