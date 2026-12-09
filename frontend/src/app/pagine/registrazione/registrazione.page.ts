import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonInput, IonItem, IonList, IonText } from '@ionic/angular';
import { AuthService, messaggioErroreAuth } from '../../core/auth.service';

@Component({
  selector: 'app-registrazione',
  imports: [FormsModule, RouterLink, IonContent, IonList, IonItem, IonInput, IonButton, IonText],
  template: `
    <ion-content class="ion-padding">
      <div class="contenitore">
        <h1>Registrati</h1>
        @if (inviata()) {
          <p data-testid="conferma">Controlla la posta e conferma l'indirizzo, poi accedi.</p>
          <ion-button expand="block" routerLink="/login">Vai al login</ion-button>
        } @else {
          <form (ngSubmit)="registra()">
            <ion-list lines="full">
              <ion-item><ion-input label="Email" labelPlacement="floating" type="email" name="email" [(ngModel)]="email" required /></ion-item>
              <ion-item><ion-input label="Password (almeno 6 caratteri)" labelPlacement="floating" type="password" name="password" [(ngModel)]="password" required /></ion-item>
            </ion-list>
            @if (errore()) { <ion-text color="danger"><p data-testid="errore">{{ errore() }}</p></ion-text> }
            <ion-button expand="block" type="submit" [disabled]="inCorso() || !email || password.length < 6">Crea account</ion-button>
          </form>
          <p><a routerLink="/login">Torna al login</a></p>
        }
      </div>
    </ion-content>`,
  styles: `.contenitore { max-width: 420px; margin: 0 auto; }`,
})
export class RegistrazionePage {
  private readonly auth = inject(AuthService);
  email = '';
  password = '';
  readonly inCorso = signal(false);
  readonly inviata = signal(false);
  readonly errore = signal('');

  async registra() {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await this.auth.registra(this.email.trim(), this.password);
      this.inviata.set(true);
    } catch (e) {
      this.errore.set(messaggioErroreAuth(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
