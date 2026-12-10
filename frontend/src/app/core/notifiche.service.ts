import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { SwPush } from '@angular/service-worker';
import { AlertController } from '@ionic/angular';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { AziendaCorrenteService } from './azienda-corrente.service';

const CHIAVE_TOKEN = 'tokenFcm';
const CHIAVE_PROPOSTA = 'notificheProposte';

/**
 * - `attive`: questo dispositivo è registrato e riceve i promemoria;
 * - `disattive`: si possono attivare (permesso non ancora chiesto o dispositivo tolto);
 * - `bloccate`: l'utente ha negato il permesso, si riattiva dalle impostazioni del browser;
 * - `da-installare`: iPhone/iPad con l'app aperta in Safari, serve "Aggiungi alla schermata Home";
 * - `non-supportate`: browser senza push o app senza service worker (sviluppo, e2e).
 */
export type StatoNotifiche = 'attive' | 'disattive' | 'bloccate' | 'da-installare' | 'non-supportate';

export interface Preferenze { promemoriaAttivi: boolean }

/** iPhone/iPad (gli iPad recenti si presentano come Mac con touch). */
export function ios(ua = navigator.userAgent, touch = navigator.maxTouchPoints): boolean {
  return /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && touch > 1);
}

/** App aperta dall'icona sulla schermata Home (PWA installata). */
export function standalone(): boolean {
  return window.matchMedia?.('(display-mode: standalone)').matches
    || (navigator as Navigator & { standalone?: boolean }).standalone === true;
}

/**
 * Notifiche push con Firebase Cloud Messaging. Il token si ottiene con la registrazione del service worker Angular
 * (ngsw), che mostra le notifiche e al tocco apre la rotta indicata: un solo service worker, come richiede iOS.
 */
@Injectable({ providedIn: 'root' })
export class NotificheService {
  private readonly http = inject(HttpClient);
  /** Assente se il service worker non è configurato (test unitari). */
  private readonly swPush = inject(SwPush, { optional: true });
  private readonly alert = inject(AlertController);
  private readonly azienda = inject(AziendaCorrenteService);

  readonly stato = signal<StatoNotifiche>('non-supportate');

  constructor() {
    this.stato.set(this.calcolaStato());
  }

  private get swAttivo(): boolean {
    return this.swPush?.isEnabled === true;
  }

  private calcolaStato(): StatoNotifiche {
    if (!this.swAttivo || !environment.vapidKey) return 'non-supportate';
    if (ios() && !standalone()) return 'da-installare';
    if (!('Notification' in window) || !('PushManager' in window)) return 'non-supportate';
    if (Notification.permission === 'denied') return 'bloccate';
    return Notification.permission === 'granted' && localStorage.getItem(CHIAVE_TOKEN) ? 'attive' : 'disattive';
  }

  /**
   * Dopo il primo intervento salvato: una sola volta si propone di attivare i promemoria (su iPhone in Safari si
   * spiega prima come aggiungere l'app alla schermata Home).
   */
  async proponiDopoIntervento(): Promise<void> {
    const stato = this.calcolaStato();
    if (localStorage.getItem(CHIAVE_PROPOSTA) || (stato !== 'disattive' && stato !== 'da-installare')) return;
    localStorage.setItem(CHIAVE_PROPOSTA, '1');
    if (stato === 'da-installare') {
      await this.guidaIos();
      return;
    }
    const a = await this.alert.create({
      header: 'Promemoria',
      message: 'Vuoi un avviso sul telefono se a fine giornata non hai ancora registrato il lavoro?',
      buttons: [
        { text: 'Non ora', role: 'cancel', htmlAttributes: { 'data-testid': 'notifiche-non-ora' } },
        { text: 'Attiva', role: 'confirm', htmlAttributes: { 'data-testid': 'notifiche-attiva' } },
      ],
    });
    await a.present();
    if ((await a.onDidDismiss()).role === 'confirm') await this.attiva();
  }

  /** "Aggiungi alla schermata Home": su iOS le notifiche web arrivano solo all'app installata. */
  async guidaIos(): Promise<void> {
    const a = await this.alert.create({
      header: 'Aggiungi alla schermata Home',
      message: 'Su iPhone i promemoria arrivano solo se green-sheets è sulla schermata Home. In Safari tocca Condividi '
        + '(il quadrato con la freccia), scegli «Aggiungi alla schermata Home», poi apri green-sheets dall\'icona e '
        + 'attiva i promemoria dal menu.',
      buttons: [{ text: 'Ho capito', role: 'cancel' }],
    });
    await a.present();
    await a.onDidDismiss();
  }

  /** Chiede il permesso e registra il dispositivo. False se il permesso non è concesso o la registrazione fallisce. */
  async attiva(): Promise<boolean> {
    if (this.calcolaStato() === 'non-supportate') return false;
    const permesso = await Notification.requestPermission();
    if (permesso !== 'granted') {
      this.stato.set(this.calcolaStato());
      return false;
    }
    try {
      await this.registra();
      return true;
    } catch {
      this.stato.set(this.calcolaStato());
      return false;
    }
  }

  /** All'avvio: con il permesso già dato si rinnova il token (FCM può cambiarlo) e la data di ultimo uso. */
  async aggiornaAllAvvio(): Promise<void> {
    if (this.calcolaStato() !== 'attive') return;
    try {
      await this.registra();
    } catch {
      // Senza rete si riprova al prossimo avvio.
    }
  }

  /** Toglie questo dispositivo (logout o "disattiva su questo dispositivo"): non riceverà più notifiche. */
  async rimuoviDispositivo(): Promise<void> {
    const token = localStorage.getItem(CHIAVE_TOKEN);
    if (!token) return;
    localStorage.removeItem(CHIAVE_TOKEN);
    try {
      await firstValueFrom(this.http.delete(`${environment.apiBase}/api/v1/dispositivi/${encodeURIComponent(token)}`));
    } catch {
      // Il token invalidato qui sotto viene comunque eliminato dal server al primo invio.
    }
    try {
      const [{ getApp }, { deleteToken, getMessaging, isSupported }] = await Promise.all([import('firebase/app'), import('firebase/messaging')]);
      if (this.swAttivo && await isSupported()) await deleteToken(getMessaging(getApp()));
    } catch {
      // Già invalidato o Firebase non disponibile.
    }
    this.stato.set(this.calcolaStato());
  }

  /** Preferenze del dipendente nell'azienda corrente. */
  preferenze(): Promise<Preferenze> {
    return firstValueFrom(this.http.get<Preferenze>(this.azienda.url('preferenze')));
  }

  salvaPreferenze(p: Preferenze): Promise<Preferenze> {
    return firstValueFrom(this.http.put<Preferenze>(this.azienda.url('preferenze'), p));
  }

  private async registra(): Promise<void> {
    const [{ getApp }, { getMessaging, getToken }] = await Promise.all([import('firebase/app'), import('firebase/messaging')]);
    const token = await getToken(getMessaging(getApp()), {
      vapidKey: environment.vapidKey,
      serviceWorkerRegistration: await navigator.serviceWorker.ready,
    });
    await firstValueFrom(this.http.post(`${environment.apiBase}/api/v1/dispositivi`, { tokenFcm: token }));
    localStorage.setItem(CHIAVE_TOKEN, token);
    this.stato.set('attive');
  }
}
