import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom, timeout } from 'rxjs';
import { environment } from '../../environments/environment';

/** Attesa massima del ping a `/health`. */
export const TIMEOUT_PING_MS = 3000;
/** Senza rete ma con un'interfaccia attiva (campo debole, rete senza Internet): ogni quanto si riprova il ping. */
export const INTERVALLO_VERIFICA_MS = 30_000;

/**
 * Stato della connessione verso l'API. `navigator.onLine` dice solo che c'è un'interfaccia di rete: si passa offline
 * con l'evento `offline` o quando una chiamata all'API fallisce per la rete, e si torna online con una risposta
 * del server (anche il ping a `/health`, ripetuto finché la rete non torna).
 */
@Injectable({ providedIn: 'root' })
export class ConnessioneService {
  private readonly http = inject(HttpClient);
  private readonly _online = signal(typeof navigator === 'undefined' ? true : navigator.onLine);
  private timer?: ReturnType<typeof setTimeout>;
  private verificaInCorso: Promise<boolean> | null = null;

  readonly online = this._online.asReadonly();

  constructor() {
    window.addEventListener('online', () => void this.verifica());
    window.addEventListener('offline', () => this.segnalaErroreRete());
  }

  /** Ping a `/health` (timeout 3 s): aggiorna lo stato e lo restituisce. */
  verifica(): Promise<boolean> {
    if (!navigator.onLine) {
      this.segnalaErroreRete();
      return Promise.resolve(false);
    }
    this.verificaInCorso ??= firstValueFrom(
      this.http.get(`${environment.apiBase}/health`).pipe(timeout(TIMEOUT_PING_MS)),
    ).then(
      () => { this.segnalaRisposta(); return true; },
      () => { this.segnalaErroreRete(); return false; },
    ).finally(() => (this.verificaInCorso = null));
    return this.verificaInCorso;
  }

  /** Il server ha risposto (con qualunque stato HTTP): la rete c'è. */
  segnalaRisposta(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this._online.set(true);
  }

  /** Una chiamata è fallita per la rete: offline, e si riprova periodicamente finché il server non risponde. */
  segnalaErroreRete(): void {
    this._online.set(false);
    if (this.timer === undefined)
      this.timer = setTimeout(() => {
        this.timer = undefined;
        void this.verifica();
      }, INTERVALLO_VERIFICA_MS);
  }
}
