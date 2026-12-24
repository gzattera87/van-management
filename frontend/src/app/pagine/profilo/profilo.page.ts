import { Component, inject, signal } from '@angular/core';
import { IonButton, IonContent, IonItem, IonText, IonToggle, type ViewWillEnter } from '@ionic/angular';

import { AgendaService, type LinkCalendario } from '../../core/agenda.service';
import { NotificheService } from '../../core/notifiche.service';
import { Scheda } from '../../shared/scheda';

/** Cose del dipendente nell'azienda corrente: notifiche su questo dispositivo, promemoria e calendario personale. */
@Component({
  selector: 'app-profilo',
  imports: [IonContent, IonItem, IonToggle, IonButton, IonText],
  styles: `
    input {
      width: 100%;
      min-height: 36px;
      font: inherit;
    }
  `,
  template: `
    <ion-content class="ion-padding">
      <h1>Profilo</h1>
      @if (errore()) {
        <ion-text color="danger"
          ><p role="alert" data-testid="errore">{{ errore() }}</p></ion-text
        >
      }

      <h2>Notifiche su questo dispositivo</h2>
      @switch (notifiche.stato()) {
        @case ('attive') {
          <p data-testid="notifiche-stato">Attive: avvisi sull’agenda e promemoria arrivano qui.</p>
          <ion-button fill="outline" (click)="disattiva()" data-testid="notifiche-disattiva">Disattiva</ion-button>
        }
        @case ('disattive') {
          <p data-testid="notifiche-stato">Non attive.</p>
          <ion-button (click)="attiva()" data-testid="notifiche-attiva">Attiva le notifiche</ion-button>
        }
        @case ('bloccate') {
          <p data-testid="notifiche-stato">Bloccate: consentile dalle impostazioni del browser.</p>
        }
        @case ('da-installare') {
          <p data-testid="notifiche-stato">
            Su iPhone e iPad le notifiche arrivano solo all’app sulla schermata Home: in Safari tocca Condividi, scegli
            «Aggiungi alla schermata Home», apri l’app dall’icona e torna qui.
          </p>
        }
        @default {
          <p data-testid="notifiche-stato">Non disponibili in questo browser.</p>
        }
      }

      @if (promemoria() !== null) {
        <h2>Promemoria</h2>
        <ion-item lines="none">
          <ion-toggle
            [checked]="promemoria()"
            (ionChange)="impostaPromemoria($event.detail.checked)"
            data-testid="promemoria"
            >Avvisami se non ho registrato le ore</ion-toggle
          >
        </ion-item>
      }

      @if (calendario(); as c) {
        <h2>Calendario personale</h2>
        <p>
          Aggiungendo il link al tuo calendario vedi i lavori pianificati, aggiornati da soli. Chi ha il link li può
          leggere: se l’hai condiviso per errore, rigeneralo.
        </p>
        <input readonly [value]="c.url" aria-label="Link al calendario" data-testid="calendario-url" />
        <p>
          <a [href]="c.webcalUrl" data-testid="calendario-webcal">Apri nel calendario del telefono</a> ·
          <a [href]="c.googleUrl" target="_blank" rel="noopener" data-testid="calendario-google"
            >Aggiungi a Google Calendar</a
          >
        </p>
        <ion-button fill="outline" size="small" (click)="copia(c.url)">Copia il link</ion-button>
        <ion-button
          fill="outline"
          size="small"
          color="danger"
          [disabled]="inCorso()"
          (click)="rigenera()"
          data-testid="calendario-rigenera"
          >Rigenera il link</ion-button
        >
      }
    </ion-content>
  `,
})
export class ProfiloPage extends Scheda implements ViewWillEnter {
  readonly notifiche = inject(NotificheService);
  private readonly agenda = inject(AgendaService);

  readonly promemoria = signal<boolean | null>(null);
  readonly calendario = signal<LinkCalendario | null>(null);

  async ionViewWillEnter(): Promise<void> {
    await this.esegui(async () => {
      const [preferenze, calendario] = await Promise.all([this.notifiche.preferenze(), this.agenda.calendario()]);
      this.promemoria.set(preferenze.promemoriaAttivi);
      this.calendario.set(calendario);
    });
  }

  async attiva(): Promise<void> {
    this.errore.set('');
    if (!(await this.notifiche.attiva())) this.errore.set('Notifiche non attivate');
  }

  async disattiva(): Promise<void> {
    await this.notifiche.rimuoviDispositivo();
  }

  async impostaPromemoria(attivi: boolean): Promise<void> {
    if (attivi === this.promemoria()) return;
    await this.esegui(async () => {
      this.promemoria.set((await this.notifiche.salvaPreferenze(attivi)).promemoriaAttivi);
    });
  }

  async copia(url: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(url);
      await this.avvisa('Link copiato');
    } catch {
      this.errore.set('Copia il link a mano');
    }
  }

  async rigenera(): Promise<void> {
    if (!(await this.conferma('Rigenerare il link? Quello attuale smette di funzionare.', 'Rigenera'))) return;
    await this.esegui(async () => this.calendario.set(await this.agenda.rigeneraCalendario()));
  }
}
