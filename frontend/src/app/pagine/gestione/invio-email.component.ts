import { Component, inject, input, output, signal, type OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { IonButton, IonContent, IonHeader, IonModal, IonSpinner, IonText, IonTitle, IonToolbar } from '@ionic/angular';

import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { PreventiviService, type InvioPreventivo, type PropostaEmail } from '../../core/preventivi.service';
import { Scheda } from '../../shared/scheda';

/** Finestra di invio del preventivo: nulla parte senza "Invia". */
@Component({
  selector: 'app-invio-email',
  imports: [FormsModule, IonModal, IonHeader, IonToolbar, IonTitle, IonContent, IonButton, IonSpinner, IonText],
  template: `
    <ion-modal [isOpen]="aperta()" (didDismiss)="chiusa.emit()">
      <ng-template>
        <ion-header>
          <ion-toolbar><ion-title>Scrivi email</ion-title></ion-toolbar>
        </ion-header>
        <ion-content class="ion-padding" data-testid="finestra-email">
          @if (proposta(); as p) {
            @if (!p.postaConfigurata) {
              <p data-testid="posta-non-configurata">
                La posta in uscita non è configurata.
                @if (amministratore()) {
                  Impostala in Impostazioni › Posta.
                } @else {
                  Chiedi all’Amministratore di impostarla in Impostazioni › Posta.
                }
              </p>
              @if (amministratore()) {
                <ion-button (click)="apriImpostazioni()">Vai alle Impostazioni</ion-button>
              }
              <ion-button fill="clear" (click)="chiudi()">Chiudi</ion-button>
            } @else {
              <form (ngSubmit)="invia()">
                <label>
                  Destinatario
                  <input
                    type="email"
                    name="destinatario"
                    maxlength="254"
                    [(ngModel)]="destinatario"
                    data-testid="email-a"
                  />
                </label>
                <label>
                  Oggetto
                  <input name="oggetto" maxlength="300" [(ngModel)]="oggetto" data-testid="email-oggetto" />
                </label>
                <label>
                  Testo
                  <textarea
                    name="testo"
                    rows="10"
                    maxlength="5000"
                    [(ngModel)]="testo"
                    data-testid="email-testo"
                  ></textarea>
                </label>
                <p data-testid="email-allegato">Allegato: {{ p.allegato }}</p>
                @if (errore()) {
                  <ion-text color="danger"
                    ><p role="alert" data-testid="errore-email">{{ errore() }}</p></ion-text
                  >
                }
                <ion-button
                  type="submit"
                  [disabled]="inCorso() || !destinatario.trim() || !oggetto.trim() || !testo.trim()"
                  data-testid="email-invia"
                >
                  @if (inCorso()) {
                    <ion-spinner name="dots" />
                  } @else {
                    Invia
                  }
                </ion-button>
                <ion-button fill="clear" [disabled]="inCorso()" (click)="chiudi()">Annulla</ion-button>
              </form>
            }
          } @else {
            @if (errore()) {
              <ion-text color="danger"
                ><p role="alert" data-testid="errore-email">{{ errore() }}</p></ion-text
              >
              <ion-button fill="clear" (click)="chiudi()">Chiudi</ion-button>
            } @else {
              <ion-spinner />
            }
          }
        </ion-content>
      </ng-template>
    </ion-modal>
  `,
  styles: `
    label {
      display: flex;
      flex-direction: column;
      gap: 4px;
      margin-bottom: 8px;
    }
  `,
})
export class InvioEmailComponent extends Scheda implements OnInit {
  private readonly api = inject(PreventiviService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly router = inject(Router);

  readonly preventivoId = input.required<number>();
  readonly inviata = output<InvioPreventivo>();
  readonly chiusa = output<void>();

  readonly aperta = signal(true);
  readonly proposta = signal<PropostaEmail | null>(null);
  readonly amministratore = this.azienda.amministratore;
  destinatario = '';
  oggetto = '';
  testo = '';

  ngOnInit(): void {
    void this.esegui(async () => {
      const p = await this.api.propostaEmail(this.preventivoId());
      this.destinatario = p.destinatario;
      this.oggetto = p.oggetto;
      this.testo = p.testo;
      this.proposta.set(p);
    });
  }

  chiudi(): void {
    this.aperta.set(false);
  }

  async apriImpostazioni(): Promise<void> {
    this.chiudi();
    await this.router.navigateByUrl('/gestione/impostazioni');
  }

  async invia(): Promise<void> {
    if (this.inCorso()) return;
    await this.esegui(async () => {
      this.inviata.emit(
        await this.api.spedisci(this.preventivoId(), {
          destinatario: this.destinatario.trim(),
          oggetto: this.oggetto.trim(),
          testo: this.testo,
        }),
      );
      this.chiudi();
      await this.avvisa('Email inviata');
    });
  }
}
