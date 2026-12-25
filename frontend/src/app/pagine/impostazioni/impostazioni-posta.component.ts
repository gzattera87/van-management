import { Component, computed, inject, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton,
  IonInput,
  IonItem,
  IonList,
  IonListHeader,
  IonSelect,
  IonSelectOption,
  IonText,
} from '@ionic/angular';

import { PostaService, SERVER_POSTA, type ImpostazioniPosta, type ProviderPosta } from '../../core/posta.service';
import { SessioneService } from '../../core/sessione.service';
import { Scheda } from '../../shared/scheda';

interface Modulo {
  provider: ProviderPosta;
  server: string;
  porta: number;
  utente: string;
  password: string;
  mittente: string;
  nomeMittente: string;
  ccn: string;
}

const daImpostazioni = (x: ImpostazioniPosta | null): Modulo => ({
  provider: x?.provider ?? 'Gmail',
  server: x?.server ?? SERVER_POSTA.Gmail.server,
  porta: x?.porta ?? SERVER_POSTA.Gmail.porta,
  utente: x?.utente ?? '',
  password: '',
  mittente: x?.mittente ?? '',
  nomeMittente: x?.nomeMittente ?? '',
  ccn: x?.ccn ?? '',
});

/** La casella da cui l'app spedisce i preventivi. */
@Component({
  selector: 'app-impostazioni-posta',
  imports: [FormsModule, IonList, IonListHeader, IonItem, IonInput, IonSelect, IonSelectOption, IonButton, IonText],
  template: `
    @if (form(); as f) {
      <form (ngSubmit)="salva(f)" data-testid="sezione-posta">
        <ion-list lines="full">
          <ion-list-header>Posta</ion-list-header>
          <ion-item>
            <ion-select
              label="Provider"
              name="provider"
              interface="popover"
              [ngModel]="f.provider"
              (ngModelChange)="scegliProvider(f, $event)"
              data-testid="posta-provider"
            >
              <ion-select-option value="Gmail">Gmail</ion-select-option>
              <ion-select-option value="Microsoft365">Microsoft 365</ion-select-option>
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Server SMTP"
              labelPlacement="floating"
              name="server"
              maxlength="120"
              [(ngModel)]="f.server"
              data-testid="posta-server"
            />
          </ion-item>
          <ion-item>
            <ion-select label="Porta" name="porta" interface="popover" [(ngModel)]="f.porta" data-testid="posta-porta">
              <ion-select-option [value]="587">587 (STARTTLS)</ion-select-option>
              <ion-select-option [value]="465">465 (TLS)</ion-select-option>
            </ion-select>
          </ion-item>
          <ion-item>
            <ion-input
              label="Utente"
              labelPlacement="floating"
              name="utente"
              autocomplete="off"
              maxlength="254"
              [(ngModel)]="f.utente"
              data-testid="posta-utente"
            />
          </ion-item>
          <ion-item>
            <ion-input
              [label]="passwordImpostata() ? 'Password (vuota: resta quella salvata)' : 'Password'"
              labelPlacement="floating"
              name="password"
              type="password"
              autocomplete="new-password"
              maxlength="200"
              [(ngModel)]="f.password"
              data-testid="posta-password"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Indirizzo del mittente"
              labelPlacement="floating"
              name="mittente"
              type="email"
              maxlength="254"
              [(ngModel)]="f.mittente"
              data-testid="posta-mittente"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Nome del mittente (facoltativo)"
              labelPlacement="floating"
              name="nomeMittente"
              maxlength="120"
              [(ngModel)]="f.nomeMittente"
              data-testid="posta-nome"
            />
          </ion-item>
          <ion-item>
            <ion-input
              label="Copia nascosta (CCN) di ogni preventivo"
              labelPlacement="floating"
              name="ccn"
              type="email"
              maxlength="254"
              [(ngModel)]="f.ccn"
              data-testid="posta-ccn"
            />
          </ion-item>
        </ion-list>
        @if (f.provider === 'Gmail') {
          <p data-testid="posta-nota">
            Con Gmail non va la password della casella: serve una “password per le app”, che richiede la verifica in due
            passaggi.
          </p>
        } @else {
          <ion-text color="warning">
            <p data-testid="posta-nota">
              Microsoft sta dismettendo l’accesso SMTP con password: nei tenant esistenti è disattivato
              (l’amministratore di Microsoft 365 può riattivarlo), in quelli nuovi non è disponibile. Questa scelta è
              provvisoria.
            </p>
          </ion-text>
        }
        @if (errore()) {
          <ion-text color="danger"
            ><p role="alert" data-testid="errore-posta">{{ errore() }}</p></ion-text
          >
        }
        <ion-button type="submit" [disabled]="inCorso()" data-testid="posta-salva">Salva la posta</ion-button>
        <ion-button
          fill="outline"
          (click)="prova()"
          [disabled]="inCorso() || !passwordImpostata()"
          data-testid="posta-prova"
        >
          Invia email di prova
        </ion-button>
        <p>La prova usa la configurazione salvata e arriva al tuo indirizzo, {{ email() }}.</p>
      </form>
    } @else if (errore()) {
      <ion-text color="danger"
        ><p role="alert" data-testid="errore-posta">{{ errore() }}</p></ion-text
      >
    }
  `,
})
export class ImpostazioniPostaComponent extends Scheda implements OnInit {
  private readonly api = inject(PostaService);
  private readonly sessione = inject(SessioneService);

  readonly form = signal<Modulo | null>(null);
  readonly passwordImpostata = signal(false);
  readonly email = computed(() => this.sessione.me()?.email ?? '');

  ngOnInit(): void {
    void this.esegui(async () => this.mostra(await this.api.impostazioni()));
  }

  private mostra(x: ImpostazioniPosta | null): void {
    this.form.set(daImpostazioni(x));
    this.passwordImpostata.set(x?.passwordImpostata ?? false);
  }

  scegliProvider(f: Modulo, provider: ProviderPosta): void {
    if (provider === f.provider) return;
    this.form.set({ ...f, provider, ...SERVER_POSTA[provider] });
  }

  async salva(f: Modulo): Promise<void> {
    await this.esegui(async () => {
      this.mostra(
        await this.api.salva({
          provider: f.provider,
          server: f.server.trim(),
          porta: f.porta,
          utente: f.utente.trim(),
          password: f.password || null,
          mittente: f.mittente.trim(),
          nomeMittente: f.nomeMittente.trim() || null,
          ccn: f.ccn.trim() || null,
        }),
      );
      await this.avvisa('Posta salvata');
    });
  }

  async prova(): Promise<void> {
    await this.esegui(async () => {
      await this.api.prova();
      await this.avvisa('Email di prova inviata');
    });
  }
}
