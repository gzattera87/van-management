import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton, IonContent, IonInput, IonItem, IonLabel, IonList, IonListHeader, IonText,
} from '@ionic/angular';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AziendaPiattaforma } from '../../core/modelli';

@Component({
  selector: 'app-piattaforma',
  imports: [FormsModule, IonContent, IonList, IonListHeader, IonItem, IonLabel, IonInput, IonButton, IonText],
  template: `
    <ion-content class="ion-padding">
      <h2>Piattaforma</h2>
      <ion-list>
        <ion-list-header>Aziende</ion-list-header>
        @for (a of aziende(); track a.id) {
          <ion-item>
            <ion-label>
              <h3>{{ a.ragioneSociale }}</h3>
              <p>{{ a.dipendentiAttivi }} dipendenti attivi{{ a.attiva ? '' : ' · disattivata' }}</p>
            </ion-label>
            <ion-button slot="end" fill="outline" size="small" (click)="imposta(a, !a.attiva)">
              {{ a.attiva ? 'Disattiva' : 'Riattiva' }}
            </ion-button>
          </ion-item>
        }
      </ion-list>

      <h3>Nuova azienda</h3>
      <form (ngSubmit)="crea()">
        <ion-list lines="full">
          <ion-item><ion-input label="Ragione sociale" labelPlacement="floating" name="rs" [(ngModel)]="ragioneSociale" required /></ion-item>
          <ion-item><ion-input label="Nome amministratore" labelPlacement="floating" name="nome" [(ngModel)]="nome" required /></ion-item>
          <ion-item><ion-input label="Cognome amministratore" labelPlacement="floating" name="cognome" [(ngModel)]="cognome" required /></ion-item>
          <ion-item><ion-input label="Email amministratore" labelPlacement="floating" type="email" name="email" [(ngModel)]="email" required /></ion-item>
        </ion-list>
        @if (errore()) { <ion-text color="danger"><p>{{ errore() }}</p></ion-text> }
        <ion-button expand="block" type="submit" [disabled]="!ragioneSociale || !nome || !cognome || !email">Crea azienda</ion-button>
      </form>
    </ion-content>`,
})
export class PiattaformaPage {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiBase}/api/v1/piattaforma/aziende`;
  readonly aziende = signal<AziendaPiattaforma[]>([]);
  readonly errore = signal('');
  ragioneSociale = ''; nome = ''; cognome = ''; email = '';

  constructor() { void this.carica(); }

  async carica() {
    this.aziende.set(await firstValueFrom(this.http.get<AziendaPiattaforma[]>(this.base)));
  }

  async crea() {
    this.errore.set('');
    try {
      await firstValueFrom(this.http.post(this.base, {
        ragioneSociale: this.ragioneSociale.trim(),
        amministratore: { nome: this.nome.trim(), cognome: this.cognome.trim(), email: this.email.trim() },
      }));
      this.ragioneSociale = this.nome = this.cognome = this.email = '';
      await this.carica();
    } catch {
      this.errore.set('Creazione non riuscita: controlla i dati inseriti');
    }
  }

  async imposta(a: AziendaPiattaforma, attiva: boolean) {
    await firstValueFrom(this.http.post(`${this.base}/${a.id}/${attiva ? 'riattiva' : 'disattiva'}`, null));
    await this.carica();
  }
}
