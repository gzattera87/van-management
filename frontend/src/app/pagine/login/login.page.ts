import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonInput, IonItem, IonList, IonSpinner, IonText } from '@ionic/angular';
import { AuthService, EsitoLogin, messaggioErroreAuth } from '../../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, IonContent, IonList, IonItem, IonInput, IonButton, IonText, IonSpinner],
  template: ` <ion-content class="ion-padding">
    <div class="contenitore">
      <h1>Allestimenti</h1>
      <ion-button expand="block" fill="outline" (click)="google()" [disabled]="inCorso()" data-testid="google"
        >Accedi con Google</ion-button
      >
      <p class="separatore">oppure</p>
      <form (ngSubmit)="accedi()">
        <ion-list lines="full">
          <ion-item
            ><ion-input
              label="Email"
              labelPlacement="floating"
              type="email"
              name="email"
              autocomplete="email"
              [(ngModel)]="email"
              required
          /></ion-item>
          <ion-item
            ><ion-input
              label="Password"
              labelPlacement="floating"
              type="password"
              name="password"
              autocomplete="current-password"
              [(ngModel)]="password"
              required
          /></ion-item>
        </ion-list>
        @if (errore()) {
          <ion-text color="danger"
            ><p data-testid="errore">{{ errore() }}</p></ion-text
          >
        }
        <ion-button expand="block" type="submit" [disabled]="inCorso() || !email || !password" data-testid="accedi">
          @if (inCorso()) {
            <ion-spinner name="dots" />
          } @else {
            Accedi
          }
        </ion-button>
      </form>
      <p><a routerLink="/password-dimenticata">Password dimenticata?</a></p>
      <p>Non hai un account? <a routerLink="/registrazione">Registrati</a></p>
    </div>
  </ion-content>`,
  styles: `
    .contenitore {
      max-width: 420px;
      margin: 0 auto;
    }
    .separatore {
      text-align: center;
      color: var(--ion-color-medium);
    }
  `,
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  email = '';
  password = '';
  readonly inCorso = signal(false);
  readonly errore = signal('');

  google() {
    return this.esegui(() => this.auth.loginGoogle());
  }
  accedi() {
    return this.esegui(() => this.auth.loginEmail(this.email.trim(), this.password));
  }

  private async esegui(azione: () => Promise<EsitoLogin>) {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      const esito = await azione();
      if (esito === 'ok') await this.router.navigateByUrl('/', { replaceUrl: true });
      else if (esito === 'email-non-verificata')
        this.errore.set('Conferma prima il tuo indirizzo email: controlla la posta');
      // 'annullato': si resta sul login senza chiamare le API.
    } catch (e) {
      this.errore.set(messaggioErroreAuth(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
