import { Component, inject, signal, type OnInit } from '@angular/core';
import {
  AlertController, IonButton, IonButtons, IonContent, IonHeader, IonNote, IonText, IonTitle, IonToolbar, ModalController,
  ToastController,
} from '@ionic/angular';
import { AgendaService } from '../../core/agenda.service';
import { messaggioErroreApi } from '../../core/errori';
import { LinkCalendario } from '../../core/modelli';

/**
 * "Collega al calendario": iscrizione al proprio feed iCalendar (iPhone e Outlook con webcal, Google Calendar con il suo
 * indirizzo), copia del link e rigenerazione se è finito in mani sbagliate.
 */
@Component({
  selector: 'app-modale-calendario',
  imports: [IonHeader, IonToolbar, IonTitle, IonButtons, IonButton, IonContent, IonNote, IonText],
  template: `
    <ion-header>
      <ion-toolbar>
        <ion-title>Collega al calendario</ion-title>
        <ion-buttons slot="end"><ion-button (click)="chiudi()">Chiudi</ion-button></ion-buttons>
      </ion-toolbar>
    </ion-header>
    <ion-content class="ion-padding">
      <p>I tuoi lavori pianificati nel calendario del telefono, aggiornati da soli.</p>
      @if (link(); as l) {
        <ion-button expand="block" [href]="l.webcalUrl" data-testid="iscriviti">Iscriviti (iPhone, Outlook)</ion-button>
        <ion-button expand="block" fill="outline" [href]="l.googleUrl" target="_blank" rel="noopener noreferrer" data-testid="google-calendar">
          Google Calendar
        </ion-button>
        <ion-button expand="block" fill="outline" (click)="copia()" data-testid="copia-link">Copia link</ion-button>
        <ion-button expand="block" fill="clear" color="danger" (click)="rigenera()" [disabled]="inCorso()" data-testid="rigenera-link">
          Rigenera link
        </ion-button>
        <p><ion-note>
          Google Calendar può impiegare fino a un giorno per mostrare le modifiche: per quelle urgenti arriva la notifica
          dell'app.
        </ion-note></p>
        <p><ion-note>
          Se non ricevi gli avvisi, attivali nelle impostazioni del calendario "Lavori" (su iPhone lascia disattivato
          "Rimuovi avvisi"). Il link è personale: non inoltrarlo.
        </ion-note></p>
      } @else if (errore()) {
        <ion-text color="danger"><p data-testid="errore">{{ errore() }}</p></ion-text>
      } @else {
        <p><ion-note>Caricamento…</ion-note></p>
      }
    </ion-content>`,
})
export class ModaleCalendario implements OnInit {
  private readonly api = inject(AgendaService);
  private readonly modal = inject(ModalController);
  private readonly alert = inject(AlertController);
  private readonly toast = inject(ToastController);

  readonly link = signal<LinkCalendario | null>(null);
  readonly errore = signal('');
  readonly inCorso = signal(false);

  async ngOnInit() {
    try {
      this.link.set(await this.api.linkCalendario());
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    }
  }

  chiudi() { return this.modal.dismiss(); }

  async copia() {
    try {
      await navigator.clipboard.writeText(this.link()!.url);
      await this.avvisa('Link copiato', 'success');
    } catch {
      // Appunti non disponibili: si mostra il link da copiare a mano.
      const a = await this.alert.create({ header: 'Copia il link', message: this.link()!.url, buttons: ['OK'] });
      await a.present();
    }
  }

  async rigenera() {
    const a = await this.alert.create({
      header: 'Rigenerare il link?',
      message: 'Il link attuale smette di funzionare: dovrai iscriverti di nuovo da ogni calendario.',
      buttons: [{ text: 'Annulla', role: 'cancel' }, { text: 'Rigenera', role: 'destructive', htmlAttributes: { 'data-testid': 'conferma-rigenera' } }],
    });
    await a.present();
    if ((await a.onDidDismiss()).role !== 'destructive') return;
    this.inCorso.set(true);
    try {
      this.link.set(await this.api.rigeneraCalendario());
      await this.avvisa('Nuovo link pronto: iscriviti di nuovo', 'success');
    } catch (e) {
      await this.avvisa(messaggioErroreApi(e), 'danger');
    } finally {
      this.inCorso.set(false);
    }
  }

  private async avvisa(message: string, color: string) {
    const t = await this.toast.create({ message, duration: 3000, color, position: 'top' });
    await t.present();
  }
}
