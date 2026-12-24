import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { SwPush } from '@angular/service-worker';
import { firstValueFrom } from 'rxjs';

import { environment } from '../../environments/environment';

import { AziendaCorrenteService } from './azienda-corrente.service';

/** Token registrato da questo dispositivo, con l'azienda con cui è stato registrato. */
const CHIAVE_TOKEN = 'notifiche-token';

/**
 * - `attive`: questo dispositivo è registrato e riceve le notifiche;
 * - `disattive`: si possono attivare;
 * - `bloccate`: permesso negato, si riattiva dalle impostazioni del browser;
 * - `da-installare`: iPhone/iPad in Safari, serve "Aggiungi alla schermata Home";
 * - `non-supportate`: browser senza push o app senza service worker (sviluppo, e2e).
 */
export type StatoNotifiche = 'attive' | 'disattive' | 'bloccate' | 'da-installare' | 'non-supportate';

/** iPhone/iPad (gli iPad recenti si presentano come Mac con touch). */
export function ios(ua = navigator.userAgent, touch = navigator.maxTouchPoints): boolean {
  return /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && touch > 1);
}

/** App aperta dall'icona sulla schermata Home. */
function installata(): boolean {
  return (
    window.matchMedia?.('(display-mode: standalone)').matches ||
    (navigator as Navigator & { standalone?: boolean }).standalone === true
  );
}

/**
 * Notifiche push con Firebase Cloud Messaging. Il token si ottiene con la registrazione del service worker Angular
 * (ngsw), che mostra le notifiche e al tocco apre la rotta indicata: un solo service worker, come richiede iOS.
 */
@Injectable({ providedIn: 'root' })
export class NotificheService {
  private readonly http = inject(HttpClient);
  private readonly swPush = inject(SwPush, { optional: true });
  private readonly azienda = inject(AziendaCorrenteService);

  readonly stato = signal<StatoNotifiche>(this.calcolaStato());

  private calcolaStato(): StatoNotifiche {
    if (!this.swPush?.isEnabled || !environment.vapidKey) return 'non-supportate';
    if (ios() && !installata()) return 'da-installare';
    if (!('Notification' in window) || !('PushManager' in window)) return 'non-supportate';
    if (Notification.permission === 'denied') return 'bloccate';
    return Notification.permission === 'granted' && localStorage.getItem(CHIAVE_TOKEN) ? 'attive' : 'disattive';
  }

  /** Chiede il permesso e registra il dispositivo. False se il permesso non c'è o la registrazione fallisce. */
  async attiva(): Promise<boolean> {
    if (this.calcolaStato() === 'non-supportate') return false;
    try {
      if ((await Notification.requestPermission()) !== 'granted') return false;
      await this.registra();
      return true;
    } catch {
      return false;
    } finally {
      this.stato.set(this.calcolaStato());
    }
  }

  /** Toglie questo dispositivo ("disattiva" o uscita): non riceverà più notifiche. */
  async rimuoviDispositivo(): Promise<void> {
    const salvato = localStorage.getItem(CHIAVE_TOKEN);
    if (!salvato) return;
    localStorage.removeItem(CHIAVE_TOKEN);
    try {
      const { aziendaId, token } = JSON.parse(salvato) as { aziendaId: number; token: string };
      await firstValueFrom(
        this.http.delete(`${environment.apiBase}/api/v1/aziende/${aziendaId}/dispositivi/${encodeURIComponent(token)}`),
      );
      const [{ getApp }, { deleteToken, getMessaging }] = await Promise.all([
        import('firebase/app'),
        import('firebase/messaging'),
      ]);
      await deleteToken(getMessaging(getApp()));
    } catch {
      // Senza rete il token resta sul server: FCM lo segnalerà non valido e sarà tolto al primo invio.
    }
    this.stato.set(this.calcolaStato());
  }

  private async registra(): Promise<void> {
    const [{ getApp }, { getMessaging, getToken }] = await Promise.all([
      import('firebase/app'),
      import('firebase/messaging'),
    ]);
    const token = await getToken(getMessaging(getApp()), {
      vapidKey: environment.vapidKey,
      serviceWorkerRegistration: await navigator.serviceWorker.ready,
    });
    await firstValueFrom(this.http.post(this.azienda.url('dispositivi'), { tokenFcm: token }));
    localStorage.setItem(CHIAVE_TOKEN, JSON.stringify({ aziendaId: this.azienda.aziendaId(), token }));
  }

  preferenze(): Promise<{ promemoriaAttivi: boolean }> {
    return firstValueFrom(this.http.get<{ promemoriaAttivi: boolean }>(this.azienda.url('preferenze')));
  }

  salvaPreferenze(promemoriaAttivi: boolean): Promise<{ promemoriaAttivi: boolean }> {
    return firstValueFrom(
      this.http.put<{ promemoriaAttivi: boolean }>(this.azienda.url('preferenze'), { promemoriaAttivi }),
    );
  }
}
