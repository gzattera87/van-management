import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { Me } from './modelli';

const CHIAVE_ME = 'me';

/** Profilo dell'utente (`/me`): aziende, ruoli, ruolo di piattaforma. */
@Injectable({ providedIn: 'root' })
export class SessioneService {
  private readonly http = inject(HttpClient);
  readonly me = signal<Me | null>(null);
  readonly gestore = computed(() => this.me()?.gestorePiattaforma ?? false);

  /** Senza rete si usa l'ultimo profilo letto: l'app si apre offline con la sessione esistente. */
  async carica(): Promise<Me> {
    let me: Me;
    try {
      me = await firstValueFrom(this.http.get<Me>(`${environment.apiBase}/api/v1/me`));
      localStorage.setItem(CHIAVE_ME, JSON.stringify(me));
    } catch (e) {
      const locale = e instanceof HttpErrorResponse && e.status === 0 ? this.leggi() : null;
      if (!locale) throw e;
      me = locale;
    }
    this.me.set(me);
    return me;
  }

  svuota(): void {
    this.me.set(null);
    localStorage.removeItem(CHIAVE_ME);
  }

  private leggi(): Me | null {
    try {
      const v = localStorage.getItem(CHIAVE_ME);
      return v ? (JSON.parse(v) as Me) : null;
    } catch {
      return null;
    }
  }
}
