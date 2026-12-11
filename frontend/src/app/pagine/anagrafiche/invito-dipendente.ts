import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { IonButton, IonSpinner, IonText, ToastController } from '@ionic/angular';
import { toString as disegnaQr } from 'qrcode';

import { AnagraficheService } from '../../core/anagrafiche.service';
import { AziendaCorrenteService } from '../../core/azienda-corrente.service';
import { ConnessioneService } from '../../core/connessione.service';
import { messaggioErroreApi } from '../../core/errori';
import type { Invito } from '../../core/modelli';

/** Sezione "Invito" della scheda di un dipendente attivo non collegato: link, QR code, condivisione e revoca. */
@Component({
  selector: 'app-invito-dipendente',
  imports: [DatePipe, IonButton, IonSpinner, IonText],
  template: ` @if (errore()) {
      <ion-text color="danger"
        ><p data-testid="errore-invito">{{ errore() }}</p></ion-text
      >
    }
    @if (!connessione.online()) {
      <ion-text color="medium"><p data-testid="invito-offline">Serve la connessione per creare l'invito</p></ion-text>
    }
    @if (invito(); as i) {
      <div class="invito">
        @if (qr()) {
          <img [src]="qr()" width="240" height="240" alt="QR code dell'invito" data-testid="qr-invito" />
        }
        <p class="link" data-testid="link-invito">{{ i.link }}</p>
        <p data-testid="scadenza-invito">Valido fino al {{ i.scadeIl | date: 'dd/MM' }}</p>
      </div>
      <ion-button expand="block" (click)="condividi()" data-testid="condividi-invito">Condividi</ion-button>
      <ion-button expand="block" fill="outline" (click)="copia()" data-testid="copia-invito">Copia link</ion-button>
      <ion-button
        expand="block"
        fill="clear"
        (click)="genera()"
        [disabled]="inCorso() || !connessione.online()"
        data-testid="nuovo-invito"
        >Nuovo invito</ion-button
      >
      <ion-button
        expand="block"
        fill="clear"
        color="danger"
        (click)="revoca()"
        [disabled]="inCorso() || !connessione.online()"
        data-testid="revoca-invito"
        >Revoca invito</ion-button
      >
    } @else if (caricamento()) {
      <ion-spinner name="dots" />
    } @else {
      <ion-button
        expand="block"
        (click)="genera()"
        [disabled]="inCorso() || !connessione.online()"
        data-testid="genera-invito"
      >
        Invita con link o QR
      </ion-button>
    }`,
  styles: `
    .invito {
      text-align: center;
    }
    /* Sfondo bianco anche col tema scuro: le fotocamere leggono il QR solo con il contrasto giusto. */
    img {
      background: #fff;
      border-radius: 8px;
    }
    .link {
      word-break: break-all;
      user-select: all;
    }
  `,
})
// eslint-disable-next-line @angular-eslint/component-class-suffix
export class InvitoDipendente {
  private readonly api = inject(AnagraficheService);
  private readonly azienda = inject(AziendaCorrenteService);
  private readonly toast = inject(ToastController);
  readonly connessione = inject(ConnessioneService);

  readonly dipendenteId = input.required<number>();
  readonly invito = signal<Invito | null>(null);
  /** QR code del link come `data:` URL: disegnato sul dispositivo, il link non va a nessun servizio esterno. */
  readonly qr = signal('');
  readonly errore = signal('');
  readonly caricamento = signal(false);
  readonly inCorso = signal(false);
  private letto = false;

  constructor() {
    // All'apertura, o appena torna la connessione, si mostra l'invito già attivo senza generarne uno.
    effect(() => {
      this.dipendenteId();
      if (this.connessione.online()) untracked(() => void this.carica());
    });
  }

  genera(): Promise<void> {
    return this.esegui(async () => this.mostra(await this.api.generaInvito(this.dipendenteId())));
  }

  revoca(): Promise<void> {
    return this.esegui(async () => {
      await this.api.revocaInvito(this.dipendenteId());
      await this.mostra(null);
    });
  }

  /** Condivisione di sistema (WhatsApp, SMS…); dove non c'è, copia il link. */
  async condividi(): Promise<void> {
    const url = this.invito()!.link;
    const text = `Ti invito a entrare in ${this.azienda.corrente()?.ragioneSociale} su green-sheets`;
    if (typeof navigator.share === 'function') {
      try {
        await navigator.share({ title: 'Invito a green-sheets', text, url });
        return;
      } catch (e) {
        if (e instanceof DOMException && e.name === 'AbortError') return;
      }
    }
    await this.copia();
  }

  async copia(): Promise<void> {
    this.errore.set('');
    try {
      await navigator.clipboard.writeText(this.invito()!.link);
    } catch {
      this.errore.set('Copia non riuscita: seleziona il link e copialo a mano');
      return;
    }
    const toast = await this.toast.create({ message: 'Link copiato', duration: 2000 });
    await toast.present();
  }

  private async carica() {
    if (this.letto) return;
    this.letto = true;
    this.caricamento.set(true);
    try {
      await this.mostra(await this.api.invito(this.dipendenteId()));
    } catch (e) {
      this.letto = false;
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.caricamento.set(false);
    }
  }

  private async mostra(invito: Invito | null) {
    this.qr.set('');
    this.invito.set(invito);
    if (!invito) return;
    const svg = await disegnaQr(invito.link, { type: 'svg', errorCorrectionLevel: 'M', margin: 2 });
    this.qr.set(`data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`);
  }

  private async esegui(azione: () => Promise<unknown>): Promise<void> {
    this.errore.set('');
    this.inCorso.set(true);
    try {
      await azione();
    } catch (e) {
      this.errore.set(messaggioErroreApi(e));
    } finally {
      this.inCorso.set(false);
    }
  }
}
